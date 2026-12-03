import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:go_router/go_router.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:maakom_citizen/config/app_config.dart';
import 'package:maakom_citizen/core/auth/auth_service.dart';
import 'package:maakom_citizen/core/auth/session_store.dart';
import 'package:maakom_citizen/core/http/api_client.dart';
import 'package:maakom_citizen/core/http/maakom_api.dart';
import 'package:maakom_citizen/core/location/location_service.dart';
import 'package:maakom_citizen/core/models/models.dart';
import 'package:maakom_citizen/core/realtime/realtime_service.dart';
import 'package:maakom_citizen/core/sos/sos_queue.dart';
import 'package:maakom_citizen/core/state/app_state.dart';
import 'package:maakom_citizen/core/state/json_cache.dart';
import 'package:maakom_citizen/l10n/strings.dart';
import 'package:maakom_citizen/theme/app_theme.dart';
import 'package:provider/provider.dart';
import 'package:shared_preferences/shared_preferences.dart';

class FakeAuthProvider implements AuthProvider {
  @override
  Future<String?> accessCredential() async => 'test-access';
  @override
  Future<bool> refresh() async => false;
}

class FakeLocation extends LocationService {
  FakeLocation({this.fix});
  final LocationFix? fix;
  int captures = 0;
  @override
  Future<LocationResult> capture({required String preference, Duration timeout = const Duration(seconds: 12)}) async {
    captures++;
    if (preference == 'Never') return LocationResult.failed(LocationFailure.disabledByPreference);
    return fix == null ? LocationResult.failed(LocationFailure.unavailable) : LocationResult.ok(fix!);
  }
}

/// Routes fake HTTP calls by "METHOD /path".
typedef FakeRoute = Future<http.Response> Function(http.Request request);

class FakeBackend {
  final Map<String, FakeRoute> routes = {};
  final List<http.Request> requests = [];

  http.Client get client => MockClient((req) async {
        requests.add(req);
        final key = '${req.method} ${req.url.path}';
        final handler = routes[key];
        if (handler == null) return http.Response('{"error":{"message":"no fake for $key"}}', 404);
        return handler(req);
      });

  void json(String key, Object? body, {int status = 200}) =>
      routes[key] = (_) async => http.Response.bytes(utf8.encode(jsonEncode(body)), status, headers: {'content-type': 'application/json; charset=utf-8'});

  List<http.Request> calls(String key) => requests.where((r) => '${r.method} ${r.url.path}' == key).toList();
}

Json profileJson({String trip = 'FR'}) => {
      'id': 'cit-1',
      'nationalIdMasked': '1•••••0002',
      'fullNameEn': 'Sara Al-Qahtani',
      'fullNameAr': 'سارة القحطاني',
      'dateOfBirth': '1986-03-03',
      'locationSharing': 'OnEmergencyOnly',
      'currentTrip': {
        'id': 't1',
        'destinationCountryCode': trip,
        'destinationNameEn': 'France',
        'destinationNameAr': 'فرنسا',
        'departedAt': '2026-11-30T05:43:54Z',
        'status': 'Abroad',
        'source': 'BorderEvent',
      },
      'dependents': [],
      'emergencyContacts': [],
      'followedCitizens': [],
    };

Json cardJson(String status) => {
      'status': status,
      'citizenNameEn': 'Sara Al-Qahtani',
      'citizenNameAr': 'سارة القحطاني',
      'nationalIdMasked': '1•••••0002',
      'certificateNumber': 'MKC-2026-0100001',
      'policyCode': 'MKP-EMG-01',
      'policyNameEn': "MA'AKOM Emergency Travel Medical (demonstration)",
      'policyNameAr': 'معكم للطوارئ الطبية أثناء السفر (تجريبي)',
      'insurerNameEn': 'Gulf Shield Insurance (fictional)',
      'insurerNameAr': 'درع الخليج للتأمين (افتراضية)',
      'validFrom': status == 'Active' ? '2026-11-30T05:43:54Z' : null,
      'destinationNameEn': 'France',
      'destinationNameAr': 'فرنسا',
      'overallLimit': 500000,
      'currency': 'SAR',
      'disclaimer': 'Demonstration coverage only – not an approved national insurance policy.',
      'disclaimerAr': 'تغطية تجريبية فقط – ليست وثيقة تأمين وطنية معتمدة.',
    };

class Harness {
  Harness._(this.app, this.backend, this.location);
  final AppState app;
  final FakeBackend backend;
  final FakeLocation location;

  static Future<Harness> create({String locale = 'ar', FakeBackend? backend, LocationFix? fix}) async {
    SharedPreferences.setMockInitialValues({});
    final prefs = await SharedPreferences.getInstance();
    final be = backend ?? FakeBackend();
    const config = AppConfig(apiBaseUrl: 'http://api.test', demoMode: true);
    final api = MaakomApi(ApiClient(baseUrl: config.apiBaseUrl, auth: FakeAuthProvider(), client: be.client, language: () => locale));
    final sos = SosQueue(store: PrefsSosStore(prefs), send: api.sos, autoRetry: false);
    final loc = FakeLocation(fix: fix);
    final app = AppState(
      config: config,
      prefs: prefs,
      auth: AuthService(config: config, store: MemorySessionStore(), client: be.client),
      api: api,
      sos: sos,
      realtime: RealtimeService(apiBaseUrl: config.apiBaseUrl, accessCredential: () async => null),
      cache: JsonCache(prefs),
      location: loc,
      enableConnectivity: false,
    )
      ..locale = locale
      ..languageChosen = true
      ..onboardingDone = true
      ..phase = SessionPhase.signedIn
      ..profile = CitizenProfile.fromJson(profileJson())
      ..card = InsuranceCard.fromJson(cardJson('Active'));
    return Harness._(app, be, loc);
  }

  /// Wraps [child] (or a router) with providers, localisation and theme; animations disabled.
  Widget wrap({Widget? child, GoRouter? router}) {
    Widget builder(BuildContext ctx, Widget? c) => MediaQuery(data: MediaQuery.of(ctx).copyWith(disableAnimations: true), child: c!);
    const delegates = [GlobalMaterialLocalizations.delegate, GlobalWidgetsLocalizations.delegate, GlobalCupertinoLocalizations.delegate];
    return MultiProvider(
      providers: [ChangeNotifierProvider<AppState>.value(value: app), ChangeNotifierProvider<SosQueue>.value(value: app.sos)],
      child: Consumer<AppState>(builder: (context, a, _) {
        final locale = Locale(a.locale);
        final theme = AppTheme.build(arabic: a.arabic);
        return router != null
            ? MaterialApp.router(routerConfig: router, locale: locale, supportedLocales: S.locales, localizationsDelegates: delegates, theme: theme, builder: builder)
            : MaterialApp(home: child, locale: locale, supportedLocales: S.locales, localizationsDelegates: delegates, theme: theme, builder: builder);
      }),
    );
  }

}
