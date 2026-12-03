import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Three-step programme introduction.
class OnboardingScreen extends StatefulWidget {
  const OnboardingScreen({super.key});

  @override
  State<OnboardingScreen> createState() => _OnboardingScreenState();
}

class _OnboardingScreenState extends State<OnboardingScreen> {
  final _controller = PageController();
  int _page = 0;

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final steps = [
      (Icons.health_and_safety_rounded, s.onb1Title, s.onb1Body, Brand.primary),
      (Icons.flight_takeoff_rounded, s.onb2Title, s.onb2Body, Brand.secondary),
      (Icons.local_hospital_rounded, s.onb3Title, s.onb3Body, Brand.emergency),
    ];
    final last = _page == steps.length - 1;
    return Scaffold(
      body: SafeArea(
        child: Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 560),
            child: Column(children: [
              Padding(
                padding: const EdgeInsets.fromLTRB(16, 8, 16, 0),
                child: Row(children: [
                  const BrandMark(size: 36),
                  const SizedBox(width: 10),
                  Text(s.appName, style: Theme.of(context).textTheme.titleLarge),
                  const Spacer(),
                  TextButton(onPressed: () => context.go('/welcome/privacy'), child: Text(s.skip)),
                ]),
              ),
              Expanded(
                child: PageView.builder(
                  controller: _controller,
                  itemCount: steps.length,
                  onPageChanged: (i) => setState(() => _page = i),
                  itemBuilder: (context, i) {
                    final (icon, title, body, color) = steps[i];
                    return SingleChildScrollView(
                      padding: const EdgeInsets.all(28),
                      child: Column(children: [
                        const SizedBox(height: 24),
                        Container(
                          width: 148,
                          height: 148,
                          decoration: BoxDecoration(color: color.withValues(alpha: 0.10), shape: BoxShape.circle),
                          child: Icon(icon, size: 72, color: color),
                        ),
                        const SizedBox(height: 32),
                        Semantics(header: true, child: Text(title, textAlign: TextAlign.center, style: Theme.of(context).textTheme.headlineSmall)),
                        const SizedBox(height: 14),
                        Text(body, textAlign: TextAlign.center, style: Theme.of(context).textTheme.bodyLarge?.copyWith(color: Brand.muted, height: 1.6)),
                        if (i == 2) ...[
                          const SizedBox(height: 20),
                          Container(
                            padding: const EdgeInsets.all(14),
                            decoration: BoxDecoration(color: Brand.emergencyTint, borderRadius: BorderRadius.circular(14)),
                            child: Row(children: [
                              const Icon(Icons.phone_in_talk_rounded, color: Brand.emergency),
                              const SizedBox(width: 10),
                              Expanded(child: Text(s.lifeDangerGuidance('112'), style: const TextStyle(color: Brand.emergencyDark, fontWeight: FontWeight.w600))),
                            ]),
                          ),
                        ],
                      ]),
                    );
                  },
                ),
              ),
              Row(mainAxisAlignment: MainAxisAlignment.center, children: [
                for (var i = 0; i < steps.length; i++)
                  AnimatedContainer(
                    duration: const Duration(milliseconds: 250),
                    margin: const EdgeInsets.all(4),
                    width: i == _page ? 24 : 8,
                    height: 8,
                    decoration: BoxDecoration(color: i == _page ? Brand.primary : Brand.line, borderRadius: BorderRadius.circular(4)),
                  ),
              ]),
              Padding(
                padding: const EdgeInsets.all(20),
                child: SizedBox(
                  width: double.infinity,
                  child: FilledButton(
                    onPressed: () {
                      if (last) {
                        context.go('/welcome/privacy');
                      } else {
                        _controller.nextPage(duration: const Duration(milliseconds: 300), curve: Curves.easeOut);
                      }
                    },
                    child: Text(last ? s.getStarted : s.next),
                  ),
                ),
              ),
            ]),
          ),
        ),
      ),
    );
  }
}
