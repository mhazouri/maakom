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

class NotificationsScreen extends StatefulWidget {
  const NotificationsScreen({super.key});

  @override
  State<NotificationsScreen> createState() => _NotificationsScreenState();
}

class _NotificationsScreenState extends State<NotificationsScreen> {
  late Future<NotificationList> _future = _load();
  StreamSubscription<RealtimeEvent>? _sub;

  @override
  void initState() {
    super.initState();
    _sub = context.read<AppState>().realtime.stream.listen((e) {
      if (e.name == 'notification' || e.name == 'resynced') _refresh();
    });
  }

  @override
  void dispose() {
    _sub?.cancel();
    super.dispose();
  }

  Future<NotificationList> _load() => context.read<AppState>().api.notifications(max: 100);

  Future<void> _refresh() async {
    if (!mounted) return;
    setState(() => _future = _load());
    await _future;
    if (mounted) await context.read<AppState>().refreshUnread();
  }

  Future<void> _open(NotificationItem n) async {
    final app = context.read<AppState>();
    if (!n.isRead) {
      try {
        await app.api.markNotificationRead(n.id);
      } catch (_) {}
      unawaited(_refresh());
    }
    if (!mounted) return;
    if (n.caseId != null) unawaited(context.push('/cases/${n.caseId}'));
  }

  Future<void> _markAll() async {
    try {
      await context.read<AppState>().api.markAllNotificationsRead();
      await _refresh();
    } catch (e) {
      if (mounted) showSnack(context, errorText(context, e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(s.notificationsTitle), actions: [
        IconButton(onPressed: _markAll, tooltip: s.markAllRead, icon: const Icon(Icons.done_all_rounded)),
      ]),
      body: RefreshIndicator(
        onRefresh: _refresh,
        child: FutureBuilder<NotificationList>(
          future: _future,
          builder: (context, snap) {
            if (snap.connectionState != ConnectionState.done && !snap.hasData) return ListView(children: [StateView.loading()]);
            if (snap.hasError) return ListView(children: [StateView.error(snap.error!, onRetry: _refresh)]);
            final items = snap.data!.items;
            if (items.isEmpty) return ListView(children: [StateView.empty(s.noNotifications, icon: Icons.notifications_off_outlined)]);
            return ListView.separated(
              padding: const EdgeInsets.all(16),
              itemCount: items.length,
              separatorBuilder: (_, _) => const SizedBox(height: 8),
              itemBuilder: (context, i) {
                final n = items[i];
                final critical = n.severity == 'Critical' || n.severity == 'Error' || n.severity == 'Warning';
                return Card(
                  shape: RoundedRectangleBorder(
                    borderRadius: BorderRadius.circular(16),
                    side: BorderSide(color: n.isRead ? Brand.line : Brand.primary.withValues(alpha: 0.5)),
                  ),
                  color: n.isRead ? Brand.white : Brand.primaryTint.withValues(alpha: 0.5),
                  child: ListTile(
                    minVerticalPadding: 12,
                    onTap: () => _open(n),
                    leading: Icon(critical ? Icons.priority_high_rounded : Icons.notifications_rounded, color: critical ? Brand.emergency : Brand.primary),
                    title: Text(pick(s.ar, n.titleAr, n.titleEn), style: TextStyle(fontWeight: n.isRead ? FontWeight.w500 : FontWeight.w700)),
                    subtitle: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      if (pick(s.ar, n.bodyAr, n.bodyEn).isNotEmpty) Text(pick(s.ar, n.bodyAr, n.bodyEn)),
                      const SizedBox(height: 2),
                      Text(
                        '${n.creationTime == null ? '' : s.relative(n.creationTime!)} · ${Fmt.dateTime(n.creationTime, s)}${n.caseReference == null ? '' : ' · ${n.caseReference}'}',
                        style: const TextStyle(fontSize: 12, color: Brand.muted),
                      ),
                    ]),
                    trailing: n.isRead ? null : Semantics(label: s.unread, child: Container(width: 10, height: 10, decoration: const BoxDecoration(color: Brand.emergency, shape: BoxShape.circle))),
                  ),
                );
              },
            );
          },
        ),
      ),
    );
  }
}
