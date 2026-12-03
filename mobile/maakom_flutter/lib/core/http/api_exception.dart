import 'dart:convert';

/// Normalised API error (ABP format: `{ "error": { "code", "message", "details", "validationErrors": [...] } }`).
class ApiException implements Exception {
  ApiException({
    required this.statusCode,
    this.code,
    this.message,
    this.details,
    this.validationErrors = const [],
    this.isNetwork = false,
    this.isTimeout = false,
  });

  /// HTTP status, or 0 for network failures / timeouts.
  final int statusCode;
  final String? code;
  final String? message;
  final String? details;
  final List<String> validationErrors;
  final bool isNetwork;
  final bool isTimeout;

  factory ApiException.network([String? message]) => ApiException(statusCode: 0, isNetwork: true, message: message);
  factory ApiException.timeout() => ApiException(statusCode: 0, isNetwork: true, isTimeout: true);

  /// Parses an error response body (tolerates empty / non-JSON bodies).
  factory ApiException.fromResponse(int statusCode, String body) {
    String? code;
    String? message;
    String? details;
    final validation = <String>[];
    if (body.trim().isNotEmpty) {
      try {
        final decoded = jsonDecode(body);
        if (decoded is Map<String, dynamic>) {
          final err = decoded['error'];
          if (err is Map<String, dynamic>) {
            code = err['code'] as String?;
            message = err['message'] as String?;
            details = err['details'] as String?;
            final ve = err['validationErrors'];
            if (ve is List) {
              for (final v in ve) {
                if (v is Map && v['message'] is String) validation.add(v['message'] as String);
              }
            }
          } else {
            // RFC 7807 problem details / OAuth error bodies.
            message = (decoded['title'] ?? decoded['error_description'] ?? decoded['message']) as String?;
            code = decoded['error'] is String ? decoded['error'] as String : null;
          }
        }
      } catch (_) {
        // Not JSON – ignore body.
      }
    }
    return ApiException(statusCode: statusCode, code: code, message: message, details: details, validationErrors: validation);
  }

  bool get isUnauthorized => statusCode == 401;
  bool get isForbidden => statusCode == 403;
  bool get isNotFound => statusCode == 404;
  bool get isConflict => statusCode == 409;
  bool get isValidation => statusCode == 400;
  bool get isRateLimited => statusCode == 429;
  bool get isServerError => statusCode >= 500;

  /// Whether retrying the same request later can succeed (used by the offline SOS queue).
  bool get isTransient => isNetwork || isServerError || statusCode == 408 || isRateLimited || isUnauthorized;

  /// Human-readable message (server-localised when available).
  String describe({bool arabic = false}) {
    final parts = <String>[];
    if (message != null && message!.isNotEmpty) parts.add(message!);
    if (validationErrors.isNotEmpty) parts.add(validationErrors.join('\n'));
    if (parts.isNotEmpty) return parts.join('\n');
    if (isTimeout) return arabic ? 'انتهت مهلة الاتصال بالخادم.' : 'The server did not respond in time.';
    if (isNetwork) return arabic ? 'لا يوجد اتصال بالخادم. تحقق من الإنترنت.' : 'Cannot reach the server. Check your connection.';
    if (isUnauthorized) return arabic ? 'انتهت الجلسة. يرجى تسجيل الدخول.' : 'Your session has ended. Please sign in.';
    if (isForbidden) return arabic ? 'غير مسموح بهذا الإجراء.' : 'This action is not allowed.';
    if (isNotFound) return arabic ? 'العنصر غير موجود أو خارج صلاحياتك.' : 'Not found, or outside your access.';
    if (isConflict) return arabic ? 'تغيّرت البيانات. أعد التحميل وحاول مرة أخرى.' : 'The data changed. Reload and try again.';
    if (isRateLimited) return arabic ? 'طلبات كثيرة. انتظر قليلاً ثم حاول.' : 'Too many requests. Please wait a moment.';
    return arabic ? 'حدث خطأ غير متوقع ($statusCode).' : 'Unexpected error ($statusCode).';
  }

  @override
  String toString() => 'ApiException($statusCode, $code, $message)';
}
