import 'dart:convert';

import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

import '../platform/web_bridge.dart' as web_bridge;

/// OAuth credentials held for the signed-in citizen.
class Credentials {
  Credentials({required this.access, required this.expiresAt, this.refresh, this.idHint});

  final String? access;
  final DateTime expiresAt;
  final String? refresh;

  /// ID credential, only used as `id_token_hint` when signing out.
  final String? idHint;

  bool get hasValidAccess => access != null && DateTime.now().isBefore(expiresAt.subtract(const Duration(seconds: 60)));

  Credentials withoutAccess() => Credentials(access: null, expiresAt: DateTime.fromMillisecondsSinceEpoch(0), refresh: refresh, idHint: idHint);

  Map<String, dynamic> toJson() => {'a': access, 'e': expiresAt.toUtc().toIso8601String(), 'r': refresh, 'i': idHint};

  static Credentials? fromJsonString(String? raw) {
    if (raw == null || raw.isEmpty) return null;
    try {
      final j = jsonDecode(raw) as Map<String, dynamic>;
      return Credentials(
        access: j['a'] as String?,
        expiresAt: DateTime.tryParse(j['e'] as String? ?? '') ?? DateTime.fromMillisecondsSinceEpoch(0),
        refresh: j['r'] as String?,
        idHint: j['i'] as String?,
      );
    } catch (_) {
      return null;
    }
  }
}

abstract class SessionStore {
  Future<Credentials?> read();
  Future<void> write(Credentials value);
  Future<void> clear();

  factory SessionStore.platform() => kIsWeb ? WebSessionStore() : SecureSessionStore();
}

/// Android Keystore / iOS Keychain backed storage (flutter_secure_storage).
class SecureSessionStore implements SessionStore {
  SecureSessionStore([FlutterSecureStorage? storage]) : _storage = storage ?? const FlutterSecureStorage();
  final FlutterSecureStorage _storage;
  static const _slot = 'maakom.session.mobile.v1';

  @override
  Future<Credentials?> read() async {
    try {
      return Credentials.fromJsonString(await _storage.read(key: _slot));
    } catch (_) {
      return null;
    }
  }

  @override
  Future<void> write(Credentials value) => _storage.write(key: _slot, value: jsonEncode(value.toJson()));

  @override
  Future<void> clear() => _storage.delete(key: _slot);
}

/// Browser storage: the access credential stays in memory only; the refresh credential and ID hint are kept in
/// `sessionStorage` (cleared when the tab closes) so a page reload can silently renew the session.
class WebSessionStore implements SessionStore {
  static const _slot = 'maakom.session.web.v1';
  Credentials? _memory;

  @override
  Future<Credentials?> read() async {
    if (_memory != null) return _memory;
    return Credentials.fromJsonString(web_bridge.sessionGet(_slot))?.withoutAccess();
  }

  @override
  Future<void> write(Credentials value) async {
    _memory = value;
    web_bridge.sessionSet(_slot, jsonEncode(value.withoutAccess().toJson()));
  }

  @override
  Future<void> clear() async {
    _memory = null;
    web_bridge.sessionSet(_slot, null);
  }
}

/// In-memory store for tests.
class MemorySessionStore implements SessionStore {
  Credentials? value;
  @override
  Future<Credentials?> read() async => value;
  @override
  Future<void> write(Credentials v) async => value = v;
  @override
  Future<void> clear() async => value = null;
}
