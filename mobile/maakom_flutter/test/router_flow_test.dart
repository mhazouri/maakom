import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:maakom_citizen/core/state/app_state.dart';
import 'package:maakom_citizen/router.dart';
import 'package:maakom_citizen/theme/app_theme.dart';

import 'support/harness.dart';

void main() {
  testWidgets('first run: language → onboarding → privacy → sign-in (real router & guards)', (tester) async {
    tester.view.physicalSize = const Size(1080, 2400);
    tester.view.devicePixelRatio = 2.5;
    addTearDown(tester.view.reset);

    final h = await Harness.create(locale: 'ar');
    h.app
      ..languageChosen = false
      ..onboardingDone = false
      ..phase = SessionPhase.signedOut;
    final router = buildRouter(h.app);
    await tester.pumpWidget(h.wrap(router: router));
    await tester.pumpAndSettle();

    // Arabic is the default language.
    expect(find.text('اختر لغتك'), findsOneWidget);
    await tester.tap(find.text('English'));
    await tester.pumpAndSettle();
    expect(h.app.locale, 'en');
    expect(h.app.languageChosen, isFalse, reason: 'selecting is not confirming');
    await tester.tap(find.text('Continue'));
    await tester.pumpAndSettle();

    expect(find.text('Emergency help abroad'), findsOneWidget);
    await tester.tap(find.text('Skip'));
    await tester.pumpAndSettle();

    expect(find.text('Privacy & permissions'), findsOneWidget);
    expect(find.textContaining('Push notifications are not configured'), findsOneWidget);
    await tester.scrollUntilVisible(find.text('I understand – continue'), 200, scrollable: find.byType(Scrollable).first);
    await tester.tap(find.text('I understand – continue'));
    await tester.pumpAndSettle();

    expect(find.text('Sign in to ${Brand.nameEn}'), findsOneWidget);
    expect(find.text('National ID (Nafath – simulated)'), findsOneWidget);
    expect(find.text('Username and password'), findsOneWidget);
    expect(router.routerDelegate.currentConfiguration.uri.path, '/signin');

    // Protected deep links are remembered and restored after sign-in.
    router.go('/cases/abc');
    await tester.pumpAndSettle();
    expect(router.routerDelegate.currentConfiguration.uri.path, '/signin');
    expect(h.app.pendingDeepLink, '/cases/abc');
  });
}
