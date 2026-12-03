import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Trips list and optional self-registration.
class TripsScreen extends StatefulWidget {
  const TripsScreen({super.key});

  @override
  State<TripsScreen> createState() => _TripsScreenState();
}

class _TripsScreenState extends State<TripsScreen> {
  late Future<List<TravelRecord>> _future = context.read<AppState>().api.trips();

  Future<void> _refresh() async {
    setState(() => _future = context.read<AppState>().api.trips());
    await _future;
  }

  Future<void> _register() async {
    final ok = await showModalBottomSheet<bool>(context: context, isScrollControlled: true, showDragHandle: true, builder: (_) => const _RegisterTripSheet());
    if (ok == true && mounted) {
      showSnack(context, S.of(context).tripRegistered);
      await _refresh();
      if (mounted) await context.read<AppState>().refreshHome(silent: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(s.tripsTitle)),
      floatingActionButton: FloatingActionButton.extended(onPressed: _register, icon: const Icon(Icons.add_rounded), label: Text(s.registerTrip)),
      body: RefreshIndicator(
        onRefresh: _refresh,
        child: FutureBuilder<List<TravelRecord>>(
          future: _future,
          builder: (context, snap) {
            if (snap.connectionState != ConnectionState.done) return ListView(children: [StateView.loading()]);
            if (snap.hasError) return ListView(children: [StateView.error(snap.error!, onRetry: _refresh)]);
            final list = snap.data!;
            return ListView(padding: const EdgeInsets.fromLTRB(16, 16, 16, 96), children: [
              Text(s.registerTripHint, style: const TextStyle(color: Brand.muted)),
              const SizedBox(height: 12),
              if (list.isEmpty) StateView.empty(s.noTrips, icon: Icons.luggage_outlined),
              for (final t in list)
                Padding(
                  padding: const EdgeInsets.only(bottom: 10),
                  child: Card(
                    child: ListTile(
                      minVerticalPadding: 12,
                      leading: Icon(t.isAbroad ? Icons.flight_takeoff_rounded : Icons.flight_land_rounded, color: t.isAbroad ? Brand.secondary : Brand.neutral),
                      title: Text('${t.name(s.ar)}${t.city == null ? '' : ' · ${t.city}'}', style: const TextStyle(fontWeight: FontWeight.w700)),
                      subtitle: Text([
                        '${s.departureDate}: ${Fmt.date(t.departedAt, s)}',
                        if (t.returnedAt != null) '${s.returned}: ${Fmt.date(t.returnedAt, s)}',
                        if (t.plannedReturnDate != null) '${s.plannedReturn}: ${Fmt.date(t.plannedReturnDate, s)}',
                        t.source == 'BorderEvent' ? s.viaBorder : s.selfRegistered,
                        if (t.travelReference != null) t.travelReference!,
                      ].join(' · ')),
                      trailing: StatusChip(label: t.isAbroad ? s.abroad : s.returned, color: t.isAbroad ? Brand.secondary : Brand.neutral),
                    ),
                  ),
                ),
            ]);
          },
        ),
      ),
    );
  }
}

class _RegisterTripSheet extends StatefulWidget {
  const _RegisterTripSheet();
  @override
  State<_RegisterTripSheet> createState() => _RegisterTripSheetState();
}

class _RegisterTripSheetState extends State<_RegisterTripSheet> {
  String? _country;
  final _city = TextEditingController();
  final _notes = TextEditingController();
  DateTime _departure = DateTime.now();
  DateTime? _return;
  bool _busy = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    final app = context.read<AppState>();
    if (app.countries.isEmpty) app.loadCountries();
  }

  @override
  void dispose() {
    _city.dispose();
    _notes.dispose();
    super.dispose();
  }

  Future<DateTime?> _pickDate(DateTime initial, {DateTime? first}) =>
      showDatePicker(context: context, initialDate: initial, firstDate: first ?? DateTime.now().subtract(const Duration(days: 365)), lastDate: DateTime.now().add(const Duration(days: 365)));

  Future<void> _submit() async {
    if (_country == null) {
      setState(() => _error = S.of(context).chooseCountry);
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await context.read<AppState>().api.registerTrip(countryCode: _country!, city: _city.text, departure: _departure, plannedReturn: _return, notes: _notes.text);
      if (mounted) Navigator.pop(context, true);
    } catch (e) {
      if (mounted) {
        setState(() {
          _busy = false;
          _error = errorText(context, e);
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.watch<AppState>();
    return Padding(
      padding: EdgeInsets.fromLTRB(20, 0, 20, 20 + MediaQuery.viewInsetsOf(context).bottom),
      child: SingleChildScrollView(
        child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(s.registerTripTitle, style: Theme.of(context).textTheme.titleLarge),
          const SizedBox(height: 12),
          DropdownButtonFormField<String>(
            initialValue: _country,
            decoration: InputDecoration(labelText: s.country),
            items: [for (final c in app.countries.where((c) => c.code != 'SA')) DropdownMenuItem(value: c.code, child: Text(c.name(s.ar)))],
            onChanged: (v) => setState(() => _country = v),
          ),
          const SizedBox(height: 12),
          TextField(controller: _city, maxLength: 128, decoration: InputDecoration(labelText: '${s.city} (${s.optional})')),
          ListTile(
            contentPadding: EdgeInsets.zero,
            leading: const Icon(Icons.flight_takeoff_rounded),
            title: Text(s.departureDate),
            subtitle: Text(Fmt.date(_departure, s)),
            onTap: () async {
              final d = await _pickDate(_departure);
              if (d != null) setState(() => _departure = d);
            },
          ),
          ListTile(
            contentPadding: EdgeInsets.zero,
            leading: const Icon(Icons.flight_land_rounded),
            title: Text('${s.plannedReturn} (${s.optional})'),
            subtitle: Text(_return == null ? '—' : Fmt.date(_return, s)),
            onTap: () async {
              final d = await _pickDate(_return ?? _departure.add(const Duration(days: 7)), first: _departure);
              if (d != null) setState(() => _return = d);
            },
          ),
          TextField(controller: _notes, maxLength: 500, decoration: InputDecoration(labelText: '${s.notes} (${s.optional})')),
          if (_error != null) Padding(padding: const EdgeInsets.only(bottom: 8), child: Text(_error!, style: const TextStyle(color: Brand.emergencyDark))),
          FilledButton(onPressed: _busy ? null : _submit, child: _busy ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2)) : Text(s.registerTrip)),
        ]),
      ),
    );
  }
}
