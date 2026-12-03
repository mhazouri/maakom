import 'dart:async';

import 'package:connectivity_plus/connectivity_plus.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/widgets.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:uuid/uuid.dart';

import '../../config/app_config.dart';
import '../auth/auth_service.dart';
import '../http/api_exception.dart';
import '../http/maakom_api.dart';
import '../location/location_service.dart';
import '../media/media_service.dart';
import '../models/models.dart';
import '../realtime/realtime_service.dart';
import '../sos/sos_queue.dart';
import 'json_cache.dart';

enum SessionPhase { starting, signedOut, signingIn, signedIn }

class InAppToast {
  InAppToast({required this.title, this.body, this.caseId, this.severity});
  final String title;
  final String? body;
  final String? caseId;
  final String? severity;
}

/// Application-wide state: preferences, session, citizen data shown on the home screen, real-time wiring and the
/// lifecycle/connectivity triggers of the offline SOS queue.
class AppState extends ChangeNotifier with WidgetsBindingObserver {
  AppState({
    required this.config,
    required this.prefs,
    required this.auth,
    required this.api,
    required this.sos,
    required this.realtime,
    required this.cache,
    LocationService? location,
    MediaService? media,
    this.enableConnectivity = true,
  })  : location = location ?? LocationService(),
        media = media ?? MediaService();

  final AppConfig config;
  final SharedPreferences prefs;
  final AuthService auth;
  final MaakomApi api;
  final SosQueue sos;
  final RealtimeService realtime;
  final JsonCache cache;
  final LocationService location;
  final MediaService media;
  final bool enableConnectivity;

  static const _kLocale = 'maakom.locale';
  static const _kLanguageChosen = 'maakom.languageChosen';
  static const _kOnboarding = 'maakom.onboardingDone.v1';
  static const _kDeviceId = 'maakom.deviceId';
  static const _kCountries = 'countries';

  String locale = 'ar';
  bool languageChosen = false;
  bool onboardingDone = false;
  SessionPhase phase = SessionPhase.starting;
  String? authError;
  String? pendingDeepLink;

  MeDto? me;
  CitizenProfile? profile;
  InsuranceCard? card;
  CaseSummary? activeCase;
  int unreadNotifications = 0;
  List<Country> countries = [];
  bool homeLoading = false;
  Object? homeError;
  DateTime? homeCachedAt;
  DeviceCapability? deviceCapability;

  final StreamController<String> _crashAlerts = StreamController<String>.broadcast();
  final StreamController<InAppToast> _toasts = StreamController<InAppToast>.broadcast();
  final Set<String> _shownCrash = {};
  final List<StreamSubscription<dynamic>> _subs = [];
  Timer? _activeCaseDebounce;

  Stream<String> get crashAlerts => _crashAlerts.stream;
  Stream<InAppToast> get toasts => _toasts.stream;
  bool get arabic => locale == 'ar';
  String get locationPreference => profile?.locationSharing ?? 'OnEmergencyOnly';

  String get deviceId {
    var id = prefs.getString(_kDeviceId);
    if (id == null) {
      id = const Uuid().v4();
      prefs.setString(_kDeviceId, id);
    }
    return id;
  }

  Country? countryByCode(String? code) {
    if (code == null) return null;
    for (final c in countries) {
      if (c.code.toUpperCase() == code.toUpperCase()) return c;
    }
    return null;
  }

  /// The country the citizen is in (current trip), if known.
  String? get currentCountryCode => profile?.currentTrip?.isAbroad == true ? profile!.currentTrip!.countryCode : null;

  /// Local emergency number for the current country (falls back to 112, the international GSM emergency number).
  String get localEmergencyNumber => countryByCode(currentCountryCode)?.emergencyNumber ?? '112';

  Future<void> start(Uri initialUri) async {
    locale = prefs.getString(_kLocale) ?? 'ar';
    languageChosen = prefs.getBool(_kLanguageChosen) ?? false;
    onboardingDone = prefs.getBool(_kOnboarding) ?? false;
    final cachedCountries = cache.get(_kCountries)?.data;
    if (cachedCountries is List) countries = parseList(cachedCountries, Country.fromJson);
    WidgetsBinding.instance.addObserver(this);
    auth.onSessionExpired = _handleSessionExpired;

    if (kIsWeb && AuthService.isWebCallback(initialUri)) {
      try {
        await auth.completeWebCallback(initialUri);
      } catch (e) {
        authError = e is AuthException ? (e.description ?? e.code) : e.toString();
      }
    }

    await sos.init();
    _subs.add(sos.deliveries.listen((_) => refreshActiveCase()));
    _subs.add(realtime.stream.listen(_onRealtime));
    if (enableConnectivity) {
      try {
        _subs.add(Connectivity().onConnectivityChanged.listen((results) {
          if (results.any((r) => r != ConnectivityResult.none)) _onReconnected();
        }));
      } catch (_) {}
    }

    final restored = await auth.restore();
    if (restored && auth.isSignedIn) {
      await _onSignedIn();
    } else {
      phase = SessionPhase.signedOut;
      notifyListeners();
    }
  }

  // ------------------------------------------------------------------ preferences
  Future<void> setLocale(String value, {bool markChosen = true}) async {
    locale = value;
    await prefs.setString(_kLocale, value);
    if (markChosen) {
      languageChosen = true;
      await prefs.setBool(_kLanguageChosen, true);
    }
    notifyListeners();
  }

  Future<void> confirmLanguageChoice() async {
    languageChosen = true;
    await prefs.setBool(_kLanguageChosen, true);
    notifyListeners();
  }

  Future<void> completeOnboarding() async {
    onboardingDone = true;
    await prefs.setBool(_kOnboarding, true);
    notifyListeners();
  }

  // ------------------------------------------------------------------ session
  Future<void> signIn() async {
    authError = null;
    phase = SessionPhase.signingIn;
    notifyListeners();
    try {
      await auth.signIn(uiLocale: locale);
      if (!kIsWeb) await _onSignedIn();
    } catch (e) {
      authError = e is AuthException ? (e.code == 'cancelled' ? null : (e.description ?? e.code)) : errorString(e);
      phase = SessionPhase.signedOut;
      notifyListeners();
    }
  }

  Future<void> _onSignedIn() async {
    phase = SessionPhase.signedIn;
    notifyListeners();
    try {
      me = await api.me();
      if (me!.citizenId == null) {
        authError = 'not_citizen';
        await auth.forgetLocalSession();
        phase = SessionPhase.signedOut;
        notifyListeners();
        return;
      }
    } catch (_) {
      // Offline: continue with cached data.
    }
    unawaited(realtime.start());
    unawaited(sos.processNow(force: true));
    await refreshHome();
    unawaited(loadCountries());
    unawaited(checkPendingCrash());
    unawaited(registerDevice().then((_) {}, onError: (_) {}));
  }

  void _handleSessionExpired() {
    if (phase != SessionPhase.signedIn) return;
    authError = 'session_expired';
    _resetSessionData();
    phase = SessionPhase.signedOut;
    notifyListeners();
  }

  void _resetSessionData() {
    unawaited(realtime.stop());
    me = null;
    profile = null;
    card = null;
    activeCase = null;
    unreadNotifications = 0;
    deviceCapability = null;
    _shownCrash.clear();
  }

  Future<void> signOut() async {
    await sos.clearAll();
    await cache.clearAll();
    _resetSessionData();
    phase = SessionPhase.signedOut;
    notifyListeners();
    await auth.signOut();
  }

  // ------------------------------------------------------------------ data
  Future<void> refreshHome({bool silent = false}) async {
    if (phase != SessionPhase.signedIn) return;
    if (!silent) {
      homeLoading = true;
      notifyListeners();
    }
    try {
      final results = await Future.wait([
        api.client.get('/api/app/citizen/profile'),
        api.client.get('/api/app/citizen/insurance-card'),
        api.client.get('/api/app/citizen/active-case'),
        api.notifications(max: 1),
      ]);
      profile = CitizenProfile.fromJson(Map<String, dynamic>.from(results[0] as Map));
      card = InsuranceCard.fromJson(Map<String, dynamic>.from(results[1] as Map));
      activeCase = results[2] == null ? null : CaseSummary.fromJson(Map<String, dynamic>.from(results[2] as Map));
      unreadNotifications = (results[3] as NotificationList).unreadCount;
      homeError = null;
      homeCachedAt = null;
      await cache.put('home', {'profile': results[0], 'card': results[1], 'activeCase': results[2]});
    } catch (e) {
      homeError = e;
      final c = cache.get('home');
      if (c?.data is Map && profile == null) {
        final m = Map<String, dynamic>.from(c!.data as Map);
        if (m['profile'] is Map) profile = CitizenProfile.fromJson(Map<String, dynamic>.from(m['profile'] as Map));
        if (m['card'] is Map) card = InsuranceCard.fromJson(Map<String, dynamic>.from(m['card'] as Map));
        if (m['activeCase'] is Map) activeCase = CaseSummary.fromJson(Map<String, dynamic>.from(m['activeCase'] as Map));
        homeCachedAt = c.savedAt;
      }
    } finally {
      homeLoading = false;
      notifyListeners();
    }
  }

  Future<void> refreshProfile() async {
    try {
      profile = await api.profile();
      notifyListeners();
    } catch (_) {}
  }

  void setProfile(CitizenProfile p) {
    profile = p;
    notifyListeners();
  }

  Future<void> refreshActiveCase() async {
    try {
      activeCase = await api.activeCase();
      notifyListeners();
    } catch (_) {}
  }

  Future<void> refreshUnread() async {
    try {
      unreadNotifications = (await api.notifications(max: 1)).unreadCount;
      notifyListeners();
    } catch (_) {}
  }

  Future<void> refreshCard() async {
    try {
      card = await api.insuranceCard();
      notifyListeners();
    } catch (_) {}
  }

  Future<void> loadCountries() async {
    try {
      final list = await api.countries();
      list.sort((a, b) => a.name(arabic).compareTo(b.name(arabic)));
      countries = list;
      await cache.put(_kCountries, list.map((c) => c.toJson()).toList());
      notifyListeners();
    } catch (_) {}
  }

  Future<DeviceCapability> registerDevice() async {
    final platform = kIsWeb ? 'Web' : (defaultTargetPlatform == TargetPlatform.iOS ? 'IOS' : 'Android');
    final cap = await api.registerDevice(deviceId: deviceId, platform: platform, appVersion: '1.0.0');
    deviceCapability = cap;
    notifyListeners();
    return cap;
  }

  Future<void> checkPendingCrash() async {
    if (phase != SessionPhase.signedIn) return;
    try {
      final pending = await api.pendingCrashEvents();
      for (final e in pending) {
        if (e.confirmationDeadline != null && e.confirmationDeadline!.isAfter(DateTime.now())) _raiseCrash(e.id);
      }
    } catch (_) {}
  }

  void _raiseCrash(String id) {
    if (_shownCrash.add(id)) _crashAlerts.add(id);
  }

  // ------------------------------------------------------------------ real time & lifecycle
  void _onRealtime(RealtimeEvent e) {
    switch (e.name) {
      case 'caseChanged':
        _activeCaseDebounce?.cancel();
        _activeCaseDebounce = Timer(const Duration(milliseconds: 400), refreshActiveCase);
      case 'notification':
        unreadNotifications++;
        notifyListeners();
        _toasts.add(InAppToast(
          title: arabic ? (e.data['titleAr'] ?? e.data['titleEn'] ?? '').toString() : (e.data['titleEn'] ?? e.data['titleAr'] ?? '').toString(),
          body: (arabic ? e.data['bodyAr'] : e.data['bodyEn'])?.toString(),
          caseId: e.data['caseId']?.toString(),
          severity: e.data['severity']?.toString(),
        ));
      case 'crashDetected':
        final id = e.data['crashEventId']?.toString();
        if (id != null) _raiseCrash(id);
      case 'coverageChanged':
        refreshCard();
      case 'resynced':
        refreshHome(silent: true);
        checkPendingCrash();
    }
  }

  void _onReconnected() {
    unawaited(sos.processNow(force: true));
    if (phase == SessionPhase.signedIn) unawaited(realtime.ensureConnected());
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) {
      unawaited(sos.processNow(force: true));
      if (phase == SessionPhase.signedIn) {
        unawaited(realtime.ensureConnected());
        unawaited(checkPendingCrash());
        unawaited(refreshHome(silent: true));
      }
    }
  }

  static String errorString(Object e) => e is ApiException ? e.describe() : e.toString();

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    for (final s in _subs) {
      s.cancel();
    }
    _activeCaseDebounce?.cancel();
    _crashAlerts.close();
    _toasts.close();
    super.dispose();
  }
}
