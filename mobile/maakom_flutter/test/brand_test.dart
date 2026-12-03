import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:maakom_citizen/config/app_config.dart';
import 'package:maakom_citizen/config/brand_loader.dart';
import 'package:maakom_citizen/l10n/strings.dart';
import 'package:maakom_citizen/theme/app_theme.dart';
import 'package:maakom_citizen/widgets/common.dart';
import 'package:shared_preferences/shared_preferences.dart';

const _config = AppConfig(apiBaseUrl: 'http://api.test', demoMode: true);

MockClient _api(Object? body, {int status = 200, List<Uri>? calls}) => MockClient((req) async {
      calls?.add(req.url);
      return http.Response(jsonEncode(body), status, headers: {'content-type': 'application/json'});
    });

void main() {
  tearDown(() => Brand.activate(BrandId.maakum));

  test('brand ids parse case-insensitively; the default brand is MA\'AKUM', () {
    expect(BrandId.tryParse(' Classic '), BrandId.classic);
    expect(BrandId.tryParse('MAAKUM'), BrandId.maakum);
    expect(BrandId.tryParse('other'), isNull);
    expect(BrandId.tryParse(42), isNull);
    expect(BrandId.fallback, BrandId.maakum);
    expect(Brand.id, BrandId.maakum);
  });

  test('const brand colours resolve against the active palette', () {
    const primary = Brand.primary; // a compile-time constant
    Brand.activate(BrandId.maakum);
    expect(primary.toARGB32(), 0xFF0E1B3D);
    expect(Brand.sos.toARGB32(), 0xFFFF5A4E);
    expect(Brand.background.toARGB32(), 0xFFF7F1E8);
    expect(Brand.primaryTint.toARGB32(), 0xFFE8EEF9);
    expect(Brand.nameEn, "MA'AKUM");
    Brand.activate(BrandId.classic);
    expect(primary.toARGB32(), 0xFF124B3C);
    expect(Brand.sos.toARGB32(), 0xFFC52F35);
    expect(Brand.nameEn, "MA'AKOM");
    expect(Brand.gradient.colors.last.toARGB32(), 0xFF17654F);
    expect(Color.lerp(Brand.primary, Brand.white, 0)!.toARGB32(), 0xFF124B3C);
  });

  test('every brand defines every colour role', () {
    for (final id in BrandId.values) {
      expect(BrandProfile.of(id).palette.keys.toSet(), BrandToken.values.toSet(), reason: id.name);
    }
  });

  test('product name in strings follows the brand', () {
    Brand.activate(BrandId.maakum);
    expect(const S(false).appName, "MA'AKUM");
    expect(const S(false).sosReceivedTitle, "Received by MA'AKUM");
    expect(const S(true).appName, 'معكم');
    Brand.activate(BrandId.classic);
    expect(const S(false).signInTitle, "Sign in to MA'AKOM");
  });

  group('BrandLoader', () {
    test('uses the API brand and remembers it', () async {
      SharedPreferences.setMockInitialValues({});
      final prefs = await SharedPreferences.getInstance();
      final calls = <Uri>[];
      final id = await BrandLoader.resolve(_config, prefs, client: _api({'brand': 'classic'}, calls: calls));
      expect(id, BrandId.classic);
      expect(calls.single.toString(), 'http://api.test/api/app/branding');
      expect(prefs.getString(BrandLoader.prefsKey), 'classic');
    });

    test('falls back to the remembered brand, then to the compile-time default', () async {
      SharedPreferences.setMockInitialValues({BrandLoader.prefsKey: 'classic'});
      var prefs = await SharedPreferences.getInstance();
      final offline = MockClient((_) async => throw http.ClientException('offline'));
      expect(await BrandLoader.resolve(_config, prefs, client: offline), BrandId.classic);

      SharedPreferences.setMockInitialValues({});
      prefs = await SharedPreferences.getInstance();
      expect(await BrandLoader.resolve(_config, prefs, client: offline), BrandLoader.compiledDefault);
      expect(await BrandLoader.resolve(_config, prefs, client: _api({'brand': 'unknown'})), BrandLoader.compiledDefault);
      expect(await BrandLoader.resolve(_config, prefs, client: _api({}, status: 503)), BrandLoader.compiledDefault);
    });

    test('does not hold up start-up when a brand is remembered and the API is slow', () async {
      SharedPreferences.setMockInitialValues({BrandLoader.prefsKey: 'maakum'});
      final prefs = await SharedPreferences.getInstance();
      final slow = MockClient((_) async {
        await Future<void>.delayed(const Duration(milliseconds: 300));
        return http.Response('{"brand":"classic"}', 200);
      });
      final id = await BrandLoader.resolve(_config, prefs, client: slow, cachedWait: const Duration(milliseconds: 20));
      expect(id, BrandId.maakum);
      await Future<void>.delayed(const Duration(milliseconds: 400));
      expect(prefs.getString(BrandLoader.prefsKey), 'classic', reason: 'a late answer applies at the next start');
    });
  });

  testWidgets('BrandMark draws the arc-and-dot logo for MA\'AKUM and the monogram for classic', (tester) async {
    Brand.activate(BrandId.maakum);
    await tester.pumpWidget(const Directionality(textDirection: TextDirection.ltr, child: Center(child: BrandMark(size: 64, onDark: true))));
    expect(find.byKey(const ValueKey('brand-logo-maakum')), findsOneWidget);
    final paint = tester.widget<CustomPaint>(find.descendant(of: find.byType(BrandMark), matching: find.byType(CustomPaint)));
    expect((paint.painter! as MaakumMarkPainter).onDark, isTrue);
    expect(find.text('م'), findsNothing);

    Brand.activate(BrandId.classic);
    await tester.pumpWidget(const Directionality(textDirection: TextDirection.ltr, child: Center(child: BrandMark(size: 64, key: ValueKey(2)))));
    expect(find.byKey(const ValueKey('brand-logo-maakum')), findsNothing);
    expect(find.text('م'), findsOneWidget);
  });
}
