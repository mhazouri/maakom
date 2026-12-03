import 'dart:async';
import 'dart:convert';

import 'package:http/http.dart' as http;
import 'package:shared_preferences/shared_preferences.dart';

import '../theme/app_theme.dart';
import 'app_config.dart';

/// Resolves the deployment's brand before `runApp`:
/// API `GET /api/app/branding` (configured with `MAAKOM_BRAND`) → last brand seen on this device → compile-time
/// default (`--dart-define=MAAKOM_BRAND=classic`, otherwise `maakum`).
///
/// Start-up is never held up for long (this is an emergency app): with a remembered brand the API gets
/// [cachedWait]; without one, [firstRunWait]. A late answer is still stored and applies at the next start.
class BrandLoader {
  BrandLoader._();

  static const prefsKey = 'maakom.brand';
  static const String _compiled = String.fromEnvironment('MAAKOM_BRAND', defaultValue: 'maakum');

  static BrandId get compiledDefault => BrandId.tryParse(_compiled) ?? BrandId.fallback;

  static Future<BrandId> resolve(
    AppConfig config,
    SharedPreferences prefs, {
    http.Client? client,
    Duration cachedWait = const Duration(milliseconds: 800),
    Duration firstRunWait = const Duration(seconds: 3),
  }) async {
    final cached = BrandId.tryParse(prefs.getString(prefsKey));
    final fromApi = await _fetch(config, prefs, client).timeout(cached == null ? firstRunWait : cachedWait, onTimeout: () => null);
    return fromApi ?? cached ?? compiledDefault;
  }

  static Future<BrandId?> _fetch(AppConfig config, SharedPreferences prefs, http.Client? client) async {
    try {
      final c = client ?? http.Client();
      final res = await c.get(config.api('/api/app/branding'), headers: const {'Accept': 'application/json', 'Cache-Control': 'no-cache'})
          .timeout(const Duration(seconds: 10));
      if (res.statusCode != 200) return null;
      final json = jsonDecode(utf8.decode(res.bodyBytes));
      final id = json is Map<String, dynamic> ? BrandId.tryParse(json['brand']) : null;
      if (id != null) await prefs.setString(prefsKey, id.name);
      return id;
    } catch (_) {
      return null; // offline / API unavailable
    }
  }
}
