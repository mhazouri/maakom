import 'package:flutter/material.dart';

import '../../core/models/models.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

Color caseStatusColor(String status) => switch (status) {
      'New' => Brand.warningText,
      'Acknowledged' => Brand.info,
      'Assigned' || 'InProgress' => Brand.secondary,
      'Resolved' => const Color(0xFF1E7A4F),
      _ => Brand.neutral,
    };

Color priorityColor(String p) => switch (p) {
      'Critical' => Brand.emergency,
      'High' => const Color(0xFFB4541A),
      'Medium' => Brand.warningText,
      _ => Brand.neutral,
    };

class CaseStatusChip extends StatelessWidget {
  const CaseStatusChip({super.key, required this.status, this.short = true});
  final String status;
  final bool short;
  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return StatusChip(label: short ? s.caseStatusShort(status) : s.caseStatus(status), color: caseStatusColor(status));
  }
}

class PriorityChip extends StatelessWidget {
  const PriorityChip({super.key, required this.priority});
  final String priority;
  @override
  Widget build(BuildContext context) =>
      StatusChip(label: S.of(context).priorityLabel(priority), color: priorityColor(priority), icon: priority == 'Critical' ? Icons.priority_high_rounded : null);
}

class ActiveCaseCard extends StatelessWidget {
  const ActiveCaseCard({super.key, required this.summary, required this.onTap});
  final CaseSummary summary;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Card(
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(18), side: const BorderSide(color: Brand.emergency, width: 1.4)),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Row(children: [
              const Icon(Icons.emergency_rounded, color: Brand.emergency),
              const SizedBox(width: 8),
              Expanded(child: Text(s.activeCase, style: Theme.of(context).textTheme.titleMedium)),
              PriorityChip(priority: summary.priority),
            ]),
            const SizedBox(height: 10),
            Text(summary.referenceNumber ?? '—', textDirection: TextDirection.ltr, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700, color: Brand.primary)),
            const SizedBox(height: 6),
            Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
              CaseStatusChip(status: summary.status, short: false),
              Text(s.category(summary.category), style: const TextStyle(color: Brand.muted)),
            ]),
            const SizedBox(height: 8),
            Row(children: [
              const Icon(Icons.update_rounded, size: 16, color: Brand.muted),
              const SizedBox(width: 4),
              Expanded(child: Text(s.lastUpdate(s.relative(summary.lastUpdatedAt ?? summary.reportedAt ?? DateTime.now())), style: const TextStyle(color: Brand.muted, fontSize: 13))),
              Text(s.openCase, style: const TextStyle(color: Brand.primary, fontWeight: FontWeight.w600)),
              const Icon(Icons.chevron_right_rounded, color: Brand.primary),
            ]),
          ]),
        ),
      ),
    );
  }
}

class CaseListTile extends StatelessWidget {
  const CaseListTile({super.key, required this.summary, required this.onTap, this.isFamily = false});
  final CaseSummary summary;
  final VoidCallback onTap;
  final bool isFamily;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Card(
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(14),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Row(children: [
              Expanded(
                child: Text(summary.referenceNumber ?? '—',
                    textDirection: TextDirection.ltr, textAlign: s.ar ? TextAlign.right : TextAlign.left, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
              ),
              CaseStatusChip(status: summary.status),
            ]),
            const SizedBox(height: 6),
            Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
              PriorityChip(priority: summary.priority),
              Text(s.category(summary.category)),
              if (summary.countryName(s.ar).isNotEmpty) Text('· ${summary.countryName(s.ar)}${summary.city == null ? '' : ', ${summary.city}'}', style: const TextStyle(color: Brand.muted)),
              if (isFamily) StatusChip(label: '${s.familyCase}: ${summary.patientDisplayName ?? ''}', color: Brand.info, icon: Icons.family_restroom_rounded),
            ]),
            const SizedBox(height: 6),
            Text('${s.reportedAt}: ${Fmt.dateTime(summary.reportedAt, s)}', style: const TextStyle(color: Brand.muted, fontSize: 12.5)),
          ]),
        ),
      ),
    );
  }
}
