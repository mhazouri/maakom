import 'dart:convert';
import 'dart:math';

import 'package:crypto/crypto.dart';

/// RFC 7636 helpers (Proof Key for Code Exchange, S256).
class Pkce {
  Pkce._();

  static const _unreserved = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~';

  /// A high-entropy code verifier (43–128 characters from the unreserved set).
  static String generateVerifier({int length = 64, Random? random}) {
    if (length < 43 || length > 128) {
      throw ArgumentError.value(length, 'length', 'must be between 43 and 128');
    }
    final r = random ?? Random.secure();
    return List.generate(length, (_) => _unreserved[r.nextInt(_unreserved.length)]).join();
  }

  /// BASE64URL(SHA256(ASCII(verifier))) without padding.
  static String challengeS256(String verifier) {
    final digest = sha256.convert(ascii.encode(verifier));
    return base64UrlNoPad(digest.bytes);
  }

  /// Opaque random value for `state` / `nonce`.
  static String randomState({int bytes = 24, Random? random}) {
    final r = random ?? Random.secure();
    return base64UrlNoPad(List<int>.generate(bytes, (_) => r.nextInt(256)));
  }

  static String base64UrlNoPad(List<int> bytes) => base64Url.encode(bytes).replaceAll('=', '');
}

/// Data persisted across the browser redirect (or held in memory on mobile) while the user signs in.
class PkceTransaction {
  PkceTransaction({required this.verifier, required this.state, required this.redirectUri, this.nonce});

  final String verifier;
  final String state;
  final String redirectUri;
  final String? nonce;

  Map<String, dynamic> toJson() => {'verifier': verifier, 'state': state, 'redirectUri': redirectUri, 'nonce': nonce};

  static PkceTransaction? tryParse(String? raw) {
    if (raw == null || raw.isEmpty) return null;
    try {
      final j = jsonDecode(raw) as Map<String, dynamic>;
      return PkceTransaction(
        verifier: j['verifier'] as String,
        state: j['state'] as String,
        redirectUri: j['redirectUri'] as String,
        nonce: j['nonce'] as String?,
      );
    } catch (_) {
      return null;
    }
  }

  static PkceTransaction create(String redirectUri, {Random? random}) => PkceTransaction(
        verifier: Pkce.generateVerifier(random: random),
        state: Pkce.randomState(random: random),
        nonce: Pkce.randomState(random: random),
        redirectUri: redirectUri,
      );
}
