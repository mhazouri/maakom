import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';
import 'package:uuid/uuid.dart';

import '../../core/location/location_service.dart';
import '../../core/sos/sos_queue.dart';
import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';
import 'sos_status.dart';

/// SOS confirmation & submission. The request is persisted on the device before any network attempt; the screen
/// shows the local delivery state until the server acknowledges it, then opens the case.
class SosScreen extends StatefulWidget {
  const SosScreen({super.key});

  @override
  State<SosScreen> createState() => _SosScreenState();
}

class _SosScreenState extends State<SosScreen> {
  bool _lifeThreatening = false;
  String? _category;
  String? _dependentId;
  final _description = TextEditingController();
  final _manualLocation = TextEditingController();
  final _hospital = TextEditingController();
  final _altPhone = TextEditingController();
  LocationResult? _location;
  bool _locating = false;
  bool _submitting = false;
  String? _submittedId;
  StreamSubscription<SosDelivery>? _sub;

  @override
  void initState() {
    super.initState();
    final app = context.read<AppState>();
    _sub = app.sos.deliveries.listen(_onDelivered);
    _captureLocation();
  }

  @override
  void dispose() {
    _sub?.cancel();
    _description.dispose();
    _manualLocation.dispose();
    _hospital.dispose();
    _altPhone.dispose();
    super.dispose();
  }

  Future<void> _captureLocation() async {
    final app = context.read<AppState>();
    setState(() => _locating = true);
    final r = await app.location.capture(preference: app.locationPreference);
    if (!mounted) return;
    setState(() {
      _location = r;
      _locating = false;
    });
  }

  void _onDelivered(SosDelivery d) {
    if (!mounted || d.request.clientRequestId != _submittedId) return;
    context.read<AppState>().refreshActiveCase();
    context.pushReplacement('/cases/${d.result.caseId}');
  }

  Future<void> _submit() async {
    final s = S.of(context);
    final app = context.read<AppState>();
    final ok = await confirmDialog(context, title: s.confirmSosTitle, body: s.confirmSosBody, confirmLabel: s.confirmSend, destructive: true);
    if (!ok || !mounted) return;
    setState(() => _submitting = true);
    final fix = _location?.fix;
    final trip = app.profile?.currentTrip;
    final payload = buildSosPayload(
      category: _category ?? 'Other',
      lifeThreatening: _lifeThreatening,
      viaWeb: kIsWeb,
      description: _description.text,
      latitude: fix?.latitude,
      longitude: fix?.longitude,
      accuracyMeters: fix?.accuracy,
      manualLocation: _manualLocation.text,
      countryCode: trip?.isAbroad == true ? trip!.countryCode : null,
      city: trip?.isAbroad == true ? trip!.city : null,
      hospitalName: _hospital.text,
      alternativePhone: _altPhone.text,
      dependentId: _dependentId,
    );
    // The idempotency key is generated before anything else so that a fast acknowledgement is never missed.
    final id = const Uuid().v4();
    payload['clientRequestId'] = id;
    _submittedId = id;
    try {
      await app.sos.enqueue(payload);
      if (!mounted) return;
      setState(() => _submitting = false);
    } catch (_) {
      if (!mounted) return;
      setState(() {
        _submitting = false;
        _submittedId = null;
      });
      showSnack(context, s.savedLocallyError, error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.watch<AppState>();
    final queue = context.watch<SosQueue>();
    final number = app.localEmergencyNumber;
    final submitted = _submittedId == null ? null : queue.find(_submittedId!);
    final delivered = queue.lastDelivery != null && queue.lastDelivery!.request.clientRequestId == _submittedId ? queue.lastDelivery : null;

    return Scaffold(
      appBar: AppBar(
        backgroundColor: Brand.emergency,
        foregroundColor: Brand.white,
        title: Text(s.sosTitle, style: const TextStyle(color: Brand.white)),
        leading: IconButton(icon: const Icon(Icons.close_rounded), tooltip: s.close, onPressed: () => context.canPop() ? context.pop() : context.go('/home')),
      ),
      body: SafeArea(
        child: Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 680),
            child: ListView(padding: const EdgeInsets.all(16), children: [
              _DangerBanner(number: number),
              const SizedBox(height: 16),
              if (_submittedId != null) ...[
                if (delivered != null)
                  SosReceivedCard(result: delivered.result, onOpen: () => context.pushReplacement('/cases/${delivered.result.caseId}'))
                else if (submitted != null)
                  SosItemTile(
                    item: submitted,
                    onRetry: () => queue.retry(submitted.clientRequestId),
                    onCancel: () async {
                      await cancelLocalSos(context, queue, submitted);
                      if (context.mounted && queue.find(submitted.clientRequestId) == null && queue.lastDelivery?.request.clientRequestId != _submittedId) {
                        context.canPop() ? context.pop() : context.go('/home');
                      }
                    },
                  ),
                const SizedBox(height: 16),
                OutlinedButton(onPressed: () => context.go('/home'), child: Text(s.navHome)),
              ] else
                ..._form(context, s, app),
            ]),
          ),
        ),
      ),
    );
  }

  List<Widget> _form(BuildContext context, S s, AppState app) {
    final dependents = app.profile?.dependents ?? const [];
    return [
      Card(
        child: SwitchListTile(
          key: const ValueKey('life-threatening'),
          value: _lifeThreatening,
          onChanged: (v) => setState(() => _lifeThreatening = v),
          activeThumbColor: Brand.white,
          activeTrackColor: Brand.emergency,
          title: Text(s.lifeThreatening, style: const TextStyle(fontWeight: FontWeight.w700)),
          subtitle: Text(s.lifeThreateningHint),
          secondary: Icon(Icons.monitor_heart_rounded, color: _lifeThreatening ? Brand.emergency : Brand.neutral),
        ),
      ),
      const SizedBox(height: 16),
      Semantics(header: true, child: Text(s.whatHappened, style: Theme.of(context).textTheme.titleMedium)),
      const SizedBox(height: 8),
      Wrap(spacing: 8, runSpacing: 8, children: [
        for (final c in S.categories)
          ChoiceChip(
            key: ValueKey('cat-$c'),
            label: Text(s.category(c)),
            selected: _category == c,
            showCheckmark: false,
            selectedColor: Brand.emergencyTint,
            side: BorderSide(color: _category == c ? Brand.emergency : Brand.line),
            labelStyle: TextStyle(color: _category == c ? Brand.emergencyDark : Brand.ink, fontWeight: _category == c ? FontWeight.w700 : FontWeight.w500),
            materialTapTargetSize: MaterialTapTargetSize.padded,
            onSelected: (_) => setState(() => _category = c),
          ),
      ]),
      if (dependents.isNotEmpty) ...[
        const SizedBox(height: 16),
        Semantics(header: true, child: Text(s.whoNeedsHelp, style: Theme.of(context).textTheme.titleMedium)),
        const SizedBox(height: 8),
        DropdownButtonFormField<String?>(
          initialValue: _dependentId,
          items: [
            DropdownMenuItem(value: null, child: Text(s.me)),
            for (final d in dependents) DropdownMenuItem(value: d.id, child: Text('${d.name(s.ar)} (${s.relation(d.relationship)})')),
          ],
          onChanged: (v) => setState(() => _dependentId = v),
        ),
      ],
      const SizedBox(height: 16),
      Semantics(header: true, child: Text(s.yourLocation, style: Theme.of(context).textTheme.titleMedium)),
      const SizedBox(height: 8),
      _LocationStatus(locating: _locating, result: _location, onRetry: _captureLocation),
      const SizedBox(height: 8),
      TextField(controller: _manualLocation, maxLength: 512, decoration: InputDecoration(labelText: s.manualLocation, prefixIcon: const Icon(Icons.place_outlined))),
      const SizedBox(height: 8),
      TextField(
        controller: _description,
        maxLength: 4000,
        minLines: 2,
        maxLines: 5,
        decoration: InputDecoration(labelText: s.descriptionOptional, alignLabelWithHint: true),
      ),
      Theme(
        data: Theme.of(context).copyWith(dividerColor: Colors.transparent),
        child: ExpansionTile(
          tilePadding: EdgeInsets.zero,
          title: Text(s.moreDetails, style: const TextStyle(fontWeight: FontWeight.w600)),
          children: [
            TextField(controller: _hospital, maxLength: 256, decoration: InputDecoration(labelText: s.hospitalNameOptional, prefixIcon: const Icon(Icons.local_hospital_outlined))),
            const SizedBox(height: 8),
            TextField(
              controller: _altPhone,
              maxLength: 32,
              keyboardType: TextInputType.phone,
              decoration: InputDecoration(labelText: s.alternativePhone, prefixIcon: const Icon(Icons.phone_outlined)),
            ),
          ],
        ),
      ),
      const SizedBox(height: 12),
      SizedBox(
        height: 64,
        child: FilledButton.icon(
          key: const ValueKey('send-sos'),
          style: FilledButton.styleFrom(backgroundColor: Brand.emergency, textStyle: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
          onPressed: _submitting ? null : _submit,
          icon: _submitting
              ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2, color: Brand.white))
              : const Icon(Icons.sos_rounded, size: 28),
          label: Text(s.sendSos),
        ),
      ),
      const SizedBox(height: 8),
      Text(s.confirmSosBody, textAlign: TextAlign.center, style: const TextStyle(color: Brand.muted, fontSize: 12.5)),
    ];
  }
}

class _DangerBanner extends StatelessWidget {
  const _DangerBanner({required this.number});
  final String number;
  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(color: Brand.emergencyTint, borderRadius: BorderRadius.circular(16), border: Border.all(color: Brand.emergency.withValues(alpha: 0.4))),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          const Icon(Icons.warning_amber_rounded, color: Brand.emergency, size: 28),
          const SizedBox(width: 10),
          Expanded(child: Text(s.lifeDangerGuidance(number), style: const TextStyle(color: Brand.emergencyDark, fontWeight: FontWeight.w700, height: 1.45))),
        ]),
        const SizedBox(height: 10),
        OutlinedButton.icon(
          style: OutlinedButton.styleFrom(foregroundColor: Brand.emergency, side: const BorderSide(color: Brand.emergency), backgroundColor: Brand.white),
          onPressed: () => showDemoCallDialog(context, number),
          icon: const Icon(Icons.phone_in_talk_rounded),
          label: Text(s.callLocal(number)),
        ),
      ]),
    );
  }
}

class _LocationStatus extends StatelessWidget {
  const _LocationStatus({required this.locating, required this.result, required this.onRetry});
  final bool locating;
  final LocationResult? result;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    if (locating) {
      return Row(children: [
        const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2)),
        const SizedBox(width: 10),
        Text(s.locationCapturing),
      ]);
    }
    final r = result;
    if (r == null) return const SizedBox.shrink();
    if (r.ok) {
      return Row(children: [
        const Icon(Icons.my_location_rounded, color: Brand.secondary),
        const SizedBox(width: 8),
        Expanded(child: Text(s.locationCaptured(r.fix!.accuracy.toStringAsFixed(0)), style: const TextStyle(color: Brand.secondary, fontWeight: FontWeight.w600))),
      ]);
    }
    final text = switch (r.failure!) {
      LocationFailure.disabledByPreference => s.locationDisabledPref,
      LocationFailure.denied || LocationFailure.deniedForever => s.locationDenied,
      LocationFailure.serviceDisabled => s.locationServiceOff,
      _ => s.locationUnavailable,
    };
    return Row(children: [
      const Icon(Icons.location_off_rounded, color: Brand.warningText),
      const SizedBox(width: 8),
      Expanded(child: Text(text, style: const TextStyle(color: Brand.warningText))),
      if (r.failure != LocationFailure.disabledByPreference) TextButton(onPressed: onRetry, child: Text(s.retryLocation)),
    ]);
  }
}
