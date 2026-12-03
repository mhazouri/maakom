import 'package:flutter/material.dart';

import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Clearly-labelled placeholder for a future phase. No purchase, no payment.
class FutureInsuranceScreen extends StatelessWidget {
  const FutureInsuranceScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(s.extraInsurance)),
      body: ListView(padding: const EdgeInsets.all(20), children: [
        Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 560),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Center(child: StatusChip(label: s.futureBadge, color: Brand.warningText, background: Brand.warningTint, icon: Icons.upcoming_rounded)),
              const SizedBox(height: 20),
              const Icon(Icons.luggage_rounded, size: 80, color: Brand.neutral),
              const SizedBox(height: 16),
              Semantics(header: true, child: Text(s.futureTitle, textAlign: TextAlign.center, style: Theme.of(context).textTheme.headlineSmall)),
              const SizedBox(height: 12),
              Text(s.futureBody, textAlign: TextAlign.center, style: const TextStyle(color: Brand.muted, height: 1.6)),
              const SizedBox(height: 20),
              Card(
                child: Column(children: [
                  ListTile(leading: const Icon(Icons.work_off_rounded, color: Brand.neutral), title: Text(s.futureBaggage), trailing: const Icon(Icons.lock_clock_rounded, color: Brand.neutral)),
                  const Divider(),
                  ListTile(leading: const Icon(Icons.event_busy_rounded, color: Brand.neutral), title: Text(s.futureCancellation), trailing: const Icon(Icons.lock_clock_rounded, color: Brand.neutral)),
                ]),
              ),
              const SizedBox(height: 16),
              Container(
                padding: const EdgeInsets.all(12),
                decoration: BoxDecoration(color: Brand.neutralTint, borderRadius: BorderRadius.circular(12)),
                child: Row(children: [
                  const Icon(Icons.money_off_rounded, color: Brand.neutral),
                  const SizedBox(width: 8),
                  Expanded(child: Text(s.futureNoPayments, style: const TextStyle(fontWeight: FontWeight.w600))),
                ]),
              ),
            ]),
          ),
        ),
      ]),
    );
  }
}
