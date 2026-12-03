import 'package:intl/intl.dart';

import '../../l10n/strings.dart';

/// Date/number formatting. API dates are UTC; they are always shown in the device's local time zone.
class Fmt {
  Fmt._();

  static String dateTime(DateTime? d, S s) {
    if (d == null) return '—';
    return DateFormat('d MMM yyyy, HH:mm', s.lang).format(d.toLocal());
  }

  static String date(DateTime? d, S s) {
    if (d == null) return '—';
    return DateFormat('d MMM yyyy', s.lang).format(d.toLocal());
  }

  static String time(DateTime? d, S s) {
    if (d == null) return '';
    return DateFormat('HH:mm', s.lang).format(d.toLocal());
  }

  /// Riyadh operations time (AST, UTC+3, no daylight saving).
  static String riyadh(DateTime? d, S s) {
    if (d == null) return '—';
    final ast = d.toUtc().add(const Duration(hours: 3));
    return '${DateFormat('d MMM, HH:mm', s.lang).format(ast)} ${s.ar ? 'بتوقيت الرياض' : 'AST'}';
  }

  /// "5 min ago · 3 Dec 2026, 09:14"
  static String relativeAndAbsolute(DateTime? d, S s) => d == null ? '—' : '${s.relative(d)} · ${dateTime(d, s)}';

  static String money(double? amount, String? currency, S s) {
    if (amount == null) return '—';
    final f = NumberFormat.decimalPattern(s.lang);
    return '${f.format(amount)} ${currency ?? ''}'.trim();
  }

  static String bytes(int n) {
    if (n < 1024) return '$n B';
    if (n < 1024 * 1024) return '${(n / 1024).toStringAsFixed(0)} KB';
    return '${(n / (1024 * 1024)).toStringAsFixed(1)} MB';
  }
}
