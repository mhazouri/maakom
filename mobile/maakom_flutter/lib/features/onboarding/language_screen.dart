import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

class LanguageScreen extends StatelessWidget {
  const LanguageScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final app = context.watch<AppState>();
    return Scaffold(
      body: SafeArea(
        child: Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 480),
            child: ListView(padding: const EdgeInsets.all(24), shrinkWrap: true, children: [
              const Center(child: BrandMark(size: 72)),
              const SizedBox(height: 20),
              Text('اختر لغتك', textAlign: TextAlign.center, style: Theme.of(context).textTheme.headlineSmall?.copyWith(fontFamily: 'IBMPlexSansArabic')),
              Text('Choose your language', textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium?.copyWith(fontFamily: 'IBMPlexSans', color: Brand.muted)),
              const SizedBox(height: 28),
              _LanguageOption(
                code: 'ar',
                title: 'العربية',
                subtitle: 'Arabic',
                selected: app.locale == 'ar',
                onTap: () => app.setLocale('ar', markChosen: false),
              ),
              const SizedBox(height: 12),
              _LanguageOption(
                code: 'en',
                title: 'English',
                subtitle: 'الإنجليزية',
                selected: app.locale == 'en',
                onTap: () => app.setLocale('en', markChosen: false),
              ),
              const SizedBox(height: 16),
              Text(S(app.arabic).chooseLanguageHint, textAlign: TextAlign.center, style: const TextStyle(color: Brand.muted)),
              const SizedBox(height: 24),
              FilledButton(onPressed: app.confirmLanguageChoice, child: Text(S(app.arabic).continueLabel)),
            ]),
          ),
        ),
      ),
    );
  }
}

class _LanguageOption extends StatelessWidget {
  const _LanguageOption({required this.code, required this.title, required this.subtitle, required this.selected, required this.onTap});
  final String code;
  final String title;
  final String subtitle;
  final bool selected;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Semantics(
      button: true,
      selected: selected,
      child: Card(
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(18),
          side: BorderSide(color: selected ? Brand.primary : Brand.line, width: selected ? 2 : 1),
        ),
        clipBehavior: Clip.antiAlias,
        child: InkWell(
          onTap: onTap,
          child: Padding(
            padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 18),
            child: Row(children: [
              CircleAvatar(
                backgroundColor: Brand.primaryTint,
                child: Text(code.toUpperCase(), style: const TextStyle(color: Brand.primary, fontWeight: FontWeight.w700, fontFamily: 'IBMPlexSans')),
              ),
              const SizedBox(width: 16),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(title, style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700, fontFamily: code == 'ar' ? 'IBMPlexSansArabic' : 'IBMPlexSans')),
                  Text(subtitle, style: const TextStyle(color: Brand.muted)),
                ]),
              ),
              Icon(selected ? Icons.check_circle_rounded : Icons.circle_outlined, color: selected ? Brand.primary : Brand.line),
            ]),
          ),
        ),
      ),
    );
  }
}
