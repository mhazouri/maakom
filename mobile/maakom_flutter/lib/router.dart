import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import 'core/state/app_state.dart';
import 'features/auth/sign_in_screen.dart';
import 'features/cases/case_screen.dart';
import 'features/cases/my_cases_screen.dart';
import 'features/chat/chat_screen.dart';
import 'features/content/content_screen.dart';
import 'features/crash/crash_alert_screen.dart';
import 'features/crash/crash_settings_screen.dart';
import 'features/documents/documents_screen.dart';
import 'features/embassies/embassies_screen.dart';
import 'features/embassies/emergency_numbers_screen.dart';
import 'features/evacuation/evacuation_screen.dart';
import 'features/home/home_screen.dart';
import 'features/home/shell.dart';
import 'features/hospitals/hospitals_screen.dart';
import 'features/insurance/future_insurance_screen.dart';
import 'features/insurance/insurance_screen.dart';
import 'features/insurance/policy_screen.dart';
import 'features/more/more_screen.dart';
import 'features/notifications/notifications_screen.dart';
import 'features/onboarding/language_screen.dart';
import 'features/onboarding/onboarding_screen.dart';
import 'features/onboarding/permissions_screen.dart';
import 'features/onboarding/splash_screen.dart';
import 'features/profile/contacts_screen.dart';
import 'features/profile/family_screen.dart';
import 'features/profile/profile_screen.dart';
import 'features/settings/location_settings_screen.dart';
import 'features/sos/sos_screen.dart';
import 'features/trips/trips_screen.dart';

final rootNavigatorKey = GlobalKey<NavigatorState>();

const _publicPrefixes = ['/splash', '/welcome', '/signin'];

GoRouter buildRouter(AppState app) {
  return GoRouter(
    navigatorKey: rootNavigatorKey,
    initialLocation: '/splash',
    refreshListenable: app,
    redirect: (context, state) {
      final loc = state.matchedLocation;
      final isPublic = _publicPrefixes.any(loc.startsWith);
      if (!isPublic && loc != '/' && app.phase != SessionPhase.signedIn) {
        app.pendingDeepLink ??= state.uri.path;
      }
      if (app.phase == SessionPhase.starting) return loc == '/splash' ? null : '/splash';
      if (!app.languageChosen) return loc == '/welcome/language' ? null : '/welcome/language';
      if (!app.onboardingDone) {
        if (loc == '/welcome/language') return '/welcome';
        return loc.startsWith('/welcome') ? null : '/welcome';
      }
      if (app.phase != SessionPhase.signedIn) return loc == '/signin' ? null : '/signin';
      if (isPublic || loc == '/') {
        final target = app.pendingDeepLink;
        app.pendingDeepLink = null;
        return (target == null || target == '/' || _publicPrefixes.any(target.startsWith)) ? '/home' : target;
      }
      return null;
    },
    routes: [
      GoRoute(path: '/', redirect: (_, _) => '/home'),
      GoRoute(path: '/splash', builder: (_, _) => const SplashScreen()),
      GoRoute(path: '/welcome/language', builder: (_, _) => const LanguageScreen()),
      GoRoute(path: '/welcome', builder: (_, _) => const OnboardingScreen()),
      GoRoute(path: '/welcome/privacy', builder: (_, _) => const PermissionsScreen()),
      GoRoute(path: '/signin', builder: (_, _) => const SignInScreen()),
      StatefulShellRoute.indexedStack(
        builder: (context, state, shell) => HomeShell(shell: shell),
        branches: [
          StatefulShellBranch(routes: [GoRoute(path: '/home', builder: (_, _) => const HomeScreen())]),
          StatefulShellBranch(routes: [GoRoute(path: '/my-cases', builder: (_, _) => const MyCasesScreen())]),
          StatefulShellBranch(routes: [GoRoute(path: '/inbox', builder: (_, _) => const NotificationsScreen())]),
          StatefulShellBranch(routes: [GoRoute(path: '/more', builder: (_, _) => const MoreScreen())]),
        ],
      ),
      GoRoute(path: '/sos', builder: (_, _) => const SosScreen()),
      GoRoute(path: '/cases/:id', builder: (_, s) => CaseScreen(caseId: s.pathParameters['id']!)),
      GoRoute(path: '/cases/:id/chat', builder: (_, s) => ChatScreen(caseId: s.pathParameters['id']!)),
      GoRoute(path: '/cases/:id/documents', builder: (_, s) => DocumentsScreen(caseId: s.pathParameters['id']!)),
      GoRoute(path: '/cases/:id/evacuation', builder: (_, s) => EvacuationScreen(caseId: s.pathParameters['id']!)),
      GoRoute(path: '/insurance', builder: (_, _) => const InsuranceScreen()),
      GoRoute(path: '/insurance/policy', builder: (_, _) => const PolicyScreen()),
      GoRoute(path: '/insurance/extra', builder: (_, _) => const FutureInsuranceScreen()),
      GoRoute(path: '/hospitals', builder: (_, _) => const HospitalsScreen()),
      GoRoute(path: '/embassies', builder: (_, s) => EmbassiesScreen(initialCountry: s.uri.queryParameters['country'])),
      GoRoute(path: '/numbers', builder: (_, _) => const EmergencyNumbersScreen()),
      GoRoute(path: '/safety', builder: (_, _) => const ContentScreen()),
      GoRoute(path: '/trips', builder: (_, _) => const TripsScreen()),
      GoRoute(path: '/profile', builder: (_, _) => const ProfileScreen()),
      GoRoute(path: '/family', builder: (_, _) => const FamilyScreen()),
      GoRoute(path: '/contacts', builder: (_, _) => const ContactsScreen()),
      GoRoute(path: '/privacy', builder: (_, _) => const PermissionsScreen(fromSettings: true)),
      GoRoute(path: '/settings/location', builder: (_, _) => const LocationSettingsScreen()),
      GoRoute(path: '/settings/crash', builder: (_, _) => const CrashSettingsScreen()),
      GoRoute(path: '/notifications', redirect: (_, _) => '/inbox'),
      GoRoute(path: '/crash/:id', builder: (_, s) => CrashAlertScreen(eventId: s.pathParameters['id']!)),
    ],
  );
}
