import 'dart:convert';

import 'package:shared_preferences/shared_preferences.dart';

/// Last-known API responses for offline display (case detail, home data). Never contains credentials.
class JsonCache {
  JsonCache(this.prefs);
  final SharedPreferences prefs;
  static const _prefix = 'maakom.cache.';

  Future<void> put(String key, Object? json) async {
    await prefs.setString('$_prefix$key', jsonEncode({'at': DateTime.now().toUtc().toIso8601String(), 'data': json}));
  }

  CachedJson? get(String key) {
    final raw = prefs.getString('$_prefix$key');
    if (raw == null) return null;
    try {
      final j = jsonDecode(raw) as Map<String, dynamic>;
      return CachedJson(j['data'], DateTime.parse(j['at'] as String));
    } catch (_) {
      return null;
    }
  }

  Future<void> clearAll() async {
    for (final k in prefs.getKeys().where((k) => k.startsWith(_prefix)).toList()) {
      await prefs.remove(k);
    }
  }
}

class CachedJson {
  CachedJson(this.data, this.savedAt);
  final Object? data;
  final DateTime savedAt;
}
