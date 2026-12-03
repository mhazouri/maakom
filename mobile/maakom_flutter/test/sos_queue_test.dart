import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:maakom_citizen/core/http/api_exception.dart';
import 'package:maakom_citizen/core/models/models.dart';
import 'package:maakom_citizen/core/sos/sos_queue.dart';

SosResult ok(String id, {bool duplicate = false}) => SosResult(caseId: 'case-$id', referenceNumber: 'MAK-2026-000123', wasDuplicateSubmission: duplicate);

Json payload() => buildSosPayload(category: 'Cardiac', lifeThreatening: true, viaWeb: false, description: 'chest pain', countryCode: 'fr');

void main() {
  late MemorySosStore store;
  late DateTime now;
  DateTime clock() => now;

  setUp(() {
    store = MemorySosStore();
    now = DateTime.utc(2026, 12, 3, 9);
  });

  test('persists the request BEFORE the first network attempt', () async {
    var storedWhenSent = false;
    final queue = SosQueue(
      store: store,
      clock: clock,
      autoRetry: false,
      send: (p) async {
        storedWhenSent = store.snapshot.any((e) => e['clientRequestId'] == p['clientRequestId']);
        return ok(p['clientRequestId'] as String);
      },
    );
    final item = await queue.enqueue(payload());
    // enqueue() returns once the request is stored – before delivery.
    expect(store.snapshot.single['clientRequestId'], item.clientRequestId);
    await queue.drain();
    expect(storedWhenSent, isTrue);
    expect(store.snapshot, isEmpty, reason: 'removed only after the server acknowledged it');
  });

  test('retries transient failures with backoff and always reuses the same clientRequestId', () async {
    final seen = <String>[];
    var calls = 0;
    final queue = SosQueue(
      store: store,
      clock: clock,
      autoRetry: false,
      send: (p) async {
        seen.add(p['clientRequestId'] as String);
        calls++;
        if (calls == 1) throw ApiException.network('offline');
        if (calls == 2) throw ApiException(statusCode: 503);
        return ok(p['clientRequestId'] as String);
      },
    );
    final deliveries = <SosDelivery>[];
    final sub = queue.deliveries.listen(deliveries.add);

    final item = await queue.enqueue(payload());
    await queue.drain();
    expect(queue.items.single.state, SosItemState.failed);
    expect(queue.items.single.attempts, 1);
    expect(queue.items.single.nextAttemptAt, now.add(const Duration(seconds: 2)));
    expect(store.snapshot.single['state'], 'failed', reason: 'failure state survives a restart');

    // Not due yet: a non-forced run must not send.
    await queue.processNow();
    expect(calls, 1);

    now = now.add(const Duration(seconds: 2));
    await queue.processNow();
    expect(calls, 2);
    expect(queue.items.single.attempts, 2);
    expect(queue.items.single.nextAttemptAt, now.add(const Duration(seconds: 4)));

    now = now.add(const Duration(seconds: 4));
    await queue.processNow();
    await pumpEventQueue();
    expect(calls, 3);
    expect(queue.items, isEmpty);
    expect(seen.toSet(), {item.clientRequestId}, reason: 'same idempotency key on every attempt');
    expect(deliveries.single.result.referenceNumber, 'MAK-2026-000123');
    await sub.cancel();
    queue.dispose();
  });

  test('connectivity regain / resume (force) ignores the backoff window', () async {
    var calls = 0;
    final queue = SosQueue(
      store: store,
      clock: clock,
      autoRetry: false,
      send: (p) async {
        calls++;
        if (calls == 1) throw ApiException.timeout();
        return ok(p['clientRequestId'] as String);
      },
    );
    await queue.enqueue(payload());
    await queue.drain();
    expect(queue.items.single.state, SosItemState.failed);
    await queue.processNow(force: true);
    expect(calls, 2);
    expect(queue.items, isEmpty);
  });

  test('completes exactly once even with concurrent triggers and duplicate server answers', () async {
    final gate = Completer<void>();
    var calls = 0;
    final queue = SosQueue(
      store: store,
      clock: clock,
      autoRetry: false,
      send: (p) async {
        calls++;
        await gate.future;
        return ok(p['clientRequestId'] as String, duplicate: calls > 1);
      },
    );
    final deliveries = <SosDelivery>[];
    final sub = queue.deliveries.listen(deliveries.add);
    await queue.enqueue(payload());
    await pumpEventQueue();
    expect(queue.items.single.state, SosItemState.sending);
    // Simulate connectivity regain + app resume + timer firing while the first attempt is in flight.
    unawaited(queue.processNow(force: true));
    unawaited(queue.processNow(force: true));
    unawaited(queue.processNow());
    gate.complete();
    await queue.drain();
    await pumpEventQueue();
    expect(calls, 1, reason: 'never sent concurrently');
    expect(deliveries, hasLength(1));
    expect(queue.items, isEmpty);
    await sub.cancel();
  });

  test('server rejection (400) needs the citizen: no automatic retry, manual retry keeps the id', () async {
    final seen = <String>[];
    var reject = true;
    final queue = SosQueue(
      store: store,
      clock: clock,
      autoRetry: false,
      send: (p) async {
        seen.add(p['clientRequestId'] as String);
        if (reject) throw ApiException.fromResponse(400, '{"error":{"code":"Volo.Abp.Validation","message":"Invalid input","validationErrors":[{"message":"Category is required"}]}}');
        return ok(p['clientRequestId'] as String);
      },
    );
    await queue.enqueue(payload());
    await queue.drain();
    expect(queue.items.single.state, SosItemState.rejected);
    expect(queue.items.single.lastError, contains('Category is required'));

    now = now.add(const Duration(hours: 1));
    await queue.processNow(force: true);
    expect(seen, hasLength(1), reason: 'rejected requests are not retried automatically');

    reject = false;
    await queue.retry(queue.items.single.clientRequestId);
    expect(seen, hasLength(2));
    expect(seen[0], seen[1]);
    expect(queue.items, isEmpty);
  });

  test('app restart: pending requests are reloaded and resent with the same id', () async {
    final first = SosQueue(store: store, clock: clock, autoRetry: false, send: (_) async => throw ApiException.network());
    final item = await first.enqueue(payload());
    await first.drain();
    first.dispose();
    expect(store.snapshot, hasLength(1));

    // Simulate the process being killed mid-send.
    store.snapshot.first['state'] = 'sending';

    final seen = <String>[];
    final second = SosQueue(store: store, clock: clock, autoRetry: false, send: (p) async {
      seen.add(p['clientRequestId'] as String);
      return ok(p['clientRequestId'] as String);
    });
    await second.init();
    await second.drain();
    expect(seen, [item.clientRequestId]);
    expect(second.items, isEmpty);
    expect(store.snapshot, isEmpty);
  });

  test('cancel removes a local request; an in-flight request cannot be withdrawn', () async {
    final gate = Completer<SosResult>();
    final queue = SosQueue(store: store, clock: clock, autoRetry: false, send: (_) => gate.future);
    final item = await queue.enqueue(payload());
    await pumpEventQueue();
    expect(await queue.cancel(item.clientRequestId), SosCancelOutcome.inFlight);
    gate.complete(ok(item.clientRequestId));
    await queue.drain();
    expect(queue.lastDelivery?.request.clientRequestId, item.clientRequestId, reason: 'received by the server → reported, not hidden');

    final offline = SosQueue(store: MemorySosStore(), clock: clock, autoRetry: false, send: (_) async => throw ApiException.network());
    final local = await offline.enqueue(payload());
    await offline.drain();
    expect(await offline.cancel(local.clientRequestId), SosCancelOutcome.removed);
    expect(offline.items, isEmpty);
    expect(await offline.cancel('unknown'), SosCancelOutcome.notFound);
  });

  test('cancel requested during a failing attempt drops the request', () async {
    final gate = Completer<SosResult>();
    final queue = SosQueue(store: store, clock: clock, autoRetry: false, send: (_) => gate.future);
    final item = await queue.enqueue(payload());
    await pumpEventQueue();
    await queue.cancel(item.clientRequestId);
    gate.completeError(ApiException.network());
    await queue.drain();
    expect(queue.items, isEmpty);
    expect(store.snapshot, isEmpty);
  });

  test('storage failure is surfaced and nothing is sent', () async {
    var sent = false;
    final queue = SosQueue(store: _FailingStore(), clock: clock, autoRetry: false, send: (p) async {
      sent = true;
      return ok('x');
    });
    await expectLater(queue.enqueue(payload()), throwsA(isA<StateError>()));
    expect(queue.items, isEmpty);
    expect(sent, isFalse);
  });

  test('default backoff: 2, 4, 8, 16, 32 then 60 seconds', () {
    expect([1, 2, 3, 4, 5, 6, 10].map((a) => SosQueue.defaultBackoff(a).inSeconds), [2, 4, 8, 16, 32, 60, 60]);
  });

  test('automatic retry timer fires without any trigger', () async {
    var calls = 0;
    final queue = SosQueue(
      store: store,
      backoff: (_) => const Duration(milliseconds: 20),
      send: (p) async {
        calls++;
        if (calls == 1) throw ApiException.network();
        return ok(p['clientRequestId'] as String);
      },
    );
    await queue.enqueue(payload());
    await queue.drain();
    expect(queue.items.single.state, SosItemState.failed);
    await Future<void>.delayed(const Duration(milliseconds: 80));
    await queue.drain();
    expect(calls, 2);
    expect(queue.items, isEmpty);
    queue.dispose();
  });

  test('payload builder trims, upper-cases the country and drops empty fields', () {
    final p = buildSosPayload(category: 'Other', lifeThreatening: false, viaWeb: true, description: '  ', manualLocation: ' Hotel Lumière ', countryCode: 'fr', alternativePhone: '');
    expect(p['description'], isNull);
    expect(p['manualLocation'], 'Hotel Lumière');
    expect(p['countryCode'], 'FR');
    expect(p['alternativePhone'], isNull);
    expect(p['viaWeb'], isTrue);
    expect(p['isLifeThreatening'], isFalse);
  });

  test('PendingSos JSON round-trip keeps the idempotency key and state', () {
    final item = PendingSos(clientRequestId: 'abc', payload: payload(), createdAt: now, state: SosItemState.failed, attempts: 3, nextAttemptAt: now);
    final back = PendingSos.fromJson(item.toJson());
    expect(back.clientRequestId, 'abc');
    expect(back.state, SosItemState.failed);
    expect(back.attempts, 3);
    expect(back.payload['category'], 'Cardiac');
  });
}

class _FailingStore implements SosStore {
  @override
  Future<List<PendingSos>> load() async => [];
  @override
  Future<void> save(List<PendingSos> items) async => throw StateError('disk full');
}
