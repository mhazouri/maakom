import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import 'package:url_launcher/url_launcher.dart';

import '../../core/location/location_service.dart';
import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Nearby hospitals from the citizen's GPS position, or by country when location is unavailable.
class HospitalsScreen extends StatefulWidget {
  const HospitalsScreen({super.key});

  @override
  State<HospitalsScreen> createState() => _HospitalsScreenState();
}

class _HospitalsScreenState extends State<HospitalsScreen> {
  Future<List<Hospital>>? _future;
  LocationResult? _location;
  String? _country;
  bool _locating = false;

  @override
  void initState() {
    super.initState();
    _country = context.read<AppState>().currentCountryCode;
    _locate();
  }

  Future<void> _locate() async {
    final app = context.read<AppState>();
    setState(() => _locating = true);
    final r = await app.location.capture(preference: app.locationPreference);
    if (!mounted) return;
    setState(() {
      _location = r;
      _locating = false;
      _future = r.ok ? app.api.nearbyHospitals(r.fix!.latitude, r.fix!.longitude, radiusKm: 100, max: 25) : app.api.hospitals(countryCode: _country);
    });
  }

  void _byCountry(String? code) {
    final app = context.read<AppState>();
    setState(() {
      _country = code;
      _location = null;
      _future = app.api.hospitals(countryCode: code);
    });
  }

  Future<void> _openMaps(Hospital h) async {
    if (h.latitude == null || h.longitude == null) return;
    final uri = Uri.https('www.google.com', '/maps/search/', {'api': '1', 'query': '${h.latitude},${h.longitude}'});
    final ok = await launchUrl(uri, mode: kIsWeb ? LaunchMode.platformDefault : LaunchMode.externalApplication);
    if (!ok && mounted) showSnack(context, S.of(context).errorTitle, error: true);
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.watch<AppState>();
    return Scaffold(
      appBar: AppBar(title: Text(s.hospitalsTitle), actions: [IconButton(onPressed: _locate, tooltip: s.retryLocation, icon: const Icon(Icons.my_location_rounded))]),
      body: Column(children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 8, 16, 0),
          child: Row(children: [
            Expanded(
              child: _locating
                  ? Text(s.findingHospitals)
                  : Text(
                      _location?.ok == true ? s.locationCaptured(_location!.fix!.accuracy.toStringAsFixed(0)) : s.useCountryList,
                      style: TextStyle(color: _location?.ok == true ? Brand.secondary : Brand.muted, fontWeight: FontWeight.w600),
                    ),
            ),
            if (_location?.ok != true)
              DropdownButton<String?>(
                value: _country,
                hint: Text(s.country),
                items: [
                  DropdownMenuItem(value: null, child: Text(s.allCountries)),
                  for (final c in app.countries) DropdownMenuItem(value: c.code, child: Text(c.name(s.ar))),
                ],
                onChanged: _byCountry,
              ),
          ]),
        ),
        Expanded(
          child: _future == null
              ? StateView.loading(message: s.findingHospitals)
              : FutureBuilder<List<Hospital>>(
                  future: _future,
                  builder: (context, snap) {
                    if (snap.connectionState != ConnectionState.done) return StateView.loading(message: s.findingHospitals);
                    if (snap.hasError) return StateView.error(snap.error!, onRetry: _locate);
                    final list = snap.data!;
                    if (list.isEmpty) return StateView.empty(s.noHospitals, icon: Icons.local_hospital_outlined);
                    return ListView.separated(
                      padding: const EdgeInsets.all(16),
                      itemCount: list.length,
                      separatorBuilder: (_, _) => const SizedBox(height: 10),
                      itemBuilder: (context, i) => _HospitalCard(h: list[i], onMaps: () => _openMaps(list[i])),
                    );
                  },
                ),
        ),
      ]),
    );
  }
}

class _HospitalCard extends StatelessWidget {
  const _HospitalCard({required this.h, required this.onMaps});
  final Hospital h;
  final VoidCallback onMaps;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [
            const Icon(Icons.local_hospital_rounded, color: Brand.emergency),
            const SizedBox(width: 8),
            Expanded(child: Text(h.name(s.ar), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16))),
            if (h.distanceKm != null) Text(s.kmAway(h.distanceKm!.toStringAsFixed(1)), style: const TextStyle(color: Brand.secondary, fontWeight: FontWeight.w600)),
          ]),
          const SizedBox(height: 4),
          Text([h.address, h.city].whereType<String>().where((x) => x.isNotEmpty).join(' · '), style: const TextStyle(color: Brand.muted)),
          if ((h.specialties ?? '').isNotEmpty) Text(h.specialties!, style: const TextStyle(fontSize: 12.5)),
          const SizedBox(height: 8),
          Wrap(spacing: 6, runSpacing: 6, children: [
            if (h.hasEmergencyDepartment) StatusChip(label: s.emergencyDept, color: Brand.emergency, icon: Icons.emergency_rounded),
            if (h.isPartner) StatusChip(label: s.partnerHospital, color: Brand.secondary, icon: Icons.handshake_rounded),
            if (h.acceptsGop) StatusChip(label: s.acceptsGop, color: Brand.info, icon: Icons.receipt_long_rounded),
            if (h.isFictional) StatusChip(label: s.fictionalData, color: Brand.warningText),
          ]),
          const SizedBox(height: 8),
          Wrap(spacing: 8, runSpacing: 8, children: [
            if (h.phone != null)
              OutlinedButton.icon(onPressed: () => showDemoCallDialog(context, h.phone!), icon: const Icon(Icons.call_rounded), label: Text(h.phone!, textDirection: TextDirection.ltr)),
            if (h.latitude != null) OutlinedButton.icon(onPressed: onMaps, icon: const Icon(Icons.map_rounded), label: Text(s.openInMaps)),
          ]),
        ]),
      ),
    );
  }
}
