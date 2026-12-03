import 'dart:math' as math;

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../core/http/api_exception.dart';
import '../l10n/strings.dart';
import '../theme/app_theme.dart';

/// Logo mark of the active brand. Classic: rounded square with "م" on the primary→secondary gradient. MA'AKUM: the
/// arc-and-dot mark – Midnight arc + Horizon dot on light surfaces, white arc + Beacon dot when [onDark].
class BrandMark extends StatelessWidget {
  const BrandMark({super.key, this.size = 40, this.onDark = false});
  final double size;
  final bool onDark;

  @override
  Widget build(BuildContext context) {
    if (Brand.id == BrandId.maakum) {
      return ExcludeSemantics(
        child: SizedBox.square(
          key: const ValueKey('brand-logo-maakum'),
          dimension: size,
          child: CustomPaint(painter: MaakumMarkPainter(onDark: onDark)),
        ),
      );
    }
    return ExcludeSemantics(
      child: Container(
        width: size,
        height: size,
        decoration: BoxDecoration(gradient: Brand.gradient, borderRadius: BorderRadius.circular(size * 0.28)),
        alignment: Alignment.center,
        child: Text('م',
            style: TextStyle(
                fontFamily: 'IBMPlexSansArabic', fontSize: size * 0.56, height: 1.1, fontWeight: FontWeight.w700, color: Brand.white)),
      ),
    );
  }
}

/// Paints the MA'AKUM mark in a 100×100 design box (same geometry as branding/maakum/mark.svg): an arc of radius 34
/// around (61, 50) open to the right (220°, round caps, stroke 11) and a dot of radius 13 at the centre.
class MaakumMarkPainter extends CustomPainter {
  const MaakumMarkPainter({this.onDark = false});
  final bool onDark;

  static const midnight = Color(0xFF0E1B3D);
  static const horizon = Color(0xFF2F6BFF);
  static const beacon = Color(0xFFFF5A4E);
  static const white = Color(0xFFFFFFFF);

  @override
  void paint(Canvas canvas, Size size) {
    final k = size.shortestSide / 100;
    canvas.save();
    canvas.translate((size.width - 100 * k) / 2, (size.height - 100 * k) / 2);
    canvas.scale(k);
    const centre = Offset(61, 50);
    final arc = Paint()
      ..color = onDark ? white : midnight
      ..style = PaintingStyle.stroke
      ..strokeWidth = 11
      ..strokeCap = StrokeCap.round
      ..isAntiAlias = true;
    // Flutter angles run clockwise from 3 o'clock: start at 70° (bottom right) and sweep 220° through the left.
    canvas.drawArc(Rect.fromCircle(center: centre, radius: 34), 70 * math.pi / 180, 220 * math.pi / 180, false, arc);
    canvas.drawCircle(centre, 13, Paint()..color = onDark ? beacon : horizon);
    canvas.restore();
  }

  @override
  bool shouldRepaint(MaakumMarkPainter oldDelegate) => oldDelegate.onDark != onDark;
}

/// Persistent environment banner (warning colour) – always visible above every screen.
class DemoBanner extends StatelessWidget {
  const DemoBanner({super.key});

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Semantics(
      container: true,
      label: s.demoBannerLong,
      child: Material(
        color: Brand.warning,
        child: SafeArea(
          bottom: false,
          child: SizedBox(
            width: double.infinity,
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 4),
              child: ExcludeSemantics(
                child: Text(
                  'Demonstration – synthetic data / بيئة تجريبية',
                  textAlign: TextAlign.center,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(color: Color(0xFF1C1300), fontSize: 12, fontWeight: FontWeight.w600, fontFamily: 'IBMPlexSansArabic'),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class StateView extends StatelessWidget {
  const StateView._({required this.kind, this.message, this.onRetry, this.icon, this.compact = false});

  factory StateView.loading({String? message, bool compact = false}) => StateView._(kind: StateKind.loading, message: message, compact: compact);
  factory StateView.error(Object error, {VoidCallback? onRetry, bool compact = false}) =>
      StateView._(kind: StateKind.error, message: error is ApiException ? null : error.toString(), onRetry: onRetry, icon: error, compact: compact);
  factory StateView.empty(String message, {IconData icon = Icons.inbox_outlined, bool compact = false}) =>
      StateView._(kind: StateKind.empty, message: message, icon: icon, compact: compact);

  final StateKind kind;
  final String? message;
  final VoidCallback? onRetry;
  final Object? icon;
  final bool compact;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final theme = Theme.of(context);
    Widget child;
    switch (kind) {
      case StateKind.loading:
        child = Column(mainAxisSize: MainAxisSize.min, children: [
          const SizedBox(width: 32, height: 32, child: CircularProgressIndicator(strokeWidth: 3)),
          const SizedBox(height: 12),
          Text(message ?? s.loading, style: theme.textTheme.bodyMedium?.copyWith(color: Brand.muted)),
        ]);
      case StateKind.error:
        final err = icon;
        final text = err is ApiException ? err.describe(arabic: s.ar) : (message ?? s.errorTitle);
        child = Column(mainAxisSize: MainAxisSize.min, children: [
          Icon(err is ApiException && err.isNetwork ? Icons.wifi_off_rounded : Icons.error_outline_rounded, size: 40, color: Brand.emergency),
          const SizedBox(height: 8),
          Text(s.errorTitle, style: theme.textTheme.titleMedium),
          const SizedBox(height: 4),
          Text(text, textAlign: TextAlign.center, style: theme.textTheme.bodyMedium?.copyWith(color: Brand.muted)),
          if (onRetry != null) ...[
            const SizedBox(height: 12),
            OutlinedButton.icon(onPressed: onRetry, icon: const Icon(Icons.refresh), label: Text(s.retry)),
          ],
        ]);
      case StateKind.empty:
        child = Column(mainAxisSize: MainAxisSize.min, children: [
          Icon(icon as IconData? ?? Icons.inbox_outlined, size: 40, color: Brand.neutral),
          const SizedBox(height: 8),
          Text(message ?? s.emptyTitle, textAlign: TextAlign.center, style: theme.textTheme.bodyMedium?.copyWith(color: Brand.muted)),
        ]);
    }
    return Center(child: Padding(padding: EdgeInsets.all(compact ? 12 : 32), child: child));
  }
}

enum StateKind { loading, error, empty }

class SectionCard extends StatelessWidget {
  const SectionCard({super.key, this.title, this.trailing, required this.child, this.padding = const EdgeInsets.all(16), this.icon});
  final String? title;
  final Widget? trailing;
  final Widget child;
  final EdgeInsets padding;
  final IconData? icon;

  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(
        padding: padding,
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          if (title != null) ...[
            Row(children: [
              if (icon != null) ...[Icon(icon, size: 20, color: Brand.primary), const SizedBox(width: 8)],
              Expanded(child: Semantics(header: true, child: Text(title!, style: Theme.of(context).textTheme.titleMedium))),
              ?trailing,
            ]),
            const SizedBox(height: 12),
          ],
          child,
        ]),
      ),
    );
  }
}

class StatusChip extends StatelessWidget {
  const StatusChip({super.key, required this.label, required this.color, this.background, this.icon});
  final String label;
  final Color color;
  final Color? background;
  final IconData? icon;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
      decoration: BoxDecoration(color: background ?? color.withValues(alpha: 0.12), borderRadius: BorderRadius.circular(20)),
      child: Row(mainAxisSize: MainAxisSize.min, children: [
        if (icon != null) ...[Icon(icon, size: 14, color: color), const SizedBox(width: 4)],
        Flexible(child: Text(label, style: TextStyle(color: color, fontSize: 12.5, fontWeight: FontWeight.w600), overflow: TextOverflow.ellipsis)),
      ]),
    );
  }
}

class InfoRow extends StatelessWidget {
  const InfoRow({super.key, required this.label, required this.value, this.icon, this.valueWidget});
  final String label;
  final String? value;
  final IconData? icon;
  final Widget? valueWidget;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return MergeSemantics(
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 7),
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          if (icon != null) ...[Icon(icon, size: 20, color: Brand.secondary), const SizedBox(width: 10)],
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(label, style: theme.textTheme.bodySmall?.copyWith(color: Brand.muted)),
              const SizedBox(height: 2),
              valueWidget ?? Text((value == null || value!.isEmpty) ? '—' : value!, style: theme.textTheme.bodyLarge?.copyWith(fontWeight: FontWeight.w500)),
            ]),
          ),
        ]),
      ),
    );
  }
}

/// Never dials: calls are disabled in the demonstration.
Future<void> showDemoCallDialog(BuildContext context, String number) {
  final s = S.of(context);
  return showDialog<void>(
    context: context,
    builder: (ctx) => AlertDialog(
      icon: const Icon(Icons.phone_disabled_rounded, color: Brand.warningText, size: 32),
      title: Text(s.callsDisabledTitle),
      content: Text(s.callsDisabledBody(number)),
      actions: [FilledButton(onPressed: () => Navigator.pop(ctx), child: Text(s.close))],
    ),
  );
}

Future<bool> confirmDialog(BuildContext context, {required String title, String? body, String? confirmLabel, bool destructive = false}) async {
  final s = S.of(context);
  final r = await showDialog<bool>(
    context: context,
    builder: (ctx) => AlertDialog(
      title: Text(title),
      content: body == null ? null : Text(body),
      actions: [
        TextButton(onPressed: () => Navigator.pop(ctx, false), child: Text(s.cancel)),
        FilledButton(
          style: destructive ? FilledButton.styleFrom(backgroundColor: Brand.emergency) : null,
          onPressed: () => Navigator.pop(ctx, true),
          child: Text(confirmLabel ?? s.confirm),
        ),
      ],
    ),
  );
  return r == true;
}

void showSnack(BuildContext context, String message, {bool error = false}) {
  final m = ScaffoldMessenger.maybeOf(context);
  m?.hideCurrentSnackBar();
  m?.showSnackBar(SnackBar(content: Text(message), backgroundColor: error ? Brand.emergencyDark : Brand.ink));
}

String errorText(BuildContext context, Object e) => e is ApiException ? e.describe(arabic: S.of(context).ar) : e.toString();

class CopyableText extends StatelessWidget {
  const CopyableText(this.text, {super.key, this.style});
  final String text;
  final TextStyle? style;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return InkWell(
      borderRadius: BorderRadius.circular(8),
      onTap: () {
        Clipboard.setData(ClipboardData(text: text));
        showSnack(context, s.copied);
      },
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 4),
        child: Row(mainAxisSize: MainAxisSize.min, children: [
          Flexible(child: Text(text, style: style, textDirection: TextDirection.ltr)),
          const SizedBox(width: 6),
          Icon(Icons.copy_rounded, size: 16, color: Brand.muted, semanticLabel: s.copy),
        ]),
      ),
    );
  }
}

/// Square-ish navigation tile used on the home screen and "More".
class ActionTile extends StatelessWidget {
  const ActionTile({super.key, required this.icon, required this.label, required this.onTap, this.color = Brand.primary, this.badge});
  final IconData icon;
  final String label;
  final VoidCallback onTap;
  final Color color;
  final String? badge;

  @override
  Widget build(BuildContext context) {
    return Card(
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: ConstrainedBox(
          constraints: const BoxConstraints(minHeight: 96),
          child: Padding(
            padding: const EdgeInsets.all(12),
            child: Column(mainAxisAlignment: MainAxisAlignment.center, children: [
              Badge(
                isLabelVisible: badge != null,
                label: badge == null ? null : Text(badge!),
                child: Container(
                  padding: const EdgeInsets.all(10),
                  decoration: BoxDecoration(color: color.withValues(alpha: 0.10), borderRadius: BorderRadius.circular(14)),
                  child: Icon(icon, color: color, size: 24),
                ),
              ),
              const SizedBox(height: 8),
              Text(label, textAlign: TextAlign.center, maxLines: 2, overflow: TextOverflow.ellipsis, style: Theme.of(context).textTheme.labelLarge?.copyWith(fontSize: 13)),
            ]),
          ),
        ),
      ),
    );
  }
}

/// Banner shown when the screen displays cached data.
class OfflineNote extends StatelessWidget {
  const OfflineNote({super.key, required this.text});
  final String text;
  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
      decoration: BoxDecoration(color: Brand.warningTint, borderRadius: BorderRadius.circular(12), border: Border.all(color: Brand.warning.withValues(alpha: 0.5))),
      child: Row(children: [
        const Icon(Icons.cloud_off_rounded, color: Brand.warningText, size: 20),
        const SizedBox(width: 8),
        Expanded(child: Text(text, style: const TextStyle(color: Brand.warningText, fontWeight: FontWeight.w600))),
      ]),
    );
  }
}
