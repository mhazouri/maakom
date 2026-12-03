import 'dart:convert';

import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as http;

import '../core/platform/web_bridge.dart' as web_bridge;

/// Runtime configuration.
///
/// * Web: `config.json` next to `index.html` (resolved against the document base URI, so it works with
///   `--base-href /citizen/`). `apiBaseUrl: ""` means "same origin as the page".
/// * Mobile: compile-time `--dart-define=MAAKOM_API=http://10.0.2.2:8080` (Android emulator default) and
///   optionally `--dart-define=MAAKOM_DEMO=false`.
class AppConfig {
  const AppConfig({required this.apiBaseUrl, required this.demoMode});

  /// Absolute API origin without a trailing slash, e.g. `http://localhost:5080`.
  final String apiBaseUrl;
  final bool demoMode;

  static const String _mobileApi = String.fromEnvironment('MAAKOM_API', defaultValue: 'http://10.0.2.2:8080');
  static const bool _mobileDemo = bool.fromEnvironment('MAAKOM_DEMO', defaultValue: true);

  Uri api(String path, [Map<String, dynamic>? query]) {
    final q = <String, String>{};
    query?.forEach((k, v) {
      if (v != null) q[k] = v.toString();
    });
    final uri = Uri.parse('$apiBaseUrl$path');
    return q.isEmpty ? uri : uri.replace(queryParameters: {...uri.queryParameters, ...q});
  }

  static String normalise(String raw, {required String fallbackOrigin}) {
    var value = raw.trim();
    if (value.isEmpty) value = fallbackOrigin;
    while (value.endsWith('/')) {
      value = value.substring(0, value.length - 1);
    }
    return value;
  }

  static Future<AppConfig> load({http.Client? client}) async {
    if (!kIsWeb) {
      return AppConfig(apiBaseUrl: normalise(_mobileApi, fallbackOrigin: _mobileApi), demoMode: _mobileDemo);
    }
    final base = web_bridge.documentBaseUri();
    final origin = Uri.base.origin;
    try {
      final c = client ?? http.Client();
      final res = await c
          .get(base.resolve('config.json').replace(queryParameters: {'v': DateTime.now().millisecondsSinceEpoch.toString()}))
          .timeout(const Duration(seconds: 10));
      if (res.statusCode == 200) {
        final json = jsonDecode(utf8.decode(res.bodyBytes)) as Map<String, dynamic>;
        return AppConfig(
          apiBaseUrl: normalise((json['apiBaseUrl'] as String?) ?? '', fallbackOrigin: origin),
          demoMode: (json['demoMode'] as bool?) ?? true,
        );
      }
    } catch (_) {
      // Fall through to same-origin defaults.
    }
    return AppConfig(apiBaseUrl: origin, demoMode: true);
  }
}
