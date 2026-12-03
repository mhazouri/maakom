import 'dart:async';
import 'dart:convert';

import 'package:flutter/foundation.dart';
import 'package:flutter_web_auth_2/flutter_web_auth_2.dart';
import 'package:http/http.dart' as http;

import '../../config/app_config.dart';
import '../platform/web_bridge.dart' as web_bridge;
import 'pkce.dart';
import 'session_store.dart';

class AuthException implements Exception {
  AuthException(this.code, [this.description]);
  final String code;
  final String? description;
  @override
  String toString() => 'AuthException($code${description == null ? '' : ': $description'})';
}

class OidcEndpoints {
  const OidcEndpoints({required this.authorize, required this.tokenEndpoint, required this.endSession});
  final Uri authorize;
  final Uri tokenEndpoint;
  final Uri endSession;

  /// Uses the discovery document's endpoint *paths* but always the configured API origin, so the app keeps
  /// working when it reaches the server through another host name (e.g. `10.0.2.2` from the Android emulator).
  static OidcEndpoints fromDiscovery(String apiBase, Map<String, dynamic>? discovery) {
    Uri rebase(String? absolute, String fallbackPath) {
      final path = absolute == null ? fallbackPath : (Uri.tryParse(absolute)?.path ?? fallbackPath);
      return Uri.parse('$apiBase${path.isEmpty ? fallbackPath : path}');
    }

    return OidcEndpoints(
      authorize: rebase(discovery?['authorization_endpoint'] as String?, '/connect/authorize'),
      tokenEndpoint: rebase(discovery?['token_endpoint'] as String?, '/connect/token'),
      endSession: rebase(discovery?['end_session_endpoint'] as String?, '/connect/endsession'),
    );
  }
}

/// OpenID Connect authorization-code flow with PKCE for the public client `Maakom_Citizen`.
///
/// * Web: full-page redirect to the server login page; the callback lands on `<origin>/citizen/?code=&state=`
///   and is completed by [completeWebCallback] at start-up. PKCE verifier and state live in `sessionStorage`.
/// * Android/iOS: system browser session (flutter_web_auth_2) with redirect `sa.maakom.demo://callback`.
class AuthService {
  AuthService({required this.config, required this.store, http.Client? client}) : _client = client ?? http.Client();

  static const clientId = 'Maakom_Citizen';
  static const scopes = 'openid profile email roles offline_access Maakom';
  static const mobileCallbackScheme = 'sa.maakom.demo';
  static const mobileRedirectUri = 'sa.maakom.demo://callback';
  static const _txnSlot = 'maakom.oidc.txn';

  final AppConfig config;
  final SessionStore store;
  final http.Client _client;

  Credentials? _current;
  OidcEndpoints? _endpoints;
  Future<bool>? _refreshing;

  /// Called when the session is irrecoverably lost (refresh rejected).
  VoidCallback? onSessionExpired;

  bool get isSignedIn => _current != null && (_current!.access != null || _current!.refresh != null);

  Future<OidcEndpoints> endpoints() async {
    if (_endpoints != null) return _endpoints!;
    Map<String, dynamic>? discovery;
    try {
      final res = await _client.get(Uri.parse('${config.apiBaseUrl}/.well-known/openid-configuration')).timeout(const Duration(seconds: 10));
      if (res.statusCode == 200) discovery = jsonDecode(utf8.decode(res.bodyBytes)) as Map<String, dynamic>;
    } catch (_) {
      // Fallback to the standard OpenIddict paths.
    }
    return _endpoints = OidcEndpoints.fromDiscovery(config.apiBaseUrl, discovery);
  }

  /// Restores a previous session. On the web the access credential is not persisted, so it is renewed here.
  Future<bool> restore() async {
    _current = await store.read();
    if (_current == null) return false;
    if (_current!.hasValidAccess) return true;
    if (_current!.refresh == null) {
      await _clear();
      return false;
    }
    final ok = await refresh();
    return ok || _current != null; // offline: keep the session and retry later
  }

  /// Returns a valid access credential, renewing it when it expires within a minute.
  Future<String?> accessCredential() async {
    final c = _current;
    if (c == null) return null;
    if (c.hasValidAccess) return c.access;
    if (c.refresh == null) return c.access;
    await refresh();
    return _current?.access;
  }

  /// Refresh grant (single flight). Returns false if the refresh was rejected or failed.
  Future<bool> refresh() {
    return _refreshing ??= _doRefresh().whenComplete(() => _refreshing = null);
  }

  Future<bool> _doRefresh() async {
    final c = _current;
    if (c?.refresh == null) return false;
    final ep = await endpoints();
    http.Response res;
    try {
      res = await _client.post(ep.tokenEndpoint, body: {
        'grant_type': 'refresh_token',
        'client_id': clientId,
        'refresh_token': c!.refresh!,
      }).timeout(const Duration(seconds: 20));
    } catch (_) {
      return false; // network: keep the session, retry later
    }
    if (res.statusCode == 200) {
      await _save(jsonDecode(utf8.decode(res.bodyBytes)) as Map<String, dynamic>, previous: c);
      return true;
    }
    if (res.statusCode == 400 || res.statusCode == 401) {
      // invalid_grant: refresh credential expired or revoked.
      await _clear();
      onSessionExpired?.call();
    }
    return false;
  }

  Future<Uri> buildAuthorizeUri(PkceTransaction txn, {required String uiLocale}) async {
    final ep = await endpoints();
    return ep.authorize.replace(queryParameters: {
      'client_id': clientId,
      'redirect_uri': txn.redirectUri,
      'response_type': 'code',
      'scope': scopes,
      'state': txn.state,
      'nonce': txn.nonce,
      'code_challenge': Pkce.challengeS256(txn.verifier),
      'code_challenge_method': 'S256',
      'ui_locales': uiLocale,
    });
  }

  /// `<origin>/citizen/` – derived from the document base URI so it follows `--base-href`.
  static String webRedirectUri() {
    final base = web_bridge.documentBaseUri();
    return base.replace(query: null, fragment: null).toString().split('?').first.split('#').first;
  }

  /// Starts the sign-in. On the web this navigates away (the returned future never completes normally).
  Future<void> signIn({required String uiLocale}) async {
    if (kIsWeb) {
      final txn = PkceTransaction.create(webRedirectUri());
      web_bridge.sessionSet(_txnSlot, jsonEncode(txn.toJson()));
      final uri = await buildAuthorizeUri(txn, uiLocale: uiLocale);
      web_bridge.redirectTo(uri.toString());
      return;
    }
    final txn = PkceTransaction.create(mobileRedirectUri);
    final uri = await buildAuthorizeUri(txn, uiLocale: uiLocale);
    final String result;
    try {
      result = await FlutterWebAuth2.authenticate(
        url: uri.toString(),
        callbackUrlScheme: mobileCallbackScheme,
        options: const FlutterWebAuth2Options(preferEphemeral: false),
      );
    } catch (e) {
      throw AuthException('cancelled', e.toString());
    }
    await _completeCallback(Uri.parse(result), txn);
  }

  /// True when the current page URL carries an authorization response.
  static bool isWebCallback(Uri uri) =>
      uri.queryParameters.containsKey('state') && (uri.queryParameters.containsKey('code') || uri.queryParameters.containsKey('error'));

  /// Completes the web redirect flow, then removes `code`/`state` from the address bar.
  Future<void> completeWebCallback(Uri uri) async {
    final txn = PkceTransaction.tryParse(web_bridge.sessionGet(_txnSlot));
    web_bridge.sessionSet(_txnSlot, null);
    web_bridge.replaceUrl(webRedirectUri());
    if (txn == null) throw AuthException('no_transaction', 'The sign-in request was not started from this tab.');
    await _completeCallback(uri, txn);
  }

  Future<void> _completeCallback(Uri uri, PkceTransaction txn) async {
    final q = uri.queryParameters;
    if (q['error'] != null) throw AuthException(q['error']!, q['error_description']);
    if (q['state'] != txn.state) throw AuthException('state_mismatch', 'The sign-in response did not match the request.');
    final code = q['code'];
    if (code == null || code.isEmpty) throw AuthException('no_code');
    final ep = await endpoints();
    final res = await _client.post(ep.tokenEndpoint, body: {
      'grant_type': 'authorization_code',
      'client_id': clientId,
      'code': code,
      'redirect_uri': txn.redirectUri,
      'code_verifier': txn.verifier,
    }).timeout(const Duration(seconds: 30));
    if (res.statusCode != 200) {
      String? err;
      try {
        err = (jsonDecode(res.body) as Map<String, dynamic>)['error_description'] as String?;
      } catch (_) {}
      throw AuthException('exchange_failed', err ?? 'HTTP ${res.statusCode}');
    }
    await _save(jsonDecode(utf8.decode(res.bodyBytes)) as Map<String, dynamic>);
  }

  Future<void> _save(Map<String, dynamic> body, {Credentials? previous}) async {
    final expiresIn = (body['expires_in'] as num?)?.toInt() ?? 3600;
    final next = Credentials(
      access: body['access_token'] as String?,
      expiresAt: DateTime.now().add(Duration(seconds: expiresIn)),
      refresh: (body['refresh_token'] as String?) ?? previous?.refresh,
      idHint: (body['id_token'] as String?) ?? previous?.idHint,
    );
    _current = next;
    await store.write(next);
  }

  Future<void> _clear() async {
    _current = null;
    await store.clear();
  }

  /// Forgets the local session without contacting the server (e.g. non-citizen account).
  Future<void> forgetLocalSession() => _clear();

  /// Ends the local session and the server session (end-session endpoint with ID hint).
  Future<void> signOut() async {
    final idHint = _current?.idHint;
    await _clear();
    final ep = await endpoints();
    if (kIsWeb) {
      final uri = ep.endSession.replace(queryParameters: {
        'id_token_hint': ?idHint,
        'post_logout_redirect_uri': webRedirectUri(),
        'client_id': clientId,
      });
      web_bridge.redirectTo(uri.toString());
      return;
    }
    try {
      final uri = ep.endSession.replace(queryParameters: {
        'id_token_hint': ?idHint,
        'post_logout_redirect_uri': mobileRedirectUri,
        'client_id': clientId,
      });
      await FlutterWebAuth2.authenticate(url: uri.toString(), callbackUrlScheme: mobileCallbackScheme)
          .timeout(const Duration(seconds: 30));
    } catch (_) {
      // Local session is already cleared; the server session expires on its own.
    }
  }
}
