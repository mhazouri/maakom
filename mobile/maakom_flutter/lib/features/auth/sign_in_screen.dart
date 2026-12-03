import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

class SignInScreen extends StatelessWidget {
  const SignInScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.watch<AppState>();
    final busy = app.phase == SessionPhase.signingIn;
    final error = switch (app.authError) {
      null => null,
      'not_citizen' => s.notCitizenAccount,
      'session_expired' => s.sessionExpired,
      final e => '${s.signInFailed}: $e',
    };
    return Scaffold(
      body: SafeArea(
        child: Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 480),
            child: ListView(padding: const EdgeInsets.all(24), shrinkWrap: true, children: [
              Row(mainAxisAlignment: MainAxisAlignment.end, children: [
                TextButton.icon(
                  onPressed: () => app.setLocale(app.arabic ? 'en' : 'ar'),
                  icon: const Icon(Icons.translate_rounded),
                  label: Text(s.switchLanguage),
                ),
              ]),
              const SizedBox(height: 8),
              const Center(child: BrandMark(size: 84)),
              const SizedBox(height: 16),
              Text(s.appName, textAlign: TextAlign.center, style: Theme.of(context).textTheme.headlineMedium?.copyWith(fontWeight: FontWeight.w700, color: Brand.primary)),
              Text(s.tagline, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium?.copyWith(color: Brand.muted)),
              const SizedBox(height: 28),
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(18),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Semantics(header: true, child: Text(s.signInTitle, style: Theme.of(context).textTheme.titleLarge)),
                    const SizedBox(height: 8),
                    Text(s.signInBody, style: const TextStyle(color: Brand.muted)),
                    const SizedBox(height: 12),
                    _Method(icon: Icons.person_rounded, text: s.signInMethodPassword),
                    _Method(icon: Icons.badge_rounded, text: s.signInMethodNafath),
                    const SizedBox(height: 16),
                    if (error != null) ...[
                      Container(
                        padding: const EdgeInsets.all(12),
                        decoration: BoxDecoration(color: Brand.emergencyTint, borderRadius: BorderRadius.circular(12)),
                        child: Text(error, style: const TextStyle(color: Brand.emergencyDark)),
                      ),
                      const SizedBox(height: 12),
                    ],
                    SizedBox(
                      width: double.infinity,
                      child: FilledButton.icon(
                        onPressed: busy ? null : app.signIn,
                        icon: busy
                            ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2, color: Brand.white))
                            : const Icon(Icons.login_rounded),
                        label: Text(busy ? s.signingIn : s.signIn),
                      ),
                    ),
                  ]),
                ),
              ),
              const SizedBox(height: 16),
              if (app.config.demoMode) Text(s.signInDemoAccounts, textAlign: TextAlign.center, style: const TextStyle(color: Brand.muted, fontSize: 12.5)),
            ]),
          ),
        ),
      ),
    );
  }
}

class _Method extends StatelessWidget {
  const _Method({required this.icon, required this.text});
  final IconData icon;
  final String text;
  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.symmetric(vertical: 5),
        child: Row(children: [
          Icon(icon, color: Brand.secondary, size: 22),
          const SizedBox(width: 10),
          Expanded(child: Text(text, style: const TextStyle(fontWeight: FontWeight.w600))),
        ]),
      );
}
