import 'dart:math';

import 'package:flutter/material.dart';

import '../../core/models/models.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Visual style per coverage status.
({Gradient gradient, Color chip, IconData icon}) cardStyle(String status) => switch (status) {
      'Active' => (gradient: Brand.gradient, chip: const Color(0xFF7FE0B5), icon: Icons.verified_rounded),
      'PendingVerification' => (
          gradient: const LinearGradient(colors: [Color(0xFF6B4A12), Color(0xFF8E6418)], begin: Alignment.topLeft, end: Alignment.bottomRight),
          chip: const Color(0xFFFFD58A),
          icon: Icons.hourglass_top_rounded
        ),
      'Expired' || 'Terminated' => (
          gradient: const LinearGradient(colors: [Color(0xFF5A2A2D), Color(0xFF7A3439)], begin: Alignment.topLeft, end: Alignment.bottomRight),
          chip: const Color(0xFFFFB3B7),
          icon: Icons.block_rounded
        ),
      _ => (
          gradient: const LinearGradient(colors: [Color(0xFF4A5753), Color(0xFF66736E)], begin: Alignment.topLeft, end: Alignment.bottomRight),
          chip: const Color(0xFFE0E6E3),
          icon: Icons.pause_circle_outline_rounded
        ),
    };

/// Digital insurance card with a front (coverage) and back (policy details). Tap to flip when [flippable].
class InsuranceCardView extends StatefulWidget {
  const InsuranceCardView({super.key, required this.card, this.flippable = true, this.onTap});
  final InsuranceCard card;
  final bool flippable;
  final VoidCallback? onTap;

  @override
  State<InsuranceCardView> createState() => _InsuranceCardViewState();
}

class _InsuranceCardViewState extends State<InsuranceCardView> {
  bool _back = false;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final style = cardStyle(widget.card.status);
    final face = _back ? _Back(card: widget.card, key: const ValueKey('back')) : _Front(card: widget.card, key: const ValueKey('front'));
    return Semantics(
      button: true,
      label: '${s.digitalCard}: ${s.coverageStatus(widget.card.status)}',
      hint: widget.flippable ? s.tapToFlip : null,
      child: GestureDetector(
        onTap: widget.onTap ?? (widget.flippable ? () => setState(() => _back = !_back) : null),
        child: AnimatedSwitcher(
          duration: const Duration(milliseconds: 420),
          transitionBuilder: (child, anim) {
            final rotate = Tween(begin: pi / 2, end: 0.0).animate(anim);
            return AnimatedBuilder(
              animation: rotate,
              child: child,
              builder: (context, child) => Transform(
                alignment: Alignment.center,
                transform: Matrix4.identity()
                  ..setEntry(3, 2, 0.001)
                  ..rotateY(rotate.value),
                child: child,
              ),
            );
          },
          layoutBuilder: (current, previous) => Stack(children: [...previous, ?current]),
          child: Container(
            key: ValueKey(_back),
            constraints: const BoxConstraints(minHeight: 196),
            decoration: BoxDecoration(
              gradient: style.gradient,
              borderRadius: BorderRadius.circular(22),
              boxShadow: [BoxShadow(color: Colors.black.withValues(alpha: 0.18), blurRadius: 18, offset: const Offset(0, 8))],
            ),
            child: Stack(children: [
              Positioned(
                right: -30,
                bottom: -40,
                child: Container(width: 160, height: 160, decoration: BoxDecoration(shape: BoxShape.circle, color: Brand.white.withValues(alpha: 0.06))),
              ),
              Padding(padding: const EdgeInsets.all(18), child: face),
            ]),
          ),
        ),
      ),
    );
  }
}

class _Front extends StatelessWidget {
  const _Front({super.key, required this.card});
  final InsuranceCard card;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final style = cardStyle(card.status);
    const white = TextStyle(color: Brand.white);
    final label = TextStyle(color: Brand.white.withValues(alpha: 0.72), fontSize: 11.5);
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Row(children: [
        const BrandMark(size: 30, onDark: true),
        const SizedBox(width: 8),
        Expanded(child: Text(s.digitalCard, style: white.copyWith(fontWeight: FontWeight.w600))),
        StatusChip(
          key: const ValueKey('card-status'),
          label: s.coverageStatus(card.status),
          color: const Color(0xFF13201B),
          background: style.chip,
          icon: style.icon,
        ),
      ]),
      const SizedBox(height: 14),
      Text(pick(s.ar, card.citizenNameAr, card.citizenNameEn), style: white.copyWith(fontSize: 19, fontWeight: FontWeight.w700)),
      const SizedBox(height: 2),
      Text(pick(s.ar, card.policyNameAr, card.policyNameEn).isEmpty ? '—' : pick(s.ar, card.policyNameAr, card.policyNameEn),
          style: white.copyWith(fontSize: 12.5, color: Brand.white.withValues(alpha: 0.85)), maxLines: 2, overflow: TextOverflow.ellipsis),
      const SizedBox(height: 14),
      Wrap(spacing: 22, runSpacing: 10, children: [
        _Field(label: s.certificate, value: card.certificateNumber ?? '—', labelStyle: label, ltr: true),
        _Field(label: s.insurer, value: pick(s.ar, card.insurerNameAr, card.insurerNameEn).isEmpty ? '—' : pick(s.ar, card.insurerNameAr, card.insurerNameEn), labelStyle: label),
        _Field(
            label: s.validity,
            value: card.validFrom == null ? '—' : '${Fmt.date(card.validFrom, s)} → ${card.validTo == null ? s.untilReturn : Fmt.date(card.validTo, s)}',
            labelStyle: label),
        _Field(label: s.destination, value: pick(s.ar, card.destinationNameAr, card.destinationNameEn).isEmpty ? '—' : pick(s.ar, card.destinationNameAr, card.destinationNameEn), labelStyle: label),
      ]),
    ]);
  }
}

class _Back extends StatelessWidget {
  const _Back({super.key, required this.card});
  final InsuranceCard card;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final label = TextStyle(color: Brand.white.withValues(alpha: 0.72), fontSize: 11.5);
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Text(s.policy, style: const TextStyle(color: Brand.white, fontWeight: FontWeight.w700, fontSize: 16)),
      const SizedBox(height: 10),
      Wrap(spacing: 22, runSpacing: 10, children: [
        _Field(label: s.policy, value: card.policyCode ?? '—', labelStyle: label, ltr: true),
        _Field(label: s.overallLimit, value: Fmt.money(card.overallLimit, card.currency, s), labelStyle: label),
        _Field(label: s.insurerPhone, value: card.insurerPhone ?? '—', labelStyle: label, ltr: true),
        _Field(label: s.nationalId, value: card.nationalIdMasked ?? '—', labelStyle: label, ltr: true),
      ]),
      const SizedBox(height: 12),
      Text(s.ar ? (card.disclaimerAr ?? s.policyDisclaimer) : (card.disclaimer ?? s.policyDisclaimer),
          style: TextStyle(color: Brand.white.withValues(alpha: 0.85), fontSize: 12, fontStyle: FontStyle.italic)),
    ]);
  }
}

class _Field extends StatelessWidget {
  const _Field({required this.label, required this.value, required this.labelStyle, this.ltr = false});
  final String label;
  final String value;
  final TextStyle labelStyle;
  final bool ltr;
  @override
  Widget build(BuildContext context) => ConstrainedBox(
        constraints: const BoxConstraints(minWidth: 120, maxWidth: 260),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(label, style: labelStyle),
          Text(value, textDirection: ltr ? TextDirection.ltr : null, style: const TextStyle(color: Brand.white, fontWeight: FontWeight.w600, fontSize: 14)),
        ]),
      );
}

/// Explanation shown under the card for non-active states.
class CardStatusHint extends StatelessWidget {
  const CardStatusHint({super.key, required this.card});
  final InsuranceCard card;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final text = card.isActive ? null : (card.isPending ? s.insurancePendingHint : s.insuranceInactiveHint);
    final reason = card.statusReason;
    if (text == null && (reason == null || reason.isEmpty)) return const SizedBox.shrink();
    return Padding(
      padding: const EdgeInsets.only(top: 10),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Icon(Icons.info_outline_rounded, size: 18, color: card.isPending ? Brand.warningText : Brand.muted),
        const SizedBox(width: 6),
        Expanded(child: Text([?text, if (reason != null && reason.isNotEmpty) reason].join(' '), style: const TextStyle(color: Brand.muted, fontSize: 13))),
      ]),
    );
  }
}
