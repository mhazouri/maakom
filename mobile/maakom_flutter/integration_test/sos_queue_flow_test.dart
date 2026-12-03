// End-to-end SOS outbox flow through the real stack (SharedPreferences store → SosQueue → MaakomApi → ApiClient)
// against a fake HTTP backend that is offline at first, then times out, then accepts the request – and dedupes by
// clientRequestId like the real server. Runs headless with `flutter test integration_test/sos_queue_flow_test.dart`
// (or on a device with `flutter test integration_test`).
import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:integration_test/integration_test.dart';
import 'package:maakom_citizen/core/http/api_client.dart';
import 'package:maakom_citizen/core/http/maakom_api.dart';
import 'package:maakom_citizen/core/sos/sos_queue.dart';
import 'package:shared_preferences/shared_preferences.dart';

class _Auth implements AuthProvider {
  @override
  Future<String?> accessCredential() async => 'integration-access';
  @override
  Future<bool> refresh() async => false;
}

/// Fake operations-centre backend with server-side idempotency.
class FakeOpsCentre {
  String mode = 'offline'; // offline | slow | online
  final Map<String, Map<String, dynamic>> casesByRequest = {};
  final List<String> receivedIds = [];
  int counter = 0;

  http.Client get client => MockClient((req) async {
        if (req.url.path != '/api/app/case/sos') return http.Response('', 404);
        if (mode == 'offline') throw http.ClientException('network unreachable');
        if (mode == 'slow') return http.Response('{"error":{"message":"upstream timeout"}}', 504);
        expect(req.headers['Authorization'], 'Bearer integration-access');
        final body = jsonDecode(req.body) as Map<String, dynamic>;
        final id = body['clientRequestId'] as String;
        receivedIds.add(id);
        final existing = casesByRequest[id];
        final dto = existing != null
            ? {...existing, 'wasDuplicateSubmission': true}
            : (casesByRequest[id] = {
                'caseId': 'case-${++counter}',
                'referenceNumber': 'MAK-2026-${counter.toString().padLeft(6, '0')}',
                'wasDuplicateSubmission': false,
                'persistedAt': DateTime.now().toUtc().toIso8601String(),
                'status': 'New',
                'localEmergencyNumber': '112',
              });
        return http.Response(jsonEncode(dto), 200, headers: {'content-type': 'application/json'});
      });
}

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  testWidgets('offline SOS is persisted, retried with the same id, survives a restart and completes exactly once', (tester) async {
    await tester.runAsync(() async {
      SharedPreferences.setMockInitialValues({});
      final prefs = await SharedPreferences.getInstance();
      final ops = FakeOpsCentre();
      var now = DateTime.utc(2026, 12, 3, 8);

      SosQueue makeQueue() => SosQueue(
            store: PrefsSosStore(prefs),
            send: MaakomApi(ApiClient(baseUrl: 'http://ops.test', auth: _Auth(), client: ops.client)).sos,
            clock: () => now,
            autoRetry: false,
          );

      // 1) Offline: request is stored on the device and marked failed (will retry).
      final q1 = makeQueue();
      await q1.init();
      final item = await q1.enqueue(buildSosPayload(category: 'Trauma', lifeThreatening: true, viaWeb: false, manualLocation: 'Gare du Nord'));
      expect(prefs.getString(PrefsSosStore.key), contains(item.clientRequestId));
      await q1.drain();
      expect(q1.items.single.state, SosItemState.failed);
      expect(ops.receivedIds, isEmpty);

      // 2) Server slow (504): still failed, attempts grow, nothing delivered.
      ops.mode = 'slow';
      now = now.add(const Duration(seconds: 3));
      await q1.processNow();
      expect(q1.items.single.attempts, 2);
      expect(q1.items.single.state, SosItemState.failed);

      // 3) App killed. On restart the request is still there.
      q1.dispose();
      final q2 = makeQueue();
      ops.mode = 'online';
      final deliveries = <SosDelivery>[];
      final sub = q2.deliveries.listen(deliveries.add);
      await q2.init(); // resumes delivery automatically
      await q2.drain();
      await Future<void>.delayed(Duration.zero);

      expect(ops.receivedIds, [item.clientRequestId]);
      expect(deliveries, hasLength(1));
      expect(deliveries.single.result.referenceNumber, 'MAK-2026-000001');
      expect(q2.items, isEmpty);
      expect(prefs.getString(PrefsSosStore.key), '[]');

      // 4) A late duplicate trigger never produces a second case or a second completion.
      await q2.processNow(force: true);
      expect(ops.casesByRequest, hasLength(1));
      expect(deliveries, hasLength(1));

      // 5) Re-sending the same id (e.g. crash after server commit, before local removal) returns the same case.
      final q3 = makeQueue();
      await q3.enqueue({...item.payload, 'clientRequestId': item.clientRequestId});
      await q3.drain();
      expect(q3.lastDelivery!.result.caseId, 'case-1');
      expect(q3.lastDelivery!.result.wasDuplicateSubmission, isTrue);
      expect(ops.casesByRequest, hasLength(1));
      await sub.cancel();
    });
  });
}
