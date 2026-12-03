import 'dart:async';
import 'dart:convert';
import 'dart:math';

import 'package:flutter/foundation.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:uuid/uuid.dart';

import '../http/api_exception.dart';
import '../models/models.dart';

/// Local delivery state of an SOS request that the server has NOT acknowledged yet.
enum SosItemState {
  /// Saved on this device; no attempt in progress.
  pending,

  /// A request to the operations centre is in flight.
  sending,

  /// The last attempt failed for a transient reason; it will be retried automatically.
  failed,

  /// The server refused the request (validation/authorisation). Needs the citizen's attention.
  rejected,
}

class PendingSos {
  PendingSos({
    required this.clientRequestId,
    required this.payload,
    required this.createdAt,
    this.state = SosItemState.pending,
    this.attempts = 0,
    this.lastAttemptAt,
    this.nextAttemptAt,
    this.lastError,
  });

  /// Idempotency key sent as `clientRequestId` on every attempt.
  final String clientRequestId;
  final Json payload;
  final DateTime createdAt;
  final SosItemState state;
  final int attempts;
  final DateTime? lastAttemptAt;
  final DateTime? nextAttemptAt;
  final String? lastError;

  PendingSos copyWith({SosItemState? state, int? attempts, DateTime? lastAttemptAt, DateTime? nextAttemptAt, bool clearNext = false, String? lastError}) => PendingSos(
        clientRequestId: clientRequestId,
        payload: payload,
        createdAt: createdAt,
        state: state ?? this.state,
        attempts: attempts ?? this.attempts,
        lastAttemptAt: lastAttemptAt ?? this.lastAttemptAt,
        nextAttemptAt: clearNext ? null : (nextAttemptAt ?? this.nextAttemptAt),
        lastError: lastError ?? this.lastError,
      );

  Json toJson() => {
        'clientRequestId': clientRequestId,
        'payload': payload,
        'createdAt': createdAt.toUtc().toIso8601String(),
        'state': state.name,
        'attempts': attempts,
        'lastAttemptAt': lastAttemptAt?.toUtc().toIso8601String(),
        'nextAttemptAt': nextAttemptAt?.toUtc().toIso8601String(),
        'lastError': lastError,
      };

  static PendingSos fromJson(Json j) => PendingSos(
        clientRequestId: j['clientRequestId'] as String,
        payload: Map<String, dynamic>.from(j['payload'] as Map),
        createdAt: DateTime.parse(j['createdAt'] as String),
        state: SosItemState.values.firstWhere((s) => s.name == j['state'], orElse: () => SosItemState.pending),
        attempts: (j['attempts'] as num?)?.toInt() ?? 0,
        lastAttemptAt: parseDate(j['lastAttemptAt']),
        nextAttemptAt: parseDate(j['nextAttemptAt']),
        lastError: j['lastError'] as String?,
      );
}

/// Durable storage of not-yet-acknowledged SOS requests.
abstract class SosStore {
  Future<List<PendingSos>> load();
  Future<void> save(List<PendingSos> items);
}

class PrefsSosStore implements SosStore {
  PrefsSosStore(this.prefs);
  final SharedPreferences prefs;
  static const key = 'maakom.sos.queue.v1';

  @override
  Future<List<PendingSos>> load() async {
    final raw = prefs.getString(key);
    if (raw == null || raw.isEmpty) return [];
    try {
      return (jsonDecode(raw) as List).map((e) => PendingSos.fromJson(Map<String, dynamic>.from(e as Map))).toList();
    } catch (_) {
      return [];
    }
  }

  @override
  Future<void> save(List<PendingSos> items) async {
    final ok = await prefs.setString(key, jsonEncode(items.map((e) => e.toJson()).toList()));
    if (!ok) throw StateError('Could not persist the SOS request on this device.');
  }
}

class MemorySosStore implements SosStore {
  List<Json> snapshot = [];
  int saves = 0;

  @override
  Future<List<PendingSos>> load() async => snapshot.map(PendingSos.fromJson).toList();

  @override
  Future<void> save(List<PendingSos> items) async {
    saves++;
    snapshot = items.map((e) => jsonDecode(jsonEncode(e.toJson())) as Json).toList();
  }
}

/// Server acknowledgement of a queued SOS (emitted exactly once per `clientRequestId`).
class SosDelivery {
  SosDelivery(this.request, this.result, this.deliveredAt);
  final PendingSos request;
  final SosResult result;
  final DateTime deliveredAt;
}

enum SosCancelOutcome { removed, inFlight, notFound }

typedef SosSender = Future<SosResult> Function(Json payload);

/// Offline-first SOS outbox.
///
/// Guarantees:
/// * a request is written to durable storage **before** the first network attempt;
/// * every attempt (automatic backoff, connectivity regain, app resume, app restart, manual retry) reuses the same
///   `clientRequestId`, so the server deduplicates (`wasDuplicateSubmission`);
/// * an item is never sent concurrently, and completion is reported exactly once;
/// * an item leaves storage only after the server has acknowledged it, or when the citizen cancels it locally.
class SosQueue extends ChangeNotifier {
  SosQueue({
    required SosStore store,
    required SosSender send,
    DateTime Function()? clock,
    Duration Function(int attempts)? backoff,
    String Function()? idFactory,
    this.autoRetry = true,
  })  : _store = store,
        _send = send,
        _clock = clock ?? DateTime.now,
        _backoff = backoff ?? defaultBackoff,
        _idFactory = idFactory ?? (() => const Uuid().v4());

  final SosStore _store;
  final SosSender _send;
  final DateTime Function() _clock;
  final Duration Function(int attempts) _backoff;
  final String Function() _idFactory;
  final bool autoRetry;

  final List<PendingSos> _items = [];
  final Set<String> _inFlight = {};
  final Set<String> _completed = {};
  final Set<String> _cancelRequested = {};
  final StreamController<SosDelivery> _deliveries = StreamController<SosDelivery>.broadcast();
  Future<void>? _running;
  bool _rerun = false;
  bool _rerunForce = false;
  Timer? _timer;
  bool _disposed = false;

  SosDelivery? lastDelivery;

  /// 2 s, 4 s, 8 s, 16 s, 32 s, then every 60 s.
  static Duration defaultBackoff(int attempts) => Duration(seconds: min(60, 2 * pow(2, max(0, attempts - 1)).toInt()));

  List<PendingSos> get items => List.unmodifiable(_items);
  bool get hasPending => _items.isNotEmpty;
  Stream<SosDelivery> get deliveries => _deliveries.stream;
  bool isInFlight(String id) => _inFlight.contains(id);
  PendingSos? find(String id) => _items.where((i) => i.clientRequestId == id).firstOrNull;

  /// Loads requests left over from a previous run and resumes delivery.
  Future<void> init() async {
    final loaded = await _store.load();
    _items
      ..clear()
      ..addAll(loaded.map((e) => e.state == SosItemState.sending ? e.copyWith(state: SosItemState.pending) : e));
    _notify();
    if (_items.isNotEmpty) unawaited(processNow(force: true));
  }

  /// Persists the request on the device first, then starts delivering it. Returns once it is safely stored.
  Future<PendingSos> enqueue(Json payload) async {
    final id = (payload['clientRequestId'] as String?)?.trim().isNotEmpty == true ? payload['clientRequestId'] as String : _idFactory();
    final item = PendingSos(clientRequestId: id, payload: {...payload, 'clientRequestId': id}, createdAt: _clock());
    _items.add(item);
    try {
      await _persist();
    } catch (e) {
      _items.remove(item);
      _notify();
      rethrow;
    }
    _notify();
    unawaited(processNow(force: true));
    return item;
  }

  /// Attempts delivery of due items. `force` ignores backoff (connectivity regain, resume, manual retry).
  Future<void> processNow({bool force = false}) {
    if (_running != null) {
      _rerun = true;
      _rerunForce = _rerunForce || force;
      return _running!;
    }
    final run = _run(force);
    _running = run.whenComplete(() {
      _running = null;
      if (_rerun && !_disposed) {
        final f = _rerunForce;
        _rerun = false;
        _rerunForce = false;
        unawaited(processNow(force: f));
      }
    });
    return _running!;
  }

  /// Waits until no delivery run is in progress (tests and orderly shutdown).
  Future<void> drain() async {
    while (_running != null) {
      await _running;
    }
  }

  /// Manual retry (also for requests the server rejected).
  Future<void> retry(String id) async {
    final item = find(id);
    if (item == null || _inFlight.contains(id)) return;
    _replace(item.copyWith(state: SosItemState.pending, clearNext: true));
    await _persist();
    _notify();
    await processNow(force: true);
  }

  /// Cancels a request that the operations centre has not received yet. A request whose attempt is in flight
  /// cannot be withdrawn locally: if the server receives it, the citizen cancels the case itself.
  Future<SosCancelOutcome> cancel(String id) async {
    final item = find(id);
    if (item == null) return SosCancelOutcome.notFound;
    if (_inFlight.contains(id)) {
      _cancelRequested.add(id);
      return SosCancelOutcome.inFlight;
    }
    _items.removeWhere((i) => i.clientRequestId == id);
    await _persist();
    _notify();
    return SosCancelOutcome.removed;
  }

  /// Removes every local request (used on sign-out so requests are never sent under another account).
  Future<void> clearAll() async {
    _items.removeWhere((i) => !_inFlight.contains(i.clientRequestId));
    _cancelRequested.addAll(_inFlight);
    lastDelivery = null;
    await _persistQuietly();
    _notify();
  }

  Future<void> _run(bool force) async {
    final now = _clock();
    final due = _items
        .where((i) =>
            !_inFlight.contains(i.clientRequestId) &&
            i.state != SosItemState.rejected &&
            (force || i.nextAttemptAt == null || !i.nextAttemptAt!.isAfter(now)))
        .toList();
    for (final item in due) {
      if (_disposed) return;
      await _attempt(item);
    }
    _schedule();
  }

  Future<void> _attempt(PendingSos snapshot) async {
    final id = snapshot.clientRequestId;
    final item = find(id); // may have been cancelled or changed since the run started
    if (item == null || item.state == SosItemState.rejected || _completed.contains(id) || _inFlight.contains(id)) return;
    _inFlight.add(id);
    final started = _clock();
    _replace(item.copyWith(state: SosItemState.sending, attempts: item.attempts + 1, lastAttemptAt: started, clearNext: true));
    _notify();
    SosResult? result;
    Object? error;
    try {
      result = await _send({...item.payload, 'clientRequestId': id, 'clientSubmittedAt': item.createdAt.toUtc().toIso8601String()});
    } catch (e) {
      error = e;
    }
    _inFlight.remove(id);

    if (result != null) {
      await _complete(id, item, result);
      return;
    }

    final current = find(id);
    if (current == null) return;
    if (_cancelRequested.remove(id)) {
      // The citizen cancelled while the attempt was in flight and the server did not receive it.
      _items.removeWhere((i) => i.clientRequestId == id);
      await _persistQuietly();
      _notify();
      return;
    }
    final transient = error is ApiException ? error.isTransient : true;
    final message = error is ApiException ? error.describe() : error.toString();
    if (transient) {
      _replace(current.copyWith(state: SosItemState.failed, nextAttemptAt: _clock().add(_backoff(current.attempts)), lastError: message));
    } else {
      _replace(current.copyWith(state: SosItemState.rejected, clearNext: true, lastError: message));
    }
    await _persistQuietly();
    _notify();
  }

  Future<void> _complete(String id, PendingSos original, SosResult result) async {
    if (_completed.contains(id)) return;
    _completed.add(id);
    _cancelRequested.remove(id);
    final request = find(id) ?? original;
    _items.removeWhere((i) => i.clientRequestId == id);
    await _persistQuietly();
    lastDelivery = SosDelivery(request, result, _clock());
    if (!_deliveries.isClosed) _deliveries.add(lastDelivery!);
    _notify();
  }

  void _schedule() {
    _timer?.cancel();
    _timer = null;
    if (!autoRetry || _disposed) return;
    final waiting = _items.where((i) => i.state == SosItemState.failed && i.nextAttemptAt != null).map((i) => i.nextAttemptAt!).toList();
    if (waiting.isEmpty) return;
    waiting.sort();
    var delay = waiting.first.difference(_clock());
    if (delay.isNegative) delay = Duration.zero;
    _timer = Timer(delay, () => processNow());
  }

  void _replace(PendingSos next) {
    final i = _items.indexWhere((e) => e.clientRequestId == next.clientRequestId);
    if (i >= 0) _items[i] = next;
  }

  Future<void> _persist() => _store.save(List.of(_items));

  Future<void> _persistQuietly() async {
    try {
      await _persist();
    } catch (_) {
      // Keep the in-memory state; the next transition persists again.
    }
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    _timer?.cancel();
    _deliveries.close();
    super.dispose();
  }
}

/// Builds the `CreateSosInput` body.
Json buildSosPayload({
  required String category,
  required bool lifeThreatening,
  required bool viaWeb,
  String? description,
  double? latitude,
  double? longitude,
  double? accuracyMeters,
  String? manualLocation,
  String? countryCode,
  String? city,
  String? hospitalName,
  String? alternativePhone,
  String? dependentId,
}) {
  String? clean(String? v) => (v ?? '').trim().isEmpty ? null : v!.trim();
  return {
    'category': category,
    'isLifeThreatening': lifeThreatening,
    'viaWeb': viaWeb,
    'description': clean(description),
    'latitude': latitude,
    'longitude': longitude,
    'accuracyMeters': accuracyMeters,
    'manualLocation': clean(manualLocation),
    'countryCode': clean(countryCode)?.toUpperCase(),
    'city': clean(city),
    'hospitalName': clean(hospitalName),
    'alternativePhone': clean(alternativePhone),
    'dependentId': clean(dependentId),
  };
}
