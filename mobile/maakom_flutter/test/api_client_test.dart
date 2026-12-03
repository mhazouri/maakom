import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:maakom_citizen/core/http/api_client.dart';
import 'package:maakom_citizen/core/http/api_exception.dart';
import 'package:maakom_citizen/core/http/maakom_api.dart';

class FakeAuth implements AuthProvider {
  String cred = 'A1';
  int refreshes = 0;
  bool refreshResult = true;
  @override
  Future<String?> accessCredential() async => cred;
  @override
  Future<bool> refresh() async {
    refreshes++;
    cred = 'A2';
    return refreshResult;
  }
}

void main() {
  group('ApiException parsing', () {
    test('ABP error with validation errors', () {
      final e = ApiException.fromResponse(400,
          '{"error":{"code":"Maakom:InvalidTransition","message":"Cannot move","details":"d","validationErrors":[{"message":"Category is required","members":["category"]}]}}');
      expect(e.statusCode, 400);
      expect(e.code, 'Maakom:InvalidTransition');
      expect(e.message, 'Cannot move');
      expect(e.details, 'd');
      expect(e.validationErrors, ['Category is required']);
      expect(e.describe(), contains('Category is required'));
      expect(e.isValidation, isTrue);
      expect(e.isTransient, isFalse);
    });

    test('empty / non-JSON bodies fall back to localised generic messages', () {
      final e = ApiException.fromResponse(503, '<html>Bad gateway</html>');
      expect(e.message, isNull);
      expect(e.isTransient, isTrue);
      expect(ApiException.fromResponse(404, '').describe(), contains('Not found'));
      expect(ApiException.fromResponse(404, '').describe(arabic: true), contains('غير موجود'));
      expect(ApiException.fromResponse(409, '').isConflict, isTrue);
    });

    test('OAuth / problem-details shaped errors', () {
      final e = ApiException.fromResponse(400, '{"error":"invalid_grant","error_description":"The refresh token is no longer valid."}');
      expect(e.code, 'invalid_grant');
      expect(e.message, contains('no longer valid'));
    });

    test('transient classification drives SOS retries', () {
      expect(ApiException.network().isTransient, isTrue);
      expect(ApiException.timeout().isTransient, isTrue);
      expect(ApiException(statusCode: 429).isTransient, isTrue);
      expect(ApiException(statusCode: 401).isTransient, isTrue);
      expect(ApiException(statusCode: 403).isTransient, isFalse);
      expect(ApiException(statusCode: 400).isTransient, isFalse);
    });
  });

  group('ApiClient', () {
    test('sends bearer + Accept-Language and decodes JSON', () async {
      late http.Request seen;
      final client = MockClient((req) async {
        seen = req;
        return http.Response(jsonEncode({'name': 'سارة'}), 200, headers: {'content-type': 'application/json; charset=utf-8'});
      });
      final api = ApiClient(baseUrl: 'http://api', auth: FakeAuth(), client: client, language: () => 'en');
      final v = await api.get('/api/app/me', query: {'a': 1, 'b': null});
      expect(v['name'], 'سارة');
      expect(seen.headers['Authorization'], 'Bearer A1');
      expect(seen.headers['Accept-Language'], 'en');
      expect(seen.url.toString(), 'http://api/api/app/me?a=1');
    });

    test('401 triggers one refresh and a retry with the new credential', () async {
      final auths = <String?>[];
      final client = MockClient((req) async {
        auths.add(req.headers['Authorization']);
        return auths.length == 1 ? http.Response('', 401) : http.Response('{"ok":true}', 200);
      });
      final auth = FakeAuth();
      final api = ApiClient(baseUrl: 'http://api', auth: auth, client: client);
      expect((await api.post('/x', body: {'a': 1}))['ok'], isTrue);
      expect(auth.refreshes, 1);
      expect(auths, ['Bearer A1', 'Bearer A2']);
    });

    test('204 → null (e.g. no active case)', () async {
      final api = MaakomApi(ApiClient(baseUrl: 'http://api', auth: FakeAuth(), client: MockClient((_) async => http.Response('', 204))));
      expect(await api.activeCase(), isNull);
    });

    test('network failures become ApiException.network', () async {
      final api = ApiClient(baseUrl: 'http://api', auth: FakeAuth(), client: MockClient((_) async => throw http.ClientException('connection refused')));
      await expectLater(api.get('/x'), throwsA(isA<ApiException>().having((e) => e.isNetwork, 'isNetwork', isTrue)));
    });

    test('HTTP errors carry the parsed ABP error', () async {
      final api = ApiClient(
          baseUrl: 'http://api', auth: FakeAuth(), client: MockClient((_) async => http.Response('{"error":{"code":"X","message":"Not allowed"}}', 403)));
      await expectLater(api.get('/x'), throwsA(isA<ApiException>().having((e) => e.message, 'message', 'Not allowed').having((e) => e.isForbidden, 'forbidden', isTrue)));
    });

    test('multipart upload sends File part with content type and form fields', () async {
      late http.Request seen;
      final client = MockClient((req) async {
        seen = req;
        return http.Response('{"id":"m1","type":"Voice","isMine":true,"status":"Sent","conversationId":"c","caseId":"k","senderKind":"Citizen","sentAt":"2026-12-03T09:00:00Z"}', 200);
      });
      final api = MaakomApi(ApiClient(baseUrl: 'http://api', auth: FakeAuth(), client: client));
      final msg = await api.sendMedia('case1',
          bytes: utf8.encode('OggS....'), fileName: 'voice-note.ogg', contentType: 'audio/ogg', type: 'Voice', clientMessageId: 'cm-1');
      expect(msg.type, 'Voice');
      expect(seen.url.path, '/api/app/messaging/case1/send-media');
      expect(seen.headers['content-type'], startsWith('multipart/form-data'));
      final body = utf8.decode(seen.bodyBytes, allowMalformed: true);
      expect(body, contains('name="File"; filename="voice-note.ogg"'));
      expect(body, contains('content-type: audio/ogg'));
      expect(body, contains('name="ClientMessageId"'));
      expect(body, contains('cm-1'));
      expect(body, contains('name="ConversationType"'));
    });
  });
}
