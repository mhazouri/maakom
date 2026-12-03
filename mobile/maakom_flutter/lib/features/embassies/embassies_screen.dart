import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

class EmbassiesScreen extends StatefulWidget {
  const EmbassiesScreen({super.key, this.initialCountry});
  final String? initialCountry;

  @override
  State<EmbassiesScreen> createState() => _EmbassiesScreenState();
}

class _EmbassiesScreenState extends State<EmbassiesScreen> {
  String? _country;
  late Future<List<Embassy>> _future;

  @override
  void initState() {
    super.initState();
    _country = widget.initialCountry ?? context.read<AppState>().currentCountryCode;
    _future = _load();
  }

  Future<List<Embassy>> _load() => context.read<AppState>().api.embassies(countryCode: _country);

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.watch<AppState>();
    return Scaffold(
      appBar: AppBar(title: Text(s.embassiesTitle)),
      body: Column(children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 8, 16, 0),
          child: DropdownButtonFormField<String?>(
            initialValue: app.countries.any((c) => c.code == _country) ? _country : null,
            decoration: InputDecoration(labelText: s.country, prefixIcon: const Icon(Icons.public_rounded)),
            items: [
              DropdownMenuItem(value: null, child: Text(s.allCountries)),
              for (final c in app.countries) DropdownMenuItem(value: c.code, child: Text(c.name(s.ar))),
            ],
            onChanged: (v) => setState(() {
              _country = v;
              _future = _load();
            }),
          ),
        ),
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 10, 16, 0),
          child: Container(
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(color: Brand.warningTint, borderRadius: BorderRadius.circular(12)),
            child: Row(children: [
              const Icon(Icons.info_outline_rounded, color: Brand.warningText, size: 20),
              const SizedBox(width: 8),
              Expanded(child: Text(s.placeholderContact, style: const TextStyle(color: Brand.warningText, fontSize: 12.5, fontWeight: FontWeight.w600))),
            ]),
          ),
        ),
        Expanded(
          child: FutureBuilder<List<Embassy>>(
            future: _future,
            builder: (context, snap) {
              if (snap.connectionState != ConnectionState.done) return StateView.loading();
              if (snap.hasError) return StateView.error(snap.error!, onRetry: () => setState(() => _future = _load()));
              final list = snap.data!;
              if (list.isEmpty) return StateView.empty(s.noEmbassies, icon: Icons.account_balance_outlined);
              return ListView.separated(
                padding: const EdgeInsets.all(16),
                itemCount: list.length,
                separatorBuilder: (_, _) => const SizedBox(height: 10),
                itemBuilder: (context, i) => _EmbassyCard(e: list[i], countryName: app.countryByCode(list[i].countryCode)?.name(s.ar)),
              );
            },
          ),
        ),
      ]),
    );
  }
}

class _EmbassyCard extends StatelessWidget {
  const _EmbassyCard({required this.e, this.countryName});
  final Embassy e;
  final String? countryName;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return SectionCard(
      title: e.name(s.ar),
      icon: Icons.account_balance_rounded,
      trailing: StatusChip(label: e.isConsulate ? s.consulate : s.embassyLabel, color: Brand.primary),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        InfoRow(label: s.address, value: [e.address, e.city, countryName].whereType<String>().where((x) => x.isNotEmpty).join(', '), icon: Icons.place_rounded),
        if (e.phone != null) _PhoneRow(label: s.phone, number: e.phone!),
        if (e.emergencyPhone != null) _PhoneRow(label: s.emergencyPhone, number: e.emergencyPhone!, emergency: true),
        if (e.email != null) InfoRow(label: s.email, value: e.email, icon: Icons.email_rounded),
        if (e.workingHours != null) InfoRow(label: s.workingHours, value: e.workingHours, icon: Icons.schedule_rounded),
        if (e.isFictionalContact) StatusChip(label: s.fictionalData, color: Brand.warningText),
      ]),
    );
  }
}

class _PhoneRow extends StatelessWidget {
  const _PhoneRow({required this.label, required this.number, this.emergency = false});
  final String label;
  final String number;
  final bool emergency;
  @override
  Widget build(BuildContext context) => InfoRow(
        label: label,
        value: number,
        icon: emergency ? Icons.emergency_rounded : Icons.phone_rounded,
        valueWidget: Align(
          alignment: AlignmentDirectional.centerStart,
          child: TextButton.icon(
            style: TextButton.styleFrom(padding: EdgeInsets.zero, foregroundColor: emergency ? Brand.emergency : Brand.primary),
            onPressed: () => showDemoCallDialog(context, number),
            icon: const Icon(Icons.call_rounded, size: 18),
            label: Text(number, textDirection: TextDirection.ltr),
          ),
        ),
      );
}
