import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_web_plugins/url_strategy.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'app.dart';
import 'config/app_config.dart';
import 'config/brand_loader.dart';
import 'core/auth/auth_service.dart';
import 'core/auth/session_store.dart';
import 'core/http/api_client.dart';
import 'core/http/maakom_api.dart';
import 'core/realtime/realtime_service.dart';
import 'core/sos/sos_queue.dart';
import 'core/state/app_state.dart';
import 'core/state/json_cache.dart';
import 'theme/app_theme.dart';

class _AuthAdapter implements AuthProvider {
  _AuthAdapter(this.auth);
  final AuthService auth;
  @override
  Future<String?> accessCredential() => auth.accessCredential();
  @override
  Future<bool> refresh() => auth.refresh();
}

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  usePathUrlStrategy();
  final initialUri = Uri.base;
  await initializeDateFormatting();

  final config = await AppConfig.load();
  final prefs = await SharedPreferences.getInstance();
  Brand.activate(await BrandLoader.resolve(config, prefs));
  final auth = AuthService(config: config, store: SessionStore.platform());
  late final AppState app;
  final client = ApiClient(baseUrl: config.apiBaseUrl, auth: _AuthAdapter(auth), language: () => app.locale);
  final api = MaakomApi(client);
  final sos = SosQueue(store: PrefsSosStore(prefs), send: api.sos);
  final realtime = RealtimeService(apiBaseUrl: config.apiBaseUrl, accessCredential: auth.accessCredential);
  app = AppState(config: config, prefs: prefs, auth: auth, api: api, sos: sos, realtime: realtime, cache: JsonCache(prefs));

  runApp(MaakomApp(app: app));
  unawaited(app.start(initialUri));
}
