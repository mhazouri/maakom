import 'dart:async';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/realtime/realtime_service.dart';
import '../../core/state/app_state.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Medical-evacuation tracking (read-only for the citizen and authorised family followers). The citizen API exposes
/// the evacuation through the case detail (`CaseDetailDto.evacuation`).
class EvacuationScreen extends StatefulWidget {
  const EvacuationScreen({super.key, required this.caseId});
  final String caseId;

  @override
  State<EvacuationScreen> createState() => _EvacuationScreenState();
}

class _EvacuationScreenState extends State<EvacuationScreen> {
  CaseDetail? _case;
  Object? _error;
  bool _loading = true;
  StreamSubscription<RealtimeEvent>? _sub;

  @override
  void initState() {
    super.initState();
    final app = context.read<AppState>();
    final cached = app.cache.get('case.${widget.caseId}');
    if (cached?.data is Map && (cached!.data as Map)['detail'] is Map) {
      _case = CaseDetail.fromJson(Map<String, dynamic>.from((cached.data as Map)['detail'] as Map));
    }
    _sub = app.realtime.stream.listen((e) {
      if (e.caseId == widget.caseId || e.name == 'resynced') _load();
    });
    _load();
  }

  @override
  void dispose() {
    _sub?.cancel();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final raw = await context.read<AppState>().api.caseDetailRaw(widget.caseId);
      if (!mounted) return;
      setState(() {
        _case = CaseDetail.fromJson(raw);
        _error = null;
        _loading = false;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e;
        _loading = false;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final c = _case;
    final ev = c?.evacuation;
    return Scaffold(
      appBar: AppBar(
        title: Text(s.evacuationTitle),
        leading: IconButton(icon: const BackButtonIcon(), tooltip: s.back, onPressed: () => context.canPop() ? context.pop() : context.go('/cases/${widget.caseId}')),
        actions: [IconButton(onPressed: _loading ? null : _load, tooltip: s.refresh, icon: const Icon(Icons.refresh_rounded))],
      ),
      body: c == null
          ? (_error != null ? StateView.error(_error!, onRetry: _load) : StateView.loading())
          : RefreshIndicator(
              onRefresh: _load,
              child: ListView(padding: const EdgeInsets.all(16), children: [
                Center(
                  child: ConstrainedBox(
                    constraints: const BoxConstraints(maxWidth: 820),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                      if (_error != null) ...[OfflineNote(text: s.offlineCached), const SizedBox(height: 12)],
                      if (ev == null)
                        StateView.empty(s.noEvacuation, icon: Icons.flight_land_rounded)
                      else ...[
                        _Summary(ev: ev, reference: c.summary.referenceNumber),
                        const SizedBox(height: 12),
                        _Clearance(ev: ev),
                        const SizedBox(height: 12),
                        _Logistics(ev: ev, app: context.read<AppState>()),
                        const SizedBox(height: 12),
                        _Segments(ev: ev, app: context.read<AppState>()),
                        const SizedBox(height: 12),
                        SectionCard(title: s.milestones, icon: Icons.flag_circle_rounded, child: MilestoneProgress(current: ev.milestone, cancelled: ev.status == 'Cancelled')),
                        const SizedBox(height: 12),
                        Text(s.familyCanView, textAlign: TextAlign.center, style: const TextStyle(color: Brand.muted, fontSize: 12.5)),
                      ],
                    ]),
                  ),
                ),
              ]),
            ),
    );
  }
}

class _Summary extends StatelessWidget {
  const _Summary({required this.ev, required this.reference});
  final Evacuation ev;
  final String? reference;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final idx = S.milestoneOrder.indexOf(ev.milestone);
    final pct = idx < 0 ? 0.0 : (idx + 1) / S.milestoneOrder.length;
    return Container(
      padding: const EdgeInsets.all(18),
      decoration: BoxDecoration(gradient: Brand.gradient, borderRadius: BorderRadius.circular(20)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(children: [
          const Icon(Icons.flight_rounded, color: Brand.white),
          const SizedBox(width: 8),
          Expanded(child: Text(s.evacuationStatus(ev.status), style: const TextStyle(color: Brand.white, fontSize: 20, fontWeight: FontWeight.w700))),
          if (reference != null) Text(reference!, textDirection: TextDirection.ltr, style: TextStyle(color: Brand.white.withValues(alpha: 0.8))),
        ]),
        const SizedBox(height: 6),
        Text(s.milestone(ev.milestone), style: TextStyle(color: Brand.white.withValues(alpha: 0.9))),
        const SizedBox(height: 12),
        Semantics(
          label: '${s.milestones}: ${idx + 1}/${S.milestoneOrder.length}',
          child: ClipRRect(
            borderRadius: BorderRadius.circular(6),
            child: LinearProgressIndicator(value: pct, minHeight: 8, color: Brand.gold, backgroundColor: Brand.white.withValues(alpha: 0.2)),
          ),
        ),
        if ((ev.latestUpdate ?? '').isNotEmpty) ...[
          const SizedBox(height: 12),
          Text(s.latestUpdateLabel, style: TextStyle(color: Brand.white.withValues(alpha: 0.75), fontSize: 12)),
          Text(ev.latestUpdate!, style: const TextStyle(color: Brand.white)),
          if (ev.latestUpdateAt != null) Text(Fmt.relativeAndAbsolute(ev.latestUpdateAt, s), style: TextStyle(color: Brand.white.withValues(alpha: 0.75), fontSize: 12)),
        ],
        if (ev.status == 'Cancelled' && (ev.cancellationReason ?? '').isNotEmpty) ...[
          const SizedBox(height: 8),
          Text(ev.cancellationReason!, style: const TextStyle(color: Brand.white)),
        ],
      ]),
    );
  }
}

class _Clearance extends StatelessWidget {
  const _Clearance({required this.ev});
  final Evacuation ev;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final latest = ev.clearances.isEmpty ? null : (List.of(ev.clearances)..sort((a, b) => (a.assessedAt ?? DateTime(0)).compareTo(b.assessedAt ?? DateTime(0)))).last;
    final color = switch (ev.fitToFly) { 'FitToFly' || 'FitToFlyWithMedicalEscort' => Brand.secondary, 'NotFitToFly' => Brand.emergency, _ => Brand.warningText };
    return SectionCard(
      title: s.medicalClearance,
      icon: Icons.medical_information_rounded,
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        StatusChip(label: s.fitToFly(ev.fitToFly), color: color, icon: Icons.airplanemode_active_rounded),
        if (ev.medicalEscortRequired) ...[const SizedBox(height: 8), StatusChip(label: s.medicalEscort, color: Brand.info, icon: Icons.medical_services_rounded)],
        if (latest != null) ...[
          const SizedBox(height: 8),
          if ((latest.conditions ?? '').isNotEmpty) Text(latest.conditions!),
          if ((latest.notes ?? '').isNotEmpty) Text(latest.notes!, style: const TextStyle(color: Brand.muted)),
          Text(
            [latest.clinicianName, latest.clinicianOrganization, Fmt.dateTime(latest.assessedAt, s)].whereType<String>().where((x) => x.isNotEmpty).join(' · '),
            style: const TextStyle(color: Brand.muted, fontSize: 12),
          ),
        ],
      ]),
    );
  }
}

class _Logistics extends StatelessWidget {
  const _Logistics({required this.ev, required this.app});
  final Evacuation ev;
  final AppState app;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final dep = [ev.departureLocation, app.countryByCode(ev.departureCountryCode)?.name(s.ar) ?? ev.departureCountryCode].whereType<String>().where((x) => x.isNotEmpty).join(', ');
    return SectionCard(
      title: s.transportProvider,
      icon: Icons.local_shipping_rounded,
      child: Column(children: [
        InfoRow(icon: Icons.business_rounded, label: s.transportProvider, value: [ev.transportProviderName, ev.providerReference].whereType<String>().join(' · ')),
        InfoRow(icon: Icons.flight_class_rounded, label: s.transportMode, value: s.mode(ev.plannedMode)),
        InfoRow(icon: Icons.flight_takeoff_rounded, label: s.departureLocation, value: dep),
        InfoRow(
          icon: Icons.local_hospital_rounded,
          label: s.receivingHospital,
          value: ev.receivingHospitalName == null ? null : '${ev.receivingHospitalName} · ${ev.receivingHospitalConfirmed ? s.confirmedLabel : s.notConfirmed}',
        ),
        if ((ev.destination ?? '').isNotEmpty) InfoRow(icon: Icons.flight_land_rounded, label: s.destination, value: ev.destination),
        InfoRow(icon: Icons.schedule_rounded, label: s.estimatedDeparture, value: Fmt.dateTime(ev.estimatedDeparture, s)),
        InfoRow(icon: Icons.schedule_send_rounded, label: s.estimatedArrival, value: Fmt.dateTime(ev.estimatedArrival, s)),
        if (ev.actualDeparture != null) InfoRow(icon: Icons.flight_takeoff_rounded, label: s.actualDeparture, value: Fmt.dateTime(ev.actualDeparture, s)),
        if (ev.actualArrival != null) InfoRow(icon: Icons.flight_land_rounded, label: s.actualArrival, value: Fmt.dateTime(ev.actualArrival, s)),
      ]),
    );
  }
}

IconData modeIcon(String mode) => switch (mode) {
      'AirAmbulance' => Icons.airport_shuttle_rounded,
      'GroundAmbulance' => Icons.emergency_rounded,
      'CommercialFlight' || 'CommercialFlightWithEscort' => Icons.flight_rounded,
      _ => Icons.route_rounded,
    };

class _Segments extends StatelessWidget {
  const _Segments({required this.ev, required this.app});
  final Evacuation ev;
  final AppState app;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    String place(String? loc, String? cc) =>
        [loc, app.countryByCode(cc)?.name(s.ar) ?? cc].whereType<String>().where((x) => x.isNotEmpty).join(', ');
    return SectionCard(
      title: s.segments,
      icon: Icons.alt_route_rounded,
      child: ev.segments.isEmpty
          ? Text(s.noSegments, style: const TextStyle(color: Brand.muted))
          : Column(children: [
              for (final seg in ev.segments)
                Container(
                  margin: const EdgeInsets.only(bottom: 10),
                  padding: const EdgeInsets.all(12),
                  decoration: BoxDecoration(color: Brand.background, borderRadius: BorderRadius.circular(14), border: Border.all(color: Brand.line)),
                  child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    CircleAvatar(backgroundColor: Brand.primaryTint, child: Icon(modeIcon(seg.mode), color: Brand.primary, semanticLabel: s.mode(seg.mode))),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Row(children: [
                          Expanded(child: Text('${seg.sequence}. ${s.mode(seg.mode)}', style: const TextStyle(fontWeight: FontWeight.w700))),
                          StatusChip(label: s.segmentStatus(seg.status), color: seg.status == 'Completed' ? Brand.secondary : (seg.status == 'InProgress' ? Brand.info : Brand.neutral)),
                        ]),
                        const SizedBox(height: 4),
                        Text('${place(seg.fromLocation, seg.fromCountryCode)}  →  ${place(seg.toLocation, seg.toCountryCode)}'),
                        const SizedBox(height: 4),
                        Text('${s.scheduled}: ${Fmt.dateTime(seg.scheduledDeparture, s)} → ${Fmt.dateTime(seg.scheduledArrival, s)}', style: const TextStyle(fontSize: 12.5, color: Brand.muted)),
                        if (seg.actualDeparture != null || seg.actualArrival != null)
                          Text('${s.actual}: ${Fmt.dateTime(seg.actualDeparture, s)} → ${Fmt.dateTime(seg.actualArrival, s)}', style: const TextStyle(fontSize: 12.5, color: Brand.muted)),
                        if ((seg.transportReference ?? '').isNotEmpty) Text(seg.transportReference!, textDirection: TextDirection.ltr, style: const TextStyle(fontSize: 12.5)),
                        if (seg.medicalEscort) Text(s.medicalEscort, style: const TextStyle(fontSize: 12.5, color: Brand.info)),
                      ]),
                    ),
                  ]),
                ),
            ]),
    );
  }
}

/// 14-milestone progress indicator.
class MilestoneProgress extends StatelessWidget {
  const MilestoneProgress({super.key, required this.current, this.cancelled = false});
  final String current;
  final bool cancelled;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final idx = S.milestoneOrder.indexOf(current);
    return Column(children: [
      for (var i = 0; i < S.milestoneOrder.length; i++)
        Semantics(
          label: '${s.milestone(S.milestoneOrder[i])}: ${i < idx ? s.done : (i == idx ? s.status : '')}',
          child: ExcludeSemantics(
            child: Row(children: [
              Column(children: [
                Container(width: 2, height: 8, color: i == 0 ? Colors.transparent : (i <= idx ? Brand.secondary : Brand.line)),
                Container(
                  width: 22,
                  height: 22,
                  decoration: BoxDecoration(
                    shape: BoxShape.circle,
                    color: i < idx || (i == idx && current == 'Completed') ? Brand.secondary : (i == idx ? (cancelled ? Brand.neutral : Brand.gold) : Brand.white),
                    border: Border.all(color: i <= idx ? Brand.secondary : Brand.line, width: 2),
                  ),
                  child: i < idx || (i == idx && current == 'Completed') ? const Icon(Icons.check_rounded, size: 14, color: Brand.white) : null,
                ),
                Container(width: 2, height: 8, color: i == S.milestoneOrder.length - 1 ? Colors.transparent : (i < idx ? Brand.secondary : Brand.line)),
              ]),
              const SizedBox(width: 12),
              Expanded(
                child: Text(
                  s.milestone(S.milestoneOrder[i]),
                  style: TextStyle(
                    fontWeight: i == idx ? FontWeight.w700 : FontWeight.w400,
                    color: i <= idx ? Brand.ink : Brand.muted,
                  ),
                ),
              ),
            ]),
          ),
        ),
    ]);
  }
}
