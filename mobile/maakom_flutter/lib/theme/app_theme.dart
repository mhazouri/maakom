import 'package:flutter/material.dart';

/// MA'AKOM brand tokens (docs/api/FRONTEND_CONTRACT.md §6).
class Brand {
  Brand._();
  static const primary = Color(0xFF124B3C);
  static const secondary = Color(0xFF17654F);
  static const emergency = Color(0xFFC52F35);
  static const emergencyDark = Color(0xFF9E2229);
  static const background = Color(0xFFF5F7F6);
  static const white = Color(0xFFFFFFFF);
  static const warning = Color(0xFFC48520);

  // Derived, contrast-checked companions (WCAG AA on white / on their tint).
  static const warningText = Color(0xFF7A4F0B);
  static const warningTint = Color(0xFFFBF1DE);
  static const emergencyTint = Color(0xFFFBE9EA);
  static const primaryTint = Color(0xFFE3EFEA);
  static const ink = Color(0xFF15221D);
  static const muted = Color(0xFF51625B);
  static const line = Color(0xFFDCE4E0);
  static const info = Color(0xFF1D5C86);
  static const infoTint = Color(0xFFE4EEF5);
  static const neutral = Color(0xFF66736E);
  static const neutralTint = Color(0xFFEDF0EF);
  static const gold = Color(0xFFD9B26A);

  static const gradient = LinearGradient(colors: [primary, secondary], begin: Alignment.topLeft, end: Alignment.bottomRight);
}

class AppTheme {
  AppTheme._();

  static ThemeData build({required bool arabic}) {
    final family = arabic ? 'IBMPlexSansArabic' : 'IBMPlexSans';
    final fallback = arabic ? const ['IBMPlexSans'] : const ['IBMPlexSansArabic'];
    final scheme = ColorScheme.fromSeed(seedColor: Brand.primary, brightness: Brightness.light).copyWith(
      primary: Brand.primary,
      onPrimary: Brand.white,
      secondary: Brand.secondary,
      onSecondary: Brand.white,
      error: Brand.emergency,
      onError: Brand.white,
      surface: Brand.white,
      onSurface: Brand.ink,
      surfaceContainerLowest: Brand.white,
      surfaceContainerLow: Brand.background,
      outline: Brand.line,
      outlineVariant: Brand.line,
    );
    final base = ThemeData(
      useMaterial3: true,
      colorScheme: scheme,
      scaffoldBackgroundColor: Brand.background,
      fontFamily: family,
      fontFamilyFallback: fallback,
      visualDensity: VisualDensity.standard,
      materialTapTargetSize: MaterialTapTargetSize.padded,
    );
    final text = base.textTheme.apply(bodyColor: Brand.ink, displayColor: Brand.ink, fontFamily: family, fontFamilyFallback: fallback);
    return base.copyWith(
      textTheme: text.copyWith(
        headlineSmall: text.headlineSmall?.copyWith(fontWeight: FontWeight.w700),
        titleLarge: text.titleLarge?.copyWith(fontWeight: FontWeight.w700),
        titleMedium: text.titleMedium?.copyWith(fontWeight: FontWeight.w600),
        labelLarge: text.labelLarge?.copyWith(fontWeight: FontWeight.w600),
      ),
      appBarTheme: AppBarTheme(
        backgroundColor: Brand.background,
        foregroundColor: Brand.ink,
        elevation: 0,
        scrolledUnderElevation: 0.5,
        centerTitle: false,
        titleTextStyle: text.titleLarge?.copyWith(fontWeight: FontWeight.w700, color: Brand.ink),
      ),
      cardTheme: CardThemeData(
        color: Brand.white,
        elevation: 0,
        margin: EdgeInsets.zero,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(18), side: const BorderSide(color: Brand.line)),
      ),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
          minimumSize: const Size(64, 52),
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
          textStyle: TextStyle(fontFamily: family, fontFamilyFallback: fallback, fontWeight: FontWeight.w600, fontSize: 16),
        ),
      ),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(
          minimumSize: const Size(64, 52),
          foregroundColor: Brand.primary,
          side: const BorderSide(color: Brand.primary, width: 1.2),
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
          textStyle: TextStyle(fontFamily: family, fontFamilyFallback: fallback, fontWeight: FontWeight.w600, fontSize: 15),
        ),
      ),
      textButtonTheme: TextButtonThemeData(
        style: TextButton.styleFrom(minimumSize: const Size(48, 48), foregroundColor: Brand.primary),
      ),
      iconButtonTheme: IconButtonThemeData(style: IconButton.styleFrom(minimumSize: const Size(48, 48))),
      inputDecorationTheme: InputDecorationTheme(
        filled: true,
        fillColor: Brand.white,
        contentPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
        border: OutlineInputBorder(borderRadius: BorderRadius.circular(14), borderSide: const BorderSide(color: Brand.line)),
        enabledBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(14), borderSide: const BorderSide(color: Brand.line)),
        focusedBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(14), borderSide: const BorderSide(color: Brand.primary, width: 1.6)),
      ),
      chipTheme: base.chipTheme.copyWith(
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
        side: const BorderSide(color: Brand.line),
        labelStyle: TextStyle(fontFamily: family, fontFamilyFallback: fallback, color: Brand.ink, fontWeight: FontWeight.w500),
      ),
      navigationBarTheme: NavigationBarThemeData(
        backgroundColor: Brand.white,
        indicatorColor: Brand.primaryTint,
        height: 68,
        labelTextStyle: WidgetStatePropertyAll(TextStyle(fontFamily: family, fontFamilyFallback: fallback, fontSize: 12, fontWeight: FontWeight.w600)),
      ),
      snackBarTheme: const SnackBarThemeData(behavior: SnackBarBehavior.floating),
      dividerTheme: const DividerThemeData(color: Brand.line, space: 1),
      listTileTheme: const ListTileThemeData(minVerticalPadding: 10, iconColor: Brand.primary),
      switchTheme: SwitchThemeData(
        thumbColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.selected) ? Brand.white : null),
        trackColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.selected) ? Brand.primary : null),
      ),
    );
  }
}
