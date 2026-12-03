import 'dart:async';
import 'dart:convert';
import 'dart:typed_data';

import 'package:http/http.dart' as http;
import 'package:http_parser/http_parser.dart';

import 'api_exception.dart';

/// Supplies bearer credentials to the API client.
abstract class AuthProvider {
  Future<String?> accessCredential();

  /// Renews the session after a 401. Returns true when a retry makes sense.
  Future<bool> refresh();
}

/// JSON-over-HTTP client for the MA'AKOM API: bearer header, `Accept-Language`, one transparent refresh+retry on
/// 401, timeouts and ABP error parsing.
class ApiClient {
  ApiClient({required this.baseUrl, required this.auth, http.Client? client, String Function()? language, this.timeout = const Duration(seconds: 30)})
      : _client = client ?? http.Client(),
        _language = language ?? (() => 'ar');

  final String baseUrl;
  final AuthProvider auth;
  final http.Client _client;
  final String Function() _language;
  final Duration timeout;

  Uri uri(String path, [Map<String, dynamic>? query]) {
    final q = <String, String>{};
    query?.forEach((k, v) {
      if (v != null) q[k] = v is DateTime ? v.toUtc().toIso8601String() : v.toString();
    });
    final u = Uri.parse('$baseUrl$path');
    return q.isEmpty ? u : u.replace(queryParameters: q);
  }

  Future<Map<String, String>> _headers({bool json = false}) async {
    final h = <String, String>{'Accept': 'application/json', 'Accept-Language': _language()};
    if (json) h['Content-Type'] = 'application/json; charset=utf-8';
    final cred = await auth.accessCredential();
    if (cred != null) h['Authorization'] = 'Bearer $cred';
    return h;
  }

  Future<http.Response> _send(Future<http.Response> Function(Map<String, String> headers) send, {bool json = false}) async {
    http.Response res;
    try {
      res = await send(await _headers(json: json)).timeout(timeout);
      if (res.statusCode == 401 && await auth.refresh()) {
        res = await send(await _headers(json: json)).timeout(timeout);
      }
    } on TimeoutException {
      throw ApiException.timeout();
    } on ApiException {
      rethrow;
    } catch (e) {
      throw ApiException.network(e.toString());
    }
    if (res.statusCode >= 200 && res.statusCode < 300) return res;
    throw ApiException.fromResponse(res.statusCode, utf8.decode(res.bodyBytes, allowMalformed: true));
  }

  dynamic _decode(http.Response res) {
    if (res.statusCode == 204 || res.bodyBytes.isEmpty) return null;
    final text = utf8.decode(res.bodyBytes);
    if (text.trim().isEmpty) return null;
    return jsonDecode(text);
  }

  Future<dynamic> get(String path, {Map<String, dynamic>? query}) async =>
      _decode(await _send((h) => _client.get(uri(path, query), headers: h)));

  Future<dynamic> post(String path, {Object? body, Map<String, dynamic>? query}) async => _decode(await _send(
      (h) => _client.post(uri(path, query), headers: h, body: body == null ? null : jsonEncode(body)),
      json: body != null));

  Future<dynamic> put(String path, {Object? body}) async =>
      _decode(await _send((h) => _client.put(uri(path), headers: h, body: jsonEncode(body ?? {})), json: true));

  Future<dynamic> delete(String path) async => _decode(await _send((h) => _client.delete(uri(path), headers: h)));

  /// Authorised binary download (documents, voice notes) – credentials are never put in URLs.
  Future<Uint8List> getBytes(String path) async {
    final res = await _send((h) {
      final headers = Map<String, String>.from(h)..['Accept'] = '*/*';
      return _client.get(uri(path), headers: headers);
    });
    return res.bodyBytes;
  }

  /// `multipart/form-data` upload with a `File` part plus plain form fields.
  Future<dynamic> multipart(String path,
      {required Uint8List bytes, required String fileName, required String contentType, Map<String, String> fields = const {}}) async {
    final res = await _send((h) async {
      final req = http.MultipartRequest('POST', uri(path));
      req.headers.addAll(h);
      req.fields.addAll(fields);
      req.files.add(http.MultipartFile.fromBytes('File', bytes, filename: fileName, contentType: MediaType.parse(contentType)));
      final streamed = await _client.send(req);
      return http.Response.fromStream(streamed);
    });
    return _decode(res);
  }
}
