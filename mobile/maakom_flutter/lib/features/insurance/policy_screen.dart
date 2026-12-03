import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

class PolicyScreen extends StatefulWidget {
  const PolicyScreen({super.key});

  @override
  State<PolicyScreen> createState() => _PolicyScreenState();
}

class _PolicyScreenState extends State<PolicyScreen> {
  late Future<Policy?> _future = context.read<AppState>().api.policy();

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(s.benefits)),
      body: FutureBuilder<Policy?>(
        future: _future,
        builder: (context, snap) {
          if (snap.connectionState != ConnectionState.done) return StateView.loading();
          if (snap.hasError) return StateView.error(snap.error!, onRetry: () => setState(() => _future = context.read<AppState>().api.policy()));
          final p = snap.data;
          if (p == null) return StateView.empty(s.noPolicy, icon: Icons.policy_outlined);
          return ListView(padding: const EdgeInsets.all(16), children: [
            Center(
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: 760),
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Container(
                    padding: const EdgeInsets.all(12),
                    decoration: BoxDecoration(color: Brand.warningTint, borderRadius: BorderRadius.circular(12)),
                    child: Row(children: [
                      const Icon(Icons.info_rounded, color: Brand.warningText),
                      const SizedBox(width: 8),
                      Expanded(child: Text(s.policyDisclaimer, style: const TextStyle(color: Brand.warningText, fontWeight: FontWeight.w600))),
                    ]),
                  ),
                  const SizedBox(height: 12),
                  SectionCard(
                    title: pick(s.ar, p.nameAr, p.nameEn),
                    icon: Icons.policy_rounded,
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      if (pick(s.ar, p.descriptionAr, p.descriptionEn).isNotEmpty) Text(pick(s.ar, p.descriptionAr, p.descriptionEn), style: const TextStyle(height: 1.5)),
                      const SizedBox(height: 8),
                      InfoRow(label: s.policy, value: p.code, icon: Icons.numbers_rounded),
                      InfoRow(label: s.overallLimit, value: Fmt.money(p.overallLimit, p.currency, s), icon: Icons.account_balance_wallet_rounded),
                      if (p.maxTripDays > 0) InfoRow(label: s.validity, value: s.maxTripDays(p.maxTripDays), icon: Icons.date_range_rounded),
                      if (p.terminationRule == 'OnReturnToKingdom') InfoRow(label: s.validTo, value: s.endsOnReturn, icon: Icons.flight_land_rounded),
                    ]),
                  ),
                  const SizedBox(height: 12),
                  SectionCard(
                    title: s.benefitsTitle,
                    icon: Icons.check_circle_rounded,
                    child: Column(children: [
                      for (final b in p.benefits)
                        ListTile(
                          contentPadding: EdgeInsets.zero,
                          leading: const Icon(Icons.check_circle_outline_rounded, color: Brand.secondary),
                          title: Text(pick(s.ar, b.nameAr, b.nameEn), style: const TextStyle(fontWeight: FontWeight.w600)),
                          subtitle: Text([
                            pick(s.ar, b.descriptionAr, b.descriptionEn),
                            if (b.limitAmount != null) s.limit(Fmt.money(b.limitAmount, b.currency ?? p.currency, s)),
                          ].where((x) => x.isNotEmpty).join('\n')),
                        ),
                    ]),
                  ),
                  const SizedBox(height: 12),
                  SectionCard(
                    title: s.exclusionsTitle,
                    icon: Icons.do_not_disturb_on_rounded,
                    child: Column(children: [
                      for (final e in p.exclusions)
                        ListTile(
                          contentPadding: EdgeInsets.zero,
                          leading: const Icon(Icons.remove_circle_outline_rounded, color: Brand.emergency),
                          title: Text(pick(s.ar, e.nameAr, e.nameEn), style: const TextStyle(fontWeight: FontWeight.w600)),
                          subtitle: Text(pick(s.ar, e.descriptionAr, e.descriptionEn)),
                        ),
                    ]),
                  ),
                ]),
              ),
            ),
          ]);
        },
      ),
    );
  }
}
