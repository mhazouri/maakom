import 'dart:convert';
import 'dart:math';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:maakom_citizen/config/app_config.dart';
import 'package:maakom_citizen/core/auth/auth_service.dart';
import 'package:maakom_citizen/core/auth/pkce.dart';
import 'package:maakom_citizen/core/auth/session_store.dart';

void main() {
  group('PKCE', () {
    test('S256 challenge = BASE64URL(SHA256(ASCII(verifier))) without padding', () {
      // Expected values cross-checked independently with Python:
      // base64.urlsafe_b64encode(hashlib.sha256(v.encode()).digest()).rstrip(b'=')
      expect(Pkce.challengeS256('dBjftJeZ4CVP-mB92K27uhbUJU1p1r7wW1gFWFOEjXk'), 'bwWFMyPfdG9qreDhH2lmftFx_dFeLDalzcT1gb_j68g');
      expect(Pkce.challengeS256('a' * 43), 'ZtNPunH49FD35FWYhT5Tv8I7vRKQJ8uxMaL0_9eHjNA');
      expect(Pkce.challengeS256('x').length, 43);
    });

    test('verifier uses only unreserved characters and the requested length', () {
      final v = Pkce.generateVerifier(length: 96);
      expect(v.length, 96);
      expect(RegExp(r'^[A-Za-z0-9\-._~]+$').hasMatch(v), isTrue);
      expect(() => Pkce.generateVerifier(length: 42), throwsArgumentError);
      expect(() => Pkce.generateVerifier(length: 129), throwsArgumentError);
    });

    test('verifiers and states are random and URL-safe without padding', () {
      final a = Pkce.generateVerifier();
      final b = Pkce.generateVerifier();
      expect(a, isNot(b));
      final st = Pkce.randomState();
      expect(st.contains('='), isFalse);
      expect(st.contains('+') || st.contains('/'), isFalse);
    });

    test('deterministic with a seeded RNG (for reproducible tests)', () {
      expect(Pkce.generateVerifier(random: Random(1)), Pkce.generateVerifier(random: Random(1)));
    });

    test('transaction survives serialisation (sessionStorage across the redirect)', () {
      final t = PkceTransaction.create('http://localhost:5300/citizen/');
      final back = PkceTransaction.tryParse(jsonEncode(t.toJson()))!;
      expect(back.verifier, t.verifier);
      expect(back.state, t.state);
      expect(back.redirectUri, 'http://localhost:5300/citizen/');
      expect(PkceTransaction.tryParse('not json'), isNull);
      expect(PkceTransaction.tryParse(null), isNull);
    });
  });

  group('OIDC endpoints & authorize request', () {
    test('discovery endpoints are rebased on the configured API origin', () {
      final ep = OidcEndpoints.fromDiscovery('http://10.0.2.2:8080', {
        'authorization_endpoint': 'http://localhost:8080/connect/authorize',
        'token_endpoint': 'http://localhost:8080/connect/token',
        'end_session_endpoint': 'http://localhost:8080/connect/endsession',
      });
      expect(ep.authorize.toString(), 'http://10.0.2.2:8080/connect/authorize');
      expect(ep.tokenEndpoint.toString(), 'http://10.0.2.2:8080/connect/token');
      expect(ep.endSession.toString(), 'http://10.0.2.2:8080/connect/endsession');
      expect(OidcEndpoints.fromDiscovery('http://x', null).tokenEndpoint.toString(), 'http://x/connect/token');
    });

    test('authorize URL carries client, PKCE S256, scopes (incl. Maakom + offline_access) and ui_locales', () async {
      final client = MockClient((req) async => http.Response('not found', 404));
      final auth = AuthService(config: const AppConfig(apiBaseUrl: 'http://localhost:5080', demoMode: true), store: MemorySessionStore(), client: client);
      final txn = PkceTransaction.create(AuthService.mobileRedirectUri);
      final uri = await auth.buildAuthorizeUri(txn, uiLocale: 'ar');
      final q = uri.queryParameters;
      expect(uri.path, '/connect/authorize');
      expect(q['client_id'], 'Maakom_Citizen');
      expect(q['response_type'], 'code');
      expect(q['code_challenge_method'], 'S256');
      expect(q['code_challenge'], Pkce.challengeS256(txn.verifier));
      expect(q['state'], txn.state);
      expect(q['redirect_uri'], 'sa.maakom.demo://callback');
      expect(q['scope']!.split(' '), containsAll(['openid', 'offline_access', 'Maakom', 'roles']));
      expect(q['ui_locales'], 'ar');
    });

    test('refresh grant renews the session and keeps the rotated refresh credential', () async {
      final requests = <Map<String, String>>[];
      final client = MockClient((req) async {
        if (req.url.path.endsWith('openid-configuration')) return http.Response('{}', 200);
        requests.add(Uri.splitQueryString(req.body));
        return http.Response(jsonEncode({'access_token': 'A2', 'refresh_token': 'R2', 'expires_in': 3600}), 200, headers: {'content-type': 'application/json'});
      });
      final store = MemorySessionStore()..value = Credentials(access: 'A1', expiresAt: DateTime.now().subtract(const Duration(minutes: 1)), refresh: 'R1', idHint: 'I1');
      final auth = AuthService(config: const AppConfig(apiBaseUrl: 'http://api', demoMode: true), store: store, client: client);
      expect(await auth.restore(), isTrue);
      expect(await auth.accessCredential(), 'A2');
      expect(requests.single['grant_type'], 'refresh_token');
      expect(requests.single['refresh_token'], 'R1');
      expect(requests.single['client_id'], 'Maakom_Citizen');
      expect(store.value!.refresh, 'R2');
      expect(store.value!.idHint, 'I1', reason: 'ID hint kept for sign-out');
    });

    test('rejected refresh clears the session and reports expiry; network failure keeps it', () async {
      var expired = false;
      final rejecting = MockClient((req) async => req.url.path.endsWith('openid-configuration') ? http.Response('{}', 200) : http.Response('{"error":"invalid_grant"}', 400));
      final store = MemorySessionStore()..value = Credentials(access: null, expiresAt: DateTime(2000), refresh: 'R1');
      final auth = AuthService(config: const AppConfig(apiBaseUrl: 'http://api', demoMode: true), store: store, client: rejecting)..onSessionExpired = () => expired = true;
      await auth.restore();
      expect(auth.isSignedIn, isFalse);
      expect(store.value, isNull);
      expect(expired, isTrue);

      final offline = MockClient((req) async => throw http.ClientException('offline'));
      final store2 = MemorySessionStore()..value = Credentials(access: null, expiresAt: DateTime(2000), refresh: 'R1');
      final auth2 = AuthService(config: const AppConfig(apiBaseUrl: 'http://api', demoMode: true), store: store2, client: offline);
      expect(await auth2.restore(), isTrue, reason: 'offline start keeps the session');
      expect(store2.value?.refresh, 'R1');
    });

    test('callback detection', () {
      expect(AuthService.isWebCallback(Uri.parse('http://localhost:5300/citizen/?code=abc&state=xyz')), isTrue);
      expect(AuthService.isWebCallback(Uri.parse('http://localhost:5300/citizen/?error=access_denied&state=xyz')), isTrue);
      expect(AuthService.isWebCallback(Uri.parse('http://localhost:5300/citizen/cases/1')), isFalse);
    });
  });

  test('AppConfig normalises the API base URL', () {
    expect(AppConfig.normalise('', fallbackOrigin: 'http://localhost:5300'), 'http://localhost:5300');
    expect(AppConfig.normalise('http://localhost:5080///', fallbackOrigin: 'x'), 'http://localhost:5080');
  });
}
