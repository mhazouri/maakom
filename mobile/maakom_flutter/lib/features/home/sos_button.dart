import 'package:flutter/material.dart';

import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';

/// The most prominent control of the app: a large red SOS button. Pressing it opens the confirmation step
/// (no request is sent from here).
class SosButton extends StatefulWidget {
  const SosButton({super.key, required this.onPressed, this.size = 196, this.animate = true});
  final VoidCallback onPressed;
  final double size;
  final bool animate;

  @override
  State<SosButton> createState() => _SosButtonState();
}

class _SosButtonState extends State<SosButton> with SingleTickerProviderStateMixin {
  late final AnimationController _pulse = AnimationController(vsync: this, duration: const Duration(milliseconds: 1800));

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final reduce = MediaQuery.maybeDisableAnimationsOf(context) ?? false;
    if (widget.animate && !reduce) {
      if (!_pulse.isAnimating) _pulse.repeat();
    } else {
      _pulse.stop();
    }
  }

  @override
  void dispose() {
    _pulse.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final size = widget.size;
    return Semantics(
      button: true,
      label: s.sosSemantics,
      excludeSemantics: true,
      child: SizedBox(
        width: size + 36,
        height: size + 36,
        child: Stack(alignment: Alignment.center, children: [
          AnimatedBuilder(
            animation: _pulse,
            builder: (context, _) {
              final t = _pulse.value;
              return Container(
                width: size + 36 * t,
                height: size + 36 * t,
                decoration: BoxDecoration(shape: BoxShape.circle, color: Brand.emergency.withValues(alpha: 0.22 * (1 - t))),
              );
            },
          ),
          Material(
            key: const ValueKey('sos-button'),
            color: Brand.emergency,
            shape: const CircleBorder(),
            elevation: 8,
            shadowColor: Brand.emergency.withValues(alpha: 0.5),
            child: InkWell(
              customBorder: const CircleBorder(),
              onTap: widget.onPressed,
              child: Container(
                width: size,
                height: size,
                decoration: BoxDecoration(
                  shape: BoxShape.circle,
                  border: Border.all(color: Brand.white.withValues(alpha: 0.85), width: 4),
                  gradient: const RadialGradient(colors: [Color(0xFFD9434A), Brand.emergency, Brand.emergencyDark], stops: [0, 0.7, 1]),
                ),
                child: Column(mainAxisAlignment: MainAxisAlignment.center, children: [
                  Icon(Icons.sos_rounded, color: Brand.white, size: size * 0.26),
                  Text(s.sosButton,
                      style: TextStyle(color: Brand.white, fontSize: size * 0.17, fontWeight: FontWeight.w700, height: 1.1, letterSpacing: s.ar ? 0 : 2)),
                  const SizedBox(height: 2),
                  Padding(
                    padding: const EdgeInsets.symmetric(horizontal: 18),
                    child: Text(s.sosButtonSub,
                        textAlign: TextAlign.center, maxLines: 2, style: TextStyle(color: Brand.white.withValues(alpha: 0.95), fontSize: size * 0.07, fontWeight: FontWeight.w600)),
                  ),
                ]),
              ),
            ),
          ),
        ]),
      ),
    );
  }
}
