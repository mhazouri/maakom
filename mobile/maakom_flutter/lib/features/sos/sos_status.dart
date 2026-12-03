import 'dart:async';

import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/sos/sos_queue.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Visual delivery state of one locally-saved SOS request. The wording deliberately distinguishes
/// "saved on this device" from "received by the operations centre".
class SosItemTile extends StatefulWidget {
  const SosItemTile({super.key, required this.item, this.onRetry, this.onCancel});
  final PendingSos item;
  final VoidCallback? onRetry;
  final VoidCallback? onCancel;

  @override
  State<SosItemTile> createState() => _SosItemTileState();
}

class _SosItemTileState extends State<SosItemTile> {
  Timer? _tick;

  @override
  void initState() {
    super.initState();
    _tick = Timer.periodic(const Duration(seconds: 1), (_) {
      if (mounted && widget.item.state == SosItemState.failed) setState(() {});
    });
  }

  @override
  void dispose() {
    _tick?.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final item = widget.item;
    final (Color color, Color tint, IconData icon, String title, String body) = switch (item.state) {
      SosItemState.pending => (Brand.warningText, Brand.warningTint, Icons.save_rounded, s.sosPendingTitle, s.sosPendingBody),
      SosItemState.sending => (Brand.info, Brand.infoTint, Icons.cloud_upload_rounded, s.sosSendingTitle, s.sosSendingBody),
      SosItemState.failed => (
          Brand.emergencyDark,
          Brand.emergencyTint,
          Icons.sync_problem_rounded,
          s.sosFailedTitle,
          '${s.sosFailedBody(item.attempts, _nextIn(s, item.nextAttemptAt))} ${s.sosPendingBody}'
        ),
      SosItemState.rejected => (Brand.emergencyDark, Brand.emergencyTint, Icons.report_rounded, s.sosRejectedTitle, item.lastError ?? ''),
    };
    final category = item.payload['category']?.toString() ?? 'Other';
    return Semantics(
      container: true,
      liveRegion: true,
      label: '$title. $body',
      child: Container(
        key: ValueKey('sos-item-${item.state.name}'),
        padding: const EdgeInsets.all(14),
        decoration: BoxDecoration(color: tint, borderRadius: BorderRadius.circular(16), border: Border.all(color: color.withValues(alpha: 0.35))),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [
            if (item.state == SosItemState.sending)
              SizedBox(width: 22, height: 22, child: CircularProgressIndicator(strokeWidth: 2.4, color: color))
            else
              Icon(icon, color: color),
            const SizedBox(width: 10),
            Expanded(child: Text(title, style: TextStyle(color: color, fontWeight: FontWeight.w700, fontSize: 16))),
          ]),
          const SizedBox(height: 6),
          ExcludeSemantics(child: Text(body, style: TextStyle(color: color, height: 1.4))),
          const SizedBox(height: 6),
          ExcludeSemantics(
            child: Text('${s.category(category)} · ${Fmt.dateTime(item.createdAt, s)}', style: const TextStyle(color: Brand.muted, fontSize: 12.5)),
          ),
          if (item.state != SosItemState.sending && (widget.onRetry != null || widget.onCancel != null)) ...[
            const SizedBox(height: 10),
            Wrap(spacing: 8, runSpacing: 8, children: [
              if (widget.onRetry != null)
                FilledButton.icon(
                  style: FilledButton.styleFrom(backgroundColor: Brand.emergency, minimumSize: const Size(48, 48)),
                  onPressed: widget.onRetry,
                  icon: const Icon(Icons.send_rounded, size: 18),
                  label: Text(s.sendNow),
                ),
              if (widget.onCancel != null)
                OutlinedButton.icon(
                  style: OutlinedButton.styleFrom(minimumSize: const Size(48, 48)),
                  onPressed: widget.onCancel,
                  icon: const Icon(Icons.close_rounded, size: 18),
                  label: Text(s.cancelRequest),
                ),
            ]),
          ],
        ]),
      ),
    );
  }

  String _nextIn(S s, DateTime? next) {
    if (next == null) return s.t('soon', 'قريباً');
    final secs = next.difference(DateTime.now()).inSeconds;
    if (secs <= 0) return s.t('now', 'الآن');
    return s.t('in $secs s', 'خلال $secs ث');
  }
}

/// Server acknowledgement – shown only after the API returned a reference.
class SosReceivedCard extends StatelessWidget {
  const SosReceivedCard({super.key, required this.result, this.onOpen});
  final SosResult result;
  final VoidCallback? onOpen;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final guidance = s.ar ? result.guidanceAr : result.guidanceEn;
    return Semantics(
      container: true,
      liveRegion: true,
      child: Container(
        key: const ValueKey('sos-received'),
        padding: const EdgeInsets.all(16),
        decoration: BoxDecoration(color: Brand.primaryTint, borderRadius: BorderRadius.circular(16), border: Border.all(color: Brand.secondary.withValues(alpha: 0.4))),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [
            const Icon(Icons.verified_rounded, color: Brand.secondary, size: 28),
            const SizedBox(width: 10),
            Expanded(child: Text(s.sosReceivedTitle, style: const TextStyle(color: Brand.primary, fontWeight: FontWeight.w700, fontSize: 17))),
          ]),
          const SizedBox(height: 8),
          CopyableText(s.sosReference(result.referenceNumber ?? '—'), style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700, color: Brand.primary)),
          if (result.wasDuplicateSubmission) Text(s.duplicateSubmission, style: const TextStyle(color: Brand.muted)),
          if (guidance != null && guidance.isNotEmpty) ...[
            const SizedBox(height: 8),
            Text(guidance, style: const TextStyle(height: 1.5)),
          ],
          if (onOpen != null) ...[
            const SizedBox(height: 12),
            FilledButton.icon(onPressed: onOpen, icon: const Icon(Icons.open_in_new_rounded), label: Text(s.openCase)),
          ],
        ]),
      ),
    );
  }
}

/// All locally-saved, not-yet-acknowledged requests with their actions.
class SosQueuePanel extends StatelessWidget {
  const SosQueuePanel({super.key});

  @override
  Widget build(BuildContext context) {
    final queue = context.watch<SosQueue>();
    final items = queue.items;
    if (items.isEmpty) return const SizedBox.shrink();
    return Column(children: [
      for (final item in items)
        Padding(
          padding: const EdgeInsets.only(bottom: 10),
          child: SosItemTile(
            item: item,
            onRetry: () => queue.retry(item.clientRequestId),
            onCancel: () => cancelLocalSos(context, queue, item),
          ),
        ),
    ]);
  }
}

Future<void> cancelLocalSos(BuildContext context, SosQueue queue, PendingSos item) async {
  final s = S.of(context);
  final ok = await confirmDialog(context, title: s.cancelRequest, body: s.cancelLocalConfirm, destructive: true, confirmLabel: s.cancelRequest);
  if (!ok || !context.mounted) return;
  final outcome = await queue.cancel(item.clientRequestId);
  if (!context.mounted) return;
  showSnack(context, outcome == SosCancelOutcome.inFlight ? s.cancelInFlight : s.localRequestRemoved);
}
