import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Emergency contact directory: local emergency, ambulance and police numbers per country.
class EmergencyNumbersScreen extends StatefulWidget {
  const EmergencyNumbersScreen({super.key});

  @override
  State<EmergencyNumbersScreen> createState() => _EmergencyNumbersScreenState();
}

class _EmergencyNumbersScreenState extends State<EmergencyNumbersScreen> {
  String _query = '';
  bool _loading = false;

  @override
  void initState() {
    super.initState();
    final app = context.read<AppState>();
    if (app.countries.isEmpty) {
      _loading = true;
      app.loadCountries().whenComplete(() => mounted ? setState(() => _loading = false) : null);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.watch<AppState>();
    final current = app.countryByCode(app.currentCountryCode);
    final q = _query.trim().toLowerCase();
    final list = app.countries
        .where((c) => q.isEmpty || c.name(true).toLowerCase().contains(q) || c.name(false).toLowerCase().contains(q) || c.code.toLowerCase() == q)
        .toList();
    return Scaffold(
      appBar: AppBar(title: Text(s.numbersTitle)),
      body: ListView(padding: const EdgeInsets.all(16), children: [
        if (current != null) ...[
          Text(s.yourCurrentCountry, style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 8),
          _CountryNumbers(c: current, highlight: true),
          const SizedBox(height: 16),
        ],
        TextField(
          decoration: InputDecoration(labelText: s.search, prefixIcon: const Icon(Icons.search_rounded)),
          onChanged: (v) => setState(() => _query = v),
        ),
        const SizedBox(height: 12),
        if (_loading)
          StateView.loading(compact: true)
        else if (list.isEmpty)
          StateView.empty(s.emptyTitle, compact: true)
        else
          for (final c in list) Padding(padding: const EdgeInsets.only(bottom: 8), child: _CountryNumbers(c: c)),
      ]),
    );
  }
}

class _CountryNumbers extends StatelessWidget {
  const _CountryNumbers({required this.c, this.highlight = false});
  final Country c;
  final bool highlight;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    Widget numberButton(String label, String? number, IconData icon) => number == null || number.isEmpty
        ? const SizedBox.shrink()
        : OutlinedButton.icon(
            style: OutlinedButton.styleFrom(foregroundColor: Brand.emergency, side: const BorderSide(color: Brand.emergency)),
            onPressed: () => showDemoCallDialog(context, number),
            icon: Icon(icon, size: 18),
            label: Text('$label $number'),
          );
    return Card(
      shape: highlight ? RoundedRectangleBorder(borderRadius: BorderRadius.circular(18), side: const BorderSide(color: Brand.emergency, width: 1.4)) : null,
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [
            Text(c.code, style: const TextStyle(fontWeight: FontWeight.w700, color: Brand.muted)),
            const SizedBox(width: 8),
            Expanded(child: Text(c.name(s.ar), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16))),
          ]),
          const SizedBox(height: 8),
          Wrap(spacing: 8, runSpacing: 8, children: [
            numberButton(s.general, c.emergencyNumber, Icons.sos_rounded),
            numberButton(s.ambulance, c.ambulanceNumber, Icons.emergency_rounded),
            numberButton(s.police, c.policeNumber, Icons.local_police_rounded),
          ]),
          if (highlight && pick(s.ar, c.travelAdvisoryAr, c.travelAdvisoryEn).isNotEmpty) ...[
            const SizedBox(height: 8),
            Text(pick(s.ar, c.travelAdvisoryAr, c.travelAdvisoryEn), style: const TextStyle(color: Brand.muted)),
          ],
        ]),
      ),
    );
  }
}
