import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:http/http.dart' as http;
import 'package:maakom_citizen/core/location/location_service.dart';
import 'package:maakom_citizen/core/models/models.dart';
import 'package:maakom_citizen/core/sos/sos_queue.dart';
import 'package:maakom_citizen/features/home/home_screen.dart';
import 'package:maakom_citizen/features/home/sos_button.dart';
import 'package:maakom_citizen/features/insurance/insurance_card_view.dart';
import 'package:maakom_citizen/features/sos/sos_screen.dart';
import 'package:maakom_citizen/features/sos/sos_status.dart';
import 'package:maakom_citizen/l10n/strings.dart';
import 'package:maakom_citizen/theme/app_theme.dart';

import 'support/harness.dart';

GoRouter testRouter(String initial) => GoRouter(initialLocation: initial, routes: [
      GoRoute(path: '/home', builder: (_, _) => const HomeScreen()),
      GoRoute(path: '/sos', builder: (_, _) => const SosScreen()),
      GoRoute(path: '/cases/:id', builder: (_, s) => Scaffold(body: Text('CASE ${s.pathParameters['id']}'))),
      GoRoute(path: '/insurance', builder: (_, _) => const Scaffold(body: Text('INSURANCE'))),
      GoRoute(path: '/inbox', builder: (_, _) => const Scaffold(body: Text('INBOX'))),
    ]);

Future<void> scrollTo(WidgetTester tester, Finder f) async {
  await tester.scrollUntilVisible(f, 200, scrollable: find.byType(Scrollable).first);
  await tester.pump();
}

void setLargeSurface(WidgetTester tester) {
  tester.view.physicalSize = const Size(1080, 2400);
  tester.view.devicePixelRatio = 2.5;
  addTearDown(tester.view.reset);
}

void main() {
  group('SOS button', () {
    testWidgets('is the most prominent control on the home screen (largest, red, above the insurance card)', (tester) async {
      setLargeSurface(tester);
      final h = await Harness.create(locale: 'en');
      await tester.pumpWidget(h.wrap(router: testRouter('/home')));
      await tester.pump();

      final sos = find.byKey(const ValueKey('sos-button'));
      expect(sos, findsOneWidget);
      final sosRect = tester.getRect(sos);
      expect(sosRect.width, greaterThanOrEqualTo(180));
      expect(tester.widget<Material>(sos).color, Brand.sos);

      // Larger than every other tappable control.
      for (final other in [find.byType(FilledButton), find.byType(OutlinedButton), find.byType(IconButton), find.byType(Card)]) {
        for (final e in other.evaluate()) {
          final r = tester.getRect(find.byWidget(e.widget));
          if (r.width * r.height > sosRect.width * sosRect.height) {
            // Cards may be wide but never taller than the SOS button.
            expect(r.height, lessThan(sosRect.height), reason: '${e.widget.runtimeType} must not dominate the SOS button');
          }
        }
      }
      // Appears before the insurance card.
      final cardTop = tester.getTopLeft(find.byType(InsuranceCardView)).dy;
      expect(sosRect.top, lessThan(cardTop));
      // Accessible label.
      expect(find.bySemanticsLabel(RegExp('SOS')), findsWidgets);
    });

    testWidgets('press opens a confirmation step; nothing is sent until the citizen confirms', (tester) async {
      setLargeSurface(tester);
      final backend = FakeBackend()
        ..json('POST /api/app/case/sos', {
          'caseId': 'case-42',
          'referenceNumber': 'MAK-2026-000042',
          'wasDuplicateSubmission': false,
          'persistedAt': '2026-12-03T09:00:00Z',
          'status': 'New',
          'localEmergencyNumber': '112',
          'guidanceEn': 'Received.',
          'guidanceAr': 'تم الاستلام.',
        })
        ..json('GET /api/app/citizen/active-case', null, status: 204);
      final h = await Harness.create(locale: 'en', backend: backend, fix: LocationFix(48.8566, 2.3522, 15));
      await tester.pumpWidget(h.wrap(router: testRouter('/home')));
      await tester.pump();

      await tester.tap(find.byKey(const ValueKey('sos-button')));
      await tester.pumpAndSettle();
      const s = S(false);
      expect(find.text(s.sosTitle), findsOneWidget);
      expect(find.textContaining('${Brand.nameEn} does not dispatch ambulances'), findsWidgets);
      expect(h.location.captures, 1);

      await tester.tap(find.byKey(const ValueKey('life-threatening')));
      await tester.tap(find.byKey(const ValueKey('cat-Cardiac')));
      await tester.pump();

      // First press → confirmation dialog → cancel: no request.
      await scrollTo(tester, find.byKey(const ValueKey('send-sos')));
      await tester.tap(find.byKey(const ValueKey('send-sos')));
      await tester.pumpAndSettle();
      expect(find.text(s.confirmSosTitle), findsOneWidget);
      await tester.tap(find.text(s.cancel));
      await tester.pumpAndSettle();
      expect(backend.calls('POST /api/app/case/sos'), isEmpty);
      expect(h.app.sos.items, isEmpty);

      // Second press → confirm → request stored, sent, acknowledged → case opens.
      await tester.tap(find.byKey(const ValueKey('send-sos')));
      await tester.pumpAndSettle();
      await tester.tap(find.text(s.confirmSend));
      await tester.pump();
      await tester.runAsync(() => h.app.sos.drain());
      await tester.pumpAndSettle();

      final sent = backend.calls('POST /api/app/case/sos');
      expect(sent, hasLength(1));
      final body = sent.single.body;
      expect(body, contains('"category":"Cardiac"'));
      expect(body, contains('"isLifeThreatening":true'));
      expect(body, contains('"latitude":48.8566'));
      expect(body, contains('"countryCode":"FR"'));
      expect(body, contains('"clientRequestId"'));
      expect(find.text('CASE case-42'), findsOneWidget);
      expect(h.app.sos.lastDelivery?.result.referenceNumber, 'MAK-2026-000042');
    });

    testWidgets('offline: the request stays "saved on this device – not yet received"', (tester) async {
      setLargeSurface(tester);
      final backend = FakeBackend()..routes['POST /api/app/case/sos'] = (_) async => throw http.ClientException('offline');
      final h = await Harness.create(locale: 'en', backend: backend);
      await tester.pumpWidget(h.wrap(router: testRouter('/sos')));
      await tester.pumpAndSettle();
      await scrollTo(tester, find.byKey(const ValueKey('send-sos')));
      await tester.tap(find.byKey(const ValueKey('send-sos')));
      await tester.pumpAndSettle();
      await tester.tap(find.text(const S(false).confirmSend));
      await tester.pump();
      await tester.runAsync(() => h.app.sos.drain());
      await tester.pump();
      expect(h.app.sos.items.single.state, SosItemState.failed);
      expect(find.text(const S(false).sosFailedTitle), findsOneWidget);
      expect(find.textContaining('NOT yet received'), findsOneWidget);
      expect(find.textContaining('Received by ${Brand.nameEn}'), findsNothing);
    });
  });

  group('Offline pending indicator', () {
    Future<void> pumpTile(WidgetTester tester, Widget w, {String locale = 'en'}) async {
      final h = await Harness.create(locale: locale);
      await tester.pumpWidget(h.wrap(child: Scaffold(body: Padding(padding: const EdgeInsets.all(8), child: w))));
      await tester.pump();
    }

    PendingSos item(SosItemState st) => PendingSos(
          clientRequestId: 'id-1',
          payload: buildSosPayload(category: 'Accident', lifeThreatening: false, viaWeb: false),
          createdAt: DateTime.utc(2026, 12, 3, 9),
          state: st,
          attempts: st == SosItemState.failed ? 2 : 0,
          nextAttemptAt: st == SosItemState.failed ? DateTime.now().add(const Duration(seconds: 30)) : null,
          lastError: st == SosItemState.rejected ? 'Category is required' : null,
        );

    testWidgets('pending', (tester) async {
      await pumpTile(tester, SosItemTile(item: item(SosItemState.pending), onRetry: () {}, onCancel: () {}));
      expect(find.byKey(const ValueKey('sos-item-pending')), findsOneWidget);
      expect(find.text('Saved on this device'), findsOneWidget);
      expect(find.textContaining('NOT yet received by the operations centre'), findsOneWidget);
      expect(find.text('Cancel request'), findsOneWidget);
    });

    testWidgets('sending', (tester) async {
      await pumpTile(tester, SosItemTile(item: item(SosItemState.sending)));
      expect(find.text('Sending…'), findsOneWidget);
      expect(find.byType(CircularProgressIndicator), findsOneWidget);
      expect(find.text('Cancel request'), findsNothing);
    });

    testWidgets('failed – will retry', (tester) async {
      await pumpTile(tester, SosItemTile(item: item(SosItemState.failed), onRetry: () {}, onCancel: () {}));
      expect(find.text('Failed – will retry'), findsOneWidget);
      expect(find.textContaining('Attempt 2'), findsOneWidget);
      expect(find.textContaining('NOT yet received'), findsOneWidget);
      expect(find.text('Send now'), findsOneWidget);
    });

    testWidgets('rejected shows the server reason', (tester) async {
      await pumpTile(tester, SosItemTile(item: item(SosItemState.rejected), onRetry: () {}, onCancel: () {}));
      expect(find.text('Not accepted – action needed'), findsOneWidget);
      expect(find.text('Category is required'), findsOneWidget);
    });

    testWidgets('received only after the server response, with the reference', (tester) async {
      await pumpTile(tester, SosReceivedCard(result: SosResult(caseId: 'c1', referenceNumber: 'MAK-2026-001234', guidanceEn: 'Call 112 if in danger.'), onOpen: () {}));
      expect(find.text('Received by ${Brand.nameEn}'), findsOneWidget);
      expect(find.text('Reference MAK-2026-001234'), findsOneWidget);
      expect(find.textContaining('Saved on this device'), findsNothing);
    });

    testWidgets('Arabic wording', (tester) async {
      await pumpTile(tester, SosItemTile(item: item(SosItemState.pending)), locale: 'ar');
      expect(find.text('محفوظ على هذا الجهاز'), findsOneWidget);
      expect(find.textContaining('لم يستلمه مركز العمليات بعد'), findsOneWidget);
    });
  });

  group('Insurance card', () {
    Future<void> pumpCard(WidgetTester tester, String status, {String locale = 'en'}) async {
      final h = await Harness.create(locale: locale);
      final card = InsuranceCard.fromJson(cardJson(status));
      await tester.pumpWidget(h.wrap(child: Scaffold(body: ListView(children: [InsuranceCardView(card: card), CardStatusHint(card: card)]))));
      await tester.pump();
    }

    for (final (status, label) in [('Active', 'Active'), ('Inactive', 'Inactive'), ('PendingVerification', 'Pending verification'), ('Expired', 'Expired')]) {
      testWidgets('$status state', (tester) async {
        await pumpCard(tester, status);
        expect(find.descendant(of: find.byKey(const ValueKey('card-status')), matching: find.text(label)), findsOneWidget);
        expect(find.text('MKC-2026-0100001'), findsOneWidget);
        if (status == 'Inactive') expect(find.textContaining('activates automatically'), findsOneWidget);
        if (status == 'PendingVerification') expect(find.textContaining('being verified'), findsOneWidget);
        if (status == 'Active') expect(find.textContaining('activates automatically'), findsNothing);
      });
    }

    testWidgets('tap flips to the back with policy details and the demonstration disclaimer', (tester) async {
      await pumpCard(tester, 'Active');
      expect(find.text('MKP-EMG-01'), findsNothing);
      await tester.tap(find.byType(InsuranceCardView));
      await tester.pumpAndSettle();
      expect(find.text('MKP-EMG-01'), findsOneWidget);
      expect(find.textContaining('not an approved national insurance'), findsOneWidget);
    });
  });

  group('RTL / LTR', () {
    testWidgets('Arabic (default) renders right-to-left with Arabic labels', (tester) async {
      setLargeSurface(tester);
      final h = await Harness.create(locale: 'ar');
      await tester.pumpWidget(h.wrap(router: testRouter('/home')));
      await tester.pump();
      final ctx = tester.element(find.byType(HomeScreen));
      expect(Directionality.of(ctx), TextDirection.rtl);
      expect(find.text('طوارئ'), findsOneWidget);
      expect(find.textContaining('صباح الخير').evaluate().isNotEmpty || find.textContaining('مساء الخير').evaluate().isNotEmpty, isTrue);
      // The brand mark (start of the app bar) sits on the right in RTL.
      final width = tester.view.physicalSize.width / tester.view.devicePixelRatio;
      expect(tester.getCenter(find.text('معكم').first).dx, greaterThan(width / 2));
    });

    testWidgets('English renders left-to-right', (tester) async {
      setLargeSurface(tester);
      final h = await Harness.create(locale: 'en');
      await tester.pumpWidget(h.wrap(router: testRouter('/home')));
      await tester.pump();
      expect(Directionality.of(tester.element(find.byType(HomeScreen))), TextDirection.ltr);
      expect(find.text('SOS'), findsOneWidget);
      final width = tester.view.physicalSize.width / tester.view.devicePixelRatio;
      expect(tester.getCenter(find.text(Brand.nameEn).first).dx, lessThan(width / 2));
    });

    testWidgets('SOS screen guidance is localised in Arabic', (tester) async {
      setLargeSurface(tester);
      final h = await Harness.create(locale: 'ar');
      await tester.pumpWidget(h.wrap(router: testRouter('/sos')));
      await tester.pumpAndSettle();
      expect(Directionality.of(tester.element(find.byType(SosScreen))), TextDirection.rtl);
      expect(find.textContaining('منصة معكم لا ترسل سيارات الإسعاف'), findsWidgets);
      await scrollTo(tester, find.text('إرسال طلب الطوارئ'));
      expect(find.text('إرسال طلب الطوارئ'), findsOneWidget);
    });
  });

  testWidgets('SosButton exposes a single accessible button with a descriptive label', (tester) async {
    final h = await Harness.create(locale: 'en');
    await tester.pumpWidget(h.wrap(child: Scaffold(body: Center(child: SosButton(onPressed: () {}, animate: false)))));
    final semantics = tester.getSemantics(find.byType(SosButton));
    expect(semantics.label, contains('request emergency medical help'));
  });
}
