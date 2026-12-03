import 'dart:async';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Full-screen "Are you OK?" alert for a (simulated) crash event, with a countdown to the confirmation deadline.
class CrashAlertScreen extends StatefulWidget {
  const CrashAlertScreen({super.key, required this.eventId});
  final String eventId;

  @override
  State<CrashAlertScreen> createState() => _CrashAlertScreenState();
}

class _CrashAlertScreenState extends State<CrashAlertScreen> {
  CrashEvent? _event;
  Object? _error;
  Timer? _timer;
  bool _busy = false;
  String? _outcome;

  @override
  void initState() {
    super.initState();
    _load();
    _timer = Timer.periodic(const Duration(seconds: 1), (_) {
      if (!mounted) return;
      setState(() {});
      if (_remaining == 0 && _outcome == null && !_busy) _onDeadline();
    });
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  Future<void> _load() async {
    try {
      final e = await context.read<AppState>().api.crashEvent(widget.eventId);
      if (mounted) setState(() => _event = e);
    } catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  int get _remaining {
    final d = _event?.confirmationDeadline;
    if (d == null) return 0;
    final r = d.difference(DateTime.now()).inSeconds;
    return r < 0 ? 0 : r;
  }

  bool _deadlineHandled = false;
  Future<void> _onDeadline() async {
    if (_deadlineHandled || _event == null) return;
    _deadlineHandled = true;
    final s = S.of(context);
    setState(() => _outcome = s.crashDeadlinePassed);
    await Future<void>.delayed(const Duration(seconds: 3));
    await _load();
  }

  Future<void> _confirm() async {
    final s = S.of(context);
    final app = context.read<AppState>();
    setState(() => _busy = true);
    try {
      final loc = await app.location.capture(preference: app.locationPreference, timeout: const Duration(seconds: 6));
      final e = await app.api.confirmCrash(widget.eventId, description: null, lat: loc.fix?.latitude, lng: loc.fix?.longitude);
      if (!mounted) return;
      setState(() {
        _event = e;
        _outcome = s.crashConfirmed;
      });
      unawaited(app.refreshActiveCase());
      if (e.caseId != null) context.pushReplacement('/cases/${e.caseId}');
    } catch (e) {
      if (mounted) showSnack(context, errorText(context, e), error: true);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _cancel() async {
    final s = S.of(context);
    setState(() => _busy = true);
    try {
      final e = await context.read<AppState>().api.cancelCrash(widget.eventId);
      if (!mounted) return;
      setState(() {
        _event = e;
        _outcome = s.crashCancelled;
      });
      await Future<void>.delayed(const Duration(milliseconds: 1500));
      if (mounted) context.canPop() ? context.pop() : context.go('/home');
    } catch (e) {
      if (mounted) showSnack(context, errorText(context, e), error: true);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final e = _event;
    final total = e?.confirmationDeadline != null && e?.detectedAt != null ? e!.confirmationDeadline!.difference(e.detectedAt!).inSeconds : 60;
    final remaining = _remaining;
    final pending = e != null && (e.status == null || e.status == 'PendingConfirmation') && remaining > 0 && _outcome == null;
    return Scaffold(
      backgroundColor: Brand.emergencyDark,
      body: SafeArea(
        child: Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 520),
            child: e == null
                ? (_error != null
                    ? Theme(data: Theme.of(context), child: Card(margin: const EdgeInsets.all(24), child: StateView.error(_error!, onRetry: _load)))
                    : const CircularProgressIndicator(color: Brand.white))
                : ListView(padding: const EdgeInsets.all(24), shrinkWrap: true, children: [
                    const Icon(Icons.car_crash_rounded, color: Brand.white, size: 64),
                    const SizedBox(height: 12),
                    Semantics(
                      header: true,
                      liveRegion: true,
                      child: Text(s.crashAlertTitle, textAlign: TextAlign.center, style: const TextStyle(color: Brand.white, fontSize: 22, fontWeight: FontWeight.w700)),
                    ),
                    const SizedBox(height: 4),
                    Text(s.areYouOk, textAlign: TextAlign.center, style: const TextStyle(color: Brand.white, fontSize: 34, fontWeight: FontWeight.w700)),
                    const SizedBox(height: 20),
                    Center(
                      child: SizedBox(
                        width: 140,
                        height: 140,
                        child: Stack(alignment: Alignment.center, children: [
                          SizedBox(
                            width: 140,
                            height: 140,
                            child: CircularProgressIndicator(
                              value: total <= 0 ? 0 : remaining / total,
                              strokeWidth: 8,
                              color: Brand.white,
                              backgroundColor: Brand.white.withValues(alpha: 0.2),
                            ),
                          ),
                          Semantics(
                            label: '$remaining',
                            child: Text('$remaining', style: const TextStyle(color: Brand.white, fontSize: 44, fontWeight: FontWeight.w700)),
                          ),
                        ]),
                      ),
                    ),
                    const SizedBox(height: 16),
                    if (_outcome != null)
                      Text(_outcome!, textAlign: TextAlign.center, style: const TextStyle(color: Brand.white, fontSize: 16, fontWeight: FontWeight.w600))
                    else
                      Text(s.crashCountdown(remaining), textAlign: TextAlign.center, style: TextStyle(color: Brand.white.withValues(alpha: 0.9))),
                    if (e.isSimulated) ...[
                      const SizedBox(height: 8),
                      Text(s.crashSimulated, textAlign: TextAlign.center, style: TextStyle(color: Brand.white.withValues(alpha: 0.75), fontSize: 12.5)),
                    ],
                    const SizedBox(height: 24),
                    SizedBox(
                      height: 64,
                      child: FilledButton.icon(
                        style: FilledButton.styleFrom(backgroundColor: Brand.white, foregroundColor: Brand.emergencyDark, textStyle: const TextStyle(fontSize: 20, fontWeight: FontWeight.w700)),
                        onPressed: _busy || !pending ? null : _confirm,
                        icon: const Icon(Icons.sos_rounded, size: 28),
                        label: Text(s.needHelp),
                      ),
                    ),
                    const SizedBox(height: 12),
                    SizedBox(
                      height: 56,
                      child: OutlinedButton.icon(
                        style: OutlinedButton.styleFrom(foregroundColor: Brand.white, side: const BorderSide(color: Brand.white, width: 1.5)),
                        onPressed: _busy || !pending ? null : _cancel,
                        icon: const Icon(Icons.check_circle_outline_rounded),
                        label: Text(s.imOk),
                      ),
                    ),
                    if (!pending && e.caseId != null) ...[
                      const SizedBox(height: 12),
                      TextButton(
                        style: TextButton.styleFrom(foregroundColor: Brand.white),
                        onPressed: () => context.pushReplacement('/cases/${e.caseId}'),
                        child: Text('${s.openCase} ${e.caseReference ?? ''}'),
                      ),
                    ],
                    if (!pending)
                      TextButton(
                        style: TextButton.styleFrom(foregroundColor: Brand.white),
                        onPressed: () => context.canPop() ? context.pop() : context.go('/home'),
                        child: Text(s.close),
                      ),
                  ]),
          ),
        ),
      ),
    );
  }
}
