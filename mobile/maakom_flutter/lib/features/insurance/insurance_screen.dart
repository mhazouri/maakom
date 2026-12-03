import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';
import 'insurance_card_view.dart';

class InsuranceScreen extends StatefulWidget {
  const InsuranceScreen({super.key});

  @override
  State<InsuranceScreen> createState() => _InsuranceScreenState();
}

class _InsuranceScreenState extends State<InsuranceScreen> {
  Object? _error;
  bool _loading = false;

  @override
  void initState() {
    super.initState();
    _refresh();
  }

  Future<void> _refresh() async {
    final app = context.read<AppState>();
    setState(() => _loading = true);
    try {
      app.card = await app.api.insuranceCard();
      _error = null;
    } catch (e) {
      _error = e;
    }
    if (mounted) setState(() => _loading = false);
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final card = context.watch<AppState>().card;
    return Scaffold(
      appBar: AppBar(title: Text(s.insuranceCard), actions: [IconButton(onPressed: _loading ? null : _refresh, tooltip: s.refresh, icon: const Icon(Icons.refresh_rounded))]),
      body: card == null
          ? (_error != null ? StateView.error(_error!, onRetry: _refresh) : StateView.loading())
          : ListView(padding: const EdgeInsets.all(16), children: [
              Center(
                child: ConstrainedBox(
                  constraints: const BoxConstraints(maxWidth: 560),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    if (_error != null) ...[OfflineNote(text: s.offlineCached), const SizedBox(height: 12)],
                    InsuranceCardView(card: card),
                    const SizedBox(height: 6),
                    Text(s.tapToFlip, textAlign: TextAlign.center, style: const TextStyle(color: Brand.muted, fontSize: 12)),
                    CardStatusHint(card: card),
                    const SizedBox(height: 16),
                    SectionCard(
                      title: s.digitalCard,
                      icon: Icons.badge_rounded,
                      child: Column(children: [
                        InfoRow(label: s.status, value: s.coverageStatus(card.status), icon: Icons.verified_user_rounded),
                        InfoRow(label: s.insuredPerson, value: pick(s.ar, card.citizenNameAr, card.citizenNameEn), icon: Icons.person_rounded),
                        InfoRow(label: s.certificate, value: card.certificateNumber, icon: Icons.numbers_rounded),
                        InfoRow(label: s.policy, value: '${pick(s.ar, card.policyNameAr, card.policyNameEn)} (${card.policyCode ?? '—'})', icon: Icons.policy_rounded),
                        InfoRow(label: s.insurer, value: pick(s.ar, card.insurerNameAr, card.insurerNameEn), icon: Icons.business_rounded),
                        InfoRow(
                          label: s.insurerPhone,
                          icon: Icons.phone_rounded,
                          value: card.insurerPhone,
                          valueWidget: card.insurerPhone == null
                              ? null
                              : Align(
                                  alignment: AlignmentDirectional.centerStart,
                                  child: TextButton.icon(
                                    style: TextButton.styleFrom(padding: EdgeInsets.zero),
                                    onPressed: () => showDemoCallDialog(context, card.insurerPhone!),
                                    icon: const Icon(Icons.call_rounded, size: 18),
                                    label: Text(card.insurerPhone!, textDirection: TextDirection.ltr),
                                  ),
                                ),
                        ),
                        InfoRow(label: s.validFrom, value: Fmt.date(card.validFrom, s), icon: Icons.event_available_rounded),
                        InfoRow(label: s.validTo, value: card.validTo == null ? (card.validFrom == null ? '—' : s.untilReturn) : Fmt.date(card.validTo, s), icon: Icons.event_busy_rounded),
                        InfoRow(label: s.destination, value: pick(s.ar, card.destinationNameAr, card.destinationNameEn), icon: Icons.public_rounded),
                        InfoRow(label: s.overallLimit, value: Fmt.money(card.overallLimit, card.currency, s), icon: Icons.account_balance_wallet_rounded),
                      ]),
                    ),
                    const SizedBox(height: 12),
                    FilledButton.icon(onPressed: () => context.push('/insurance/policy'), icon: const Icon(Icons.list_alt_rounded), label: Text(s.benefits)),
                    const SizedBox(height: 8),
                    OutlinedButton.icon(onPressed: () => context.push('/insurance/extra'), icon: const Icon(Icons.add_moderator_rounded), label: Text(s.extraInsurance)),
                    const SizedBox(height: 16),
                    Text(s.ar ? (card.disclaimerAr ?? s.policyDisclaimer) : (card.disclaimer ?? s.policyDisclaimer),
                        textAlign: TextAlign.center, style: const TextStyle(color: Brand.warningText, fontWeight: FontWeight.w600)),
                  ]),
                ),
              ),
            ]),
    );
  }
}
