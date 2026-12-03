import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:signalr_netcore/signalr_client.dart';

enum RealtimeStatus { disconnected, connecting, connected, reconnecting }

/// A server push. Payloads carry identifiers only – data is always re-read through the authorised API.
class RealtimeEvent {
  RealtimeEvent(this.name, this.data);

  /// `caseChanged`, `messagePosted`, `messageStatus`, `notification`, `crashDetected`, `coverageChanged`,
  /// or the synthetic `resynced` after a (re)connection.
  final String name;
  final Map<String, dynamic> data;

  String? get caseId => data['caseId']?.toString();
}

/// SignalR connection to `/signalr-hubs/case` with automatic reconnect plus a manual restart loop.
class RealtimeService {
  RealtimeService({required this.apiBaseUrl, required this.accessCredential});

  final String apiBaseUrl;
  final Future<String?> Function() accessCredential;

  static const events = ['caseChanged', 'messagePosted', 'messageStatus', 'notification', 'crashDetected', 'coverageChanged'];

  final StreamController<RealtimeEvent> _events = StreamController<RealtimeEvent>.broadcast();
  final ValueNotifier<RealtimeStatus> status = ValueNotifier(RealtimeStatus.disconnected);
  HubConnection? _hub;
  Timer? _restart;
  bool _wanted = false;
  int _failures = 0;

  Stream<RealtimeEvent> get stream => _events.stream;

  Future<void> start() async {
    _wanted = true;
    if (_hub != null && (_hub!.state == HubConnectionState.Connected || _hub!.state == HubConnectionState.Connecting)) return;
    _restart?.cancel();
    status.value = RealtimeStatus.connecting;
    final hub = HubConnectionBuilder()
        .withUrl(
          '$apiBaseUrl/signalr-hubs/case',
          options: HttpConnectionOptions(
            transport: HttpTransportType.WebSockets,
            skipNegotiation: true,
            accessTokenFactory: () async => (await accessCredential()) ?? '',
            requestTimeout: 20000,
          ),
        )
        .withAutomaticReconnect(retryDelays: [0, 2000, 5000, 10000, 20000, 30000])
        .build();
    hub.serverTimeoutInMilliseconds = 60000;
    hub.keepAliveIntervalInMilliseconds = 15000;
    for (final name in events) {
      hub.on(name, (args) => _emit(name, args));
    }
    hub.onreconnecting(({error}) => status.value = RealtimeStatus.reconnecting);
    hub.onreconnected(({connectionId}) {
      status.value = RealtimeStatus.connected;
      _events.add(RealtimeEvent('resynced', const {}));
    });
    hub.onclose(({error}) {
      status.value = RealtimeStatus.disconnected;
      _scheduleRestart();
    });
    _hub = hub;
    try {
      await hub.start();
      _failures = 0;
      status.value = RealtimeStatus.connected;
      _events.add(RealtimeEvent('resynced', const {}));
    } catch (e) {
      debugPrint('Realtime start failed: $e');
      status.value = RealtimeStatus.disconnected;
      _hub = null;
      _scheduleRestart();
    }
  }

  void _emit(String name, List<Object?>? args) {
    final first = (args != null && args.isNotEmpty) ? args.first : null;
    final data = first is Map ? Map<String, dynamic>.from(first) : <String, dynamic>{};
    _events.add(RealtimeEvent(name, data));
  }

  void _scheduleRestart() {
    if (!_wanted) return;
    _restart?.cancel();
    _failures++;
    final seconds = [2, 5, 10, 20, 30][_failures.clamp(1, 5) - 1];
    _restart = Timer(Duration(seconds: seconds), () {
      _hub = null;
      start();
    });
  }

  /// Ensure a live connection (app resume / connectivity regain).
  Future<void> ensureConnected() async {
    if (!_wanted) return;
    if (_hub == null || _hub!.state == HubConnectionState.Disconnected) {
      _failures = 0;
      _hub = null;
      await start();
    }
  }

  Future<void> joinCase(String caseId) async {
    try {
      if (_hub?.state == HubConnectionState.Connected) await _hub!.invoke('JoinCase', args: [caseId]);
    } catch (_) {}
  }

  Future<void> stop() async {
    _wanted = false;
    _restart?.cancel();
    final hub = _hub;
    _hub = null;
    status.value = RealtimeStatus.disconnected;
    try {
      await hub?.stop();
    } catch (_) {}
  }
}
