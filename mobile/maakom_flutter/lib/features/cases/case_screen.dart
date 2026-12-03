import 'dart:async';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/realtime/realtime_service.dart';
import '../../core/sos/sos_queue.dart';
import '../../core/state/app_state.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';
import '../sos/sos_status.dart';
import 'case_widgets.dart';

/// Active case: live status, people involved, coverage/GOP/evacuation, timeline and quick links.
/// Survives restarts and offline periods by caching the last server copy.
class CaseScreen extends StatefulWidget {
  const CaseScreen({super.key, required this.caseId});
  final String caseId;

  @override
  State<CaseScreen> createState() => _CaseScreenState();
}

class _CaseScreenState extends State<CaseScreen> {
  CaseDetail? _case;
  List<TimelineEvent> _timeline = [];
  Object? _error;
  bool _loading = true;
  DateTime? _cachedAt;
  int _unread = 0;
  StreamSubscription<RealtimeEvent>? _sub;
  Timer? _debounce;

  String get _cacheKey => 'case.${widget.caseId}';

  @override
  void initState() {
    super.initState();
    final app = context.read<AppState>();
    final cached = app.cache.get(_cacheKey);
    if (cached?.data is Map) {
      final m = Map<String, dynamic>.from(cached!.data as Map);
      if (m['detail'] is Map) _case = CaseDetail.fromJson(Map<String, dynamic>.from(m['detail'] as Map));
      _timeline = parseList(m['timeline'], TimelineEvent.fromJson);
      _cachedAt = cached.savedAt;
    }
    _sub = app.realtime.stream.listen((e) {
      if (e.name == 'resynced' || e.caseId == widget.caseId) {
        _debounce?.cancel();
        _debounce = Timer(const Duration(milliseconds: 350), _load);
      }
    });
    _load();
  }

  @override
  void dispose() {
    _sub?.cancel();
    _debounce?.cancel();
    super.dispose();
  }

  Future<void> _load() async {
    final app = context.read<AppState>();
    setState(() => _loading = true);
    try {
      final results = await Future.wait([app.api.caseDetailRaw(widget.caseId), app.api.client.get('/api/app/case/${widget.caseId}/timeline')]);
      final raw = results[0] as Map<String, dynamic>;
      final detail = CaseDetail.fromJson(raw);
      final timeline = parseList(results[1], TimelineEvent.fromJson)..sort((a, b) => (b.occurredAt ?? DateTime(0)).compareTo(a.occurredAt ?? DateTime(0)));
      int unread = 0;
      try {
        unread = await app.api.unreadMessages(widget.caseId);
      } catch (_) {}
      await app.cache.put(_cacheKey, {'detail': raw, 'timeline': results[1]});
      unawaited(app.realtime.joinCase(widget.caseId));
      if (!mounted) return;
      setState(() {
        _case = detail;
        _timeline = timeline;
        _unread = unread;
        _error = null;
        _cachedAt = null;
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

  Future<void> _cancel() async {
    final s = S.of(context);
    final app = context.read<AppState>();
    final reason = TextEditingController(text: s.cancelReasonDefault);
    final ok = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text(s.cancelCaseTitle),
        content: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(s.cancelCaseHint),
          const SizedBox(height: 12),
          TextField(controller: reason, maxLength: 1000, decoration: InputDecoration(labelText: s.cancelReason)),
        ]),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx, false), child: Text(s.back)),
          FilledButton(style: FilledButton.styleFrom(backgroundColor: Brand.emergency), onPressed: () => Navigator.pop(ctx, true), child: Text(s.cancelCase)),
        ],
      ),
    );
    if (ok != true || !mounted) return;
    try {
      await app.api.cancelCase(widget.caseId, reason.text.trim().isEmpty ? s.cancelReasonDefault : reason.text.trim());
      if (!mounted) return;
      showSnack(context, s.caseCancelled);
      unawaited(app.refreshActiveCase());
      await _load();
    } catch (e) {
      if (mounted) showSnack(context, errorText(context, e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final c = _case;
    final delivery = context.select<SosQueue, SosDelivery?>((q) => q.lastDelivery);
    final justSent = delivery != null && delivery.result.caseId == widget.caseId && DateTime.now().difference(delivery.deliveredAt).inMinutes < 30;
    return Scaffold(
      appBar: AppBar(
        title: Text(c?.summary.referenceNumber ?? s.caseTitle, textDirection: TextDirection.ltr),
        leading: IconButton(icon: const BackButtonIcon(), tooltip: s.back, onPressed: () => context.canPop() ? context.pop() : context.go('/home')),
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
                      if (_error != null) ...[
                        OfflineNote(text: '${s.offlineCached}${_cachedAt == null ? '' : ' · ${s.savedAt(s.relative(_cachedAt!))}'}'),
                        const SizedBox(height: 12),
                      ],
                      if (justSent) ...[SosReceivedCard(result: delivery.result), const SizedBox(height: 12)],
                      _Header(c: c),
                      const SizedBox(height: 12),
                      _Progress(status: c.summary.status),
                      const SizedBox(height: 12),
                      _Actions(c: c, unread: _unread, onCancel: _cancel),
                      const SizedBox(height: 12),
                      _Details(c: c),
                      const SizedBox(height: 12),
                      SectionCard(
                        title: s.timeline,
                        icon: Icons.timeline_rounded,
                        child: _timeline.isEmpty ? Text(s.noTimeline, style: const TextStyle(color: Brand.muted)) : _Timeline(events: _timeline),
                      ),
                    ]),
                  ),
                ),
              ]),
            ),
    );
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.c});
  final CaseDetail c;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final sum = c.summary;
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(s.reference, style: const TextStyle(color: Brand.muted, fontSize: 12.5)),
          CopyableText(sum.referenceNumber ?? '—', style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w700, color: Brand.primary)),
          const SizedBox(height: 8),
          Wrap(spacing: 8, runSpacing: 8, children: [
            CaseStatusChip(status: sum.status, short: false),
            PriorityChip(priority: sum.priority),
            StatusChip(label: s.category(sum.category), color: Brand.ink, background: Brand.neutralTint),
          ]),
          const SizedBox(height: 12),
          InfoRow(icon: Icons.update_rounded, label: s.lastUpdated, value: Fmt.relativeAndAbsolute(sum.lastUpdatedAt, s)),
          InfoRow(icon: Icons.schedule_rounded, label: s.riyadhTime, value: Fmt.riyadh(sum.lastUpdatedAt, s)),
          InfoRow(icon: Icons.flag_rounded, label: s.reportedAt, value: Fmt.dateTime(sum.reportedAt, s)),
          if ((sum.patientDisplayName ?? '').isNotEmpty) InfoRow(icon: Icons.person_rounded, label: s.patient, value: sum.patientDisplayName),
          if (sum.countryName(s.ar).isNotEmpty)
            InfoRow(icon: Icons.place_rounded, label: s.country, value: '${sum.countryName(s.ar)}${sum.city == null ? '' : ' · ${sum.city}'}'),
          if (c.summary.status == 'Cancelled' && (c.cancellationReason ?? '').isNotEmpty) InfoRow(icon: Icons.cancel_rounded, label: s.cancelReason, value: c.cancellationReason),
          if ((c.resolutionSummary ?? '').isNotEmpty) InfoRow(icon: Icons.task_alt_rounded, label: s.resolution, value: c.resolutionSummary),
        ]),
      ),
    );
  }
}

class _Progress extends StatelessWidget {
  const _Progress({required this.status});
  final String status;

  static const steps = ['New', 'Acknowledged', 'Assigned', 'InProgress', 'Resolved', 'Closed'];

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    if (status == 'Cancelled') {
      return SectionCard(title: s.progress, child: StatusChip(label: s.caseStatus('Cancelled'), color: Brand.neutral, icon: Icons.block_rounded));
    }
    final current = steps.indexOf(status);
    return SectionCard(
      title: s.progress,
      icon: Icons.route_rounded,
      child: Semantics(
        label: '${s.progress}: ${s.caseStatus(status)}',
        child: ExcludeSemantics(
          child: Row(children: [
            for (var i = 0; i < steps.length; i++) ...[
              Expanded(
                child: Column(children: [
                  Container(
                    width: 26,
                    height: 26,
                    decoration: BoxDecoration(
                      shape: BoxShape.circle,
                      color: i <= current ? Brand.secondary : Brand.white,
                      border: Border.all(color: i <= current ? Brand.secondary : Brand.line, width: 2),
                    ),
                    child: i < current
                        ? const Icon(Icons.check_rounded, size: 16, color: Brand.white)
                        : (i == current ? const Icon(Icons.circle, size: 10, color: Brand.white) : null),
                  ),
                  const SizedBox(height: 6),
                  Text(s.caseStatusShort(steps[i]),
                      textAlign: TextAlign.center,
                      maxLines: 2,
                      style: TextStyle(fontSize: 11, color: i <= current ? Brand.ink : Brand.muted, fontWeight: i == current ? FontWeight.w700 : FontWeight.w400)),
                ]),
              ),
            ],
          ]),
        ),
      ),
    );
  }
}

class _Actions extends StatelessWidget {
  const _Actions({required this.c, required this.unread, required this.onCancel});
  final CaseDetail c;
  final int unread;
  final VoidCallback onCancel;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.read<AppState>();
    final active = c.summary.isActive;
    final number = c.localEmergencyNumber ?? app.countryByCode(c.summary.countryCode)?.emergencyNumber ?? '112';
    final readOnly = active && !c.can('message');
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      if (readOnly) ...[
        Container(
          padding: const EdgeInsets.all(12),
          decoration: BoxDecoration(color: Brand.infoTint, borderRadius: BorderRadius.circular(12)),
          child: Row(children: [
            const Icon(Icons.family_restroom_rounded, color: Brand.info),
            const SizedBox(width: 8),
            Expanded(child: Text(s.readOnlyFollower, style: const TextStyle(color: Brand.info))),
          ]),
        ),
        const SizedBox(height: 10),
      ],
      GridView.count(
        crossAxisCount: 4,
        shrinkWrap: true,
        physics: const NeverScrollableScrollPhysics(),
        mainAxisSpacing: 8,
        crossAxisSpacing: 8,
        childAspectRatio: 0.9,
        children: [
          ActionTile(icon: Icons.chat_rounded, label: s.chat, badge: unread > 0 ? '$unread' : null, onTap: () => context.push('/cases/${c.id}/chat')),
          ActionTile(icon: Icons.folder_rounded, label: s.documents, onTap: () => context.push('/cases/${c.id}/documents')),
          ActionTile(icon: Icons.flight_rounded, label: s.trackEvacuation, color: Brand.info, onTap: () => context.push('/cases/${c.id}/evacuation')),
          ActionTile(
            icon: Icons.account_balance_rounded,
            label: s.contactEmbassy,
            onTap: () => context.push(c.summary.countryCode == null ? '/embassies' : '/embassies?country=${c.summary.countryCode}'),
          ),
        ],
      ),
      if (active) ...[
        const SizedBox(height: 10),
        OutlinedButton.icon(
          style: OutlinedButton.styleFrom(foregroundColor: Brand.emergency, side: const BorderSide(color: Brand.emergency)),
          onPressed: () => showDemoCallDialog(context, number),
          icon: const Icon(Icons.phone_in_talk_rounded),
          label: Text(s.localEmergency(number)),
        ),
      ],
      if (c.can('cancel')) ...[
        const SizedBox(height: 8),
        TextButton.icon(
          style: TextButton.styleFrom(foregroundColor: Brand.emergencyDark),
          onPressed: onCancel,
          icon: const Icon(Icons.cancel_outlined),
          label: Text(s.cancelCase),
        ),
      ],
    ]);
  }
}

class _Details extends StatelessWidget {
  const _Details({required this.c});
  final CaseDetail c;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final sum = c.summary;
    final gop = c.gops.isEmpty ? null : c.gops.last;
    final hospitalName = c.hospital?.name(s.ar) ?? c.admission?.hospitalName ?? sum.hospitalName ?? c.reportedHospitalName;
    return SectionCard(
      title: s.caseTitle,
      icon: Icons.info_outline_rounded,
      child: Column(children: [
        InfoRow(icon: Icons.support_agent_rounded, label: s.assignedOfficer, value: sum.assignedOfficerName ?? s.notAssignedYet),
        InfoRow(
          icon: Icons.verified_user_rounded,
          label: s.insurer,
          value: [
            sum.insuranceCompanyName ?? (c.coverage == null ? null : pick(s.ar, c.coverage!.insurerNameAr, c.coverage!.insurerNameEn)),
            if (sum.referralStatus != 'NotReferred') s.referralStatus(sum.referralStatus),
          ].whereType<String>().where((x) => x.isNotEmpty).join(' · '),
        ),
        InfoRow(
          icon: Icons.shield_rounded,
          label: s.coverageDecision,
          value: [s.coverageVerification(sum.coverageStatus), if ((c.coverageDecisionReason ?? '').isNotEmpty) c.coverageDecisionReason!].join(' – '),
        ),
        InfoRow(
          icon: Icons.receipt_long_rounded,
          label: s.gopStatus,
          value: [
            s.gop(sum.gopStatus),
            if (gop?.reference != null) gop!.reference!,
            if (gop?.approvedAmount != null) Fmt.money(gop!.approvedAmount, gop.currency, s),
            if (gop?.validUntil != null) '${s.validTo} ${Fmt.date(gop!.validUntil, s)}',
          ].join(' · '),
        ),
        InfoRow(icon: Icons.healing_rounded, label: s.treatmentStatusLabel, value: s.treatment(sum.treatmentStatus)),
        InfoRow(
          icon: Icons.local_hospital_rounded,
          label: s.hospital,
          value: [
            hospitalName,
            if (c.hospital?.city != null) c.hospital!.city!,
            if (c.hospital?.phone != null) c.hospital!.phone!,
            if (c.admission?.ward != null) '${s.ward}: ${c.admission!.ward}',
            if (c.admission?.attendingPhysician != null) '${s.physician}: ${c.admission!.attendingPhysician}',
          ].whereType<String>().where((x) => x.isNotEmpty).join(' · '),
        ),
        InfoRow(icon: Icons.flight_rounded, label: s.evacuation, value: s.evacuationStatus(sum.evacuationStatus)),
        if ((c.embassyName ?? '').isNotEmpty) InfoRow(icon: Icons.account_balance_rounded, label: s.contactEmbassy, value: c.embassyName),
      ]),
    );
  }
}

class _Timeline extends StatelessWidget {
  const _Timeline({required this.events});
  final List<TimelineEvent> events;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Column(children: [
      for (var i = 0; i < events.length; i++)
        IntrinsicHeight(
          child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Column(children: [
              Container(
                width: 12,
                height: 12,
                margin: const EdgeInsets.only(top: 4),
                decoration: BoxDecoration(color: i == 0 ? Brand.secondary : Brand.line, shape: BoxShape.circle),
              ),
              if (i < events.length - 1) Expanded(child: Container(width: 2, color: Brand.line)),
            ]),
            const SizedBox(width: 12),
            Expanded(
              child: Padding(
                padding: const EdgeInsets.only(bottom: 14),
                child: MergeSemantics(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(pick(s.ar, events[i].titleAr, events[i].titleEn), style: const TextStyle(fontWeight: FontWeight.w600)),
                    if (pick(s.ar, events[i].descriptionAr, events[i].descriptionEn).isNotEmpty)
                      Text(pick(s.ar, events[i].descriptionAr, events[i].descriptionEn), style: const TextStyle(color: Brand.muted)),
                    Text(
                      '${Fmt.dateTime(events[i].occurredAt, s)}${events[i].actorName == null ? '' : ' · ${events[i].actorName}'}',
                      style: const TextStyle(color: Brand.muted, fontSize: 12),
                    ),
                  ]),
                ),
              ),
            ),
          ]),
        ),
    ]);
  }
}
