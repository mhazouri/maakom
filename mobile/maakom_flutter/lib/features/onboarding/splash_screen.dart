import 'package:flutter/material.dart';

import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

class SplashScreen extends StatelessWidget {
  const SplashScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      body: Container(
        decoration: const BoxDecoration(gradient: Brand.gradient),
        child: Center(
          child: Column(mainAxisSize: MainAxisSize.min, children: [
            Container(
              padding: const EdgeInsets.all(6),
              decoration: BoxDecoration(color: Brand.white.withValues(alpha: 0.12), borderRadius: BorderRadius.circular(34)),
              child: const BrandMark(size: 96, onDark: true),
            ),
            const SizedBox(height: 20),
            const Text('معكم', style: TextStyle(fontFamily: 'IBMPlexSansArabic', fontSize: 40, fontWeight: FontWeight.w700, color: Brand.white)),
            Text(Brand.nameEn, style: const TextStyle(fontFamily: 'IBMPlexSans', fontSize: 18, letterSpacing: 4, fontWeight: FontWeight.w600, color: Brand.white)),
            const SizedBox(height: 12),
            Text('معك أينما كنت · With you, wherever you are.',
                textAlign: TextAlign.center, style: TextStyle(color: Brand.white.withValues(alpha: 0.9), fontSize: 14)),
            const SizedBox(height: 36),
            SizedBox(
              width: 28,
              height: 28,
              child: CircularProgressIndicator(strokeWidth: 2.5, color: Brand.white, semanticsLabel: s.loading),
            ),
          ]),
        ),
      ),
    );
  }
}
