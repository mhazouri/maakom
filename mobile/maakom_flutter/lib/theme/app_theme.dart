import 'dart:ui' show ColorSpace;

import 'package:flutter/material.dart';

/// Visual brands of the citizen app. The deployment chooses one (`MAAKOM_BRAND` → API `GET /api/app/branding`);
/// [Brand.activate] is called once before `runApp` (see `lib/config/brand_loader.dart`, docs/product/BRANDING.md).
enum BrandId {
  /// New brand: Midnight / Horizon / Beacon / Sand / Mist, arc-and-dot logo, "MA'AKUM" wordmark (default).
  maakum,

  /// Original brand: deep green palette, "م" monogram, "MA'AKOM" wordmark.
  classic;

  static const BrandId fallback = BrandId.maakum;

  /// Parses a brand id ("Classic", " maakum "); null when unknown.
  static BrandId? tryParse(Object? raw) {
    if (raw is! String) return null;
    final key = raw.trim().toLowerCase();
    for (final b in BrandId.values) {
      if (b.name == key) return b;
    }
    return null;
  }
}

/// Colour roles of the app. Every brand supplies all of them.
enum BrandToken {
  primary, secondary, action, emergency, emergencyDark, sos, sosLight, sosDark, onSos, background, white, warning,
  warningText, warningTint, emergencyTint, primaryTint, ink, muted, line, info, infoTint, neutral, neutralTint, gold,
  gradientEnd,
}

/// Identity + palette of one brand.
class BrandProfile {
  const BrandProfile({required this.id, required this.nameEn, required this.nameAr, required this.palette});
  final BrandId id;
  final String nameEn;
  final String nameAr;
  final Map<BrandToken, Color> palette;

  Color operator [](BrandToken token) => palette[token]!;

  static BrandProfile of(BrandId id) => switch (id) { BrandId.maakum => maakum, BrandId.classic => classic };

  /// MA'AKUM: Midnight #0E1B3D (trust), Horizon #2F6BFF (action), Beacon #FF5A4E (SOS only), Sand #F7F1E8 (paper),
  /// Mist #E8EEF9 (surfaces). Text roles are contrast-checked (WCAG AA) on white and on Sand.
  static const maakum = BrandProfile(id: BrandId.maakum, nameEn: "MA'AKUM", nameAr: 'معكم', palette: {
    BrandToken.primary: Color(0xFF0E1B3D),
    BrandToken.secondary: Color(0xFF2B63F2), // Horizon, text-safe step (≥ 4.5:1 on white and Sand)
    BrandToken.action: Color(0xFF2B63F2),
    BrandToken.emergency: Color(0xFFC8302A), // critical / destructive (text-safe)
    BrandToken.emergencyDark: Color(0xFFA8261D),
    BrandToken.sos: Color(0xFFFF5A4E), // Beacon – the SOS button only
    BrandToken.sosLight: Color(0xFFFF7A6F),
    BrandToken.sosDark: Color(0xFFE5463A),
    BrandToken.onSos: Color(0xFF0E1B3D), // Midnight on Beacon (5.5:1)
    BrandToken.background: Color(0xFFF7F1E8),
    BrandToken.white: Color(0xFFFFFFFF),
    BrandToken.warning: Color(0xFFC48520),
    BrandToken.warningText: Color(0xFF7A4F0B),
    BrandToken.warningTint: Color(0xFFFBF1DE),
    BrandToken.emergencyTint: Color(0xFFFFE9E6),
    BrandToken.primaryTint: Color(0xFFE8EEF9), // Mist
    BrandToken.ink: Color(0xFF0E1B3D),
    BrandToken.muted: Color(0xFF4F5B78),
    BrandToken.line: Color(0xFFDDE3EF),
    BrandToken.info: Color(0xFF1F4FC7),
    BrandToken.infoTint: Color(0xFFE8EEF9),
    BrandToken.neutral: Color(0xFF5E6985),
    BrandToken.neutralTint: Color(0xFFEEF1F6),
    BrandToken.gold: Color(0xFFE2B55C),
    BrandToken.gradientEnd: Color(0xFF1C3370),
  });

  /// Original palette (docs/api/FRONTEND_CONTRACT.md §6).
  static const classic = BrandProfile(id: BrandId.classic, nameEn: "MA'AKOM", nameAr: 'معكم', palette: {
    BrandToken.primary: Color(0xFF124B3C),
    BrandToken.secondary: Color(0xFF17654F),
    BrandToken.action: Color(0xFF124B3C),
    BrandToken.emergency: Color(0xFFC52F35),
    BrandToken.emergencyDark: Color(0xFF9E2229),
    BrandToken.sos: Color(0xFFC52F35),
    BrandToken.sosLight: Color(0xFFD9434A),
    BrandToken.sosDark: Color(0xFF9E2229),
    BrandToken.onSos: Color(0xFFFFFFFF),
    BrandToken.background: Color(0xFFF5F7F6),
    BrandToken.white: Color(0xFFFFFFFF),
    BrandToken.warning: Color(0xFFC48520),
    BrandToken.warningText: Color(0xFF7A4F0B),
    BrandToken.warningTint: Color(0xFFFBF1DE),
    BrandToken.emergencyTint: Color(0xFFFBE9EA),
    BrandToken.primaryTint: Color(0xFFE3EFEA),
    BrandToken.ink: Color(0xFF15221D),
    BrandToken.muted: Color(0xFF51625B),
    BrandToken.line: Color(0xFFDCE4E0),
    BrandToken.info: Color(0xFF1D5C86),
    BrandToken.infoTint: Color(0xFFE4EEF5),
    BrandToken.neutral: Color(0xFF66736E),
    BrandToken.neutralTint: Color(0xFFEDF0EF),
    BrandToken.gold: Color(0xFFD9B26A),
    BrandToken.gradientEnd: Color(0xFF17654F),
  });
}

/// A `const` colour that resolves to the active brand's value for [token] whenever it is read (the technique of
/// Flutter's `CupertinoDynamicColor`): `const` widgets keep compiling while the palette is chosen at start-up.
class BrandColor extends Color {
  const BrandColor(this.token) : super(0x00000000);
  final BrandToken token;

  Color get resolved => Brand.active[token];

  @override
  double get a => resolved.a;
  @override
  double get r => resolved.r;
  @override
  double get g => resolved.g;
  @override
  double get b => resolved.b;
  @override
  ColorSpace get colorSpace => resolved.colorSpace;

  @override
  String toString() => 'BrandColor(${token.name} → $resolved)';
}

/// Brand tokens (docs/api/FRONTEND_CONTRACT.md §6, docs/product/BRANDING.md). Values follow [Brand.active].
class Brand {
  Brand._();

  static BrandProfile _active = BrandProfile.of(BrandId.fallback);
  static BrandProfile get active => _active;
  static BrandId get id => _active.id;
  static String get nameEn => _active.nameEn;
  static String get nameAr => _active.nameAr;

  /// Selects the brand; call before `runApp` (widgets built earlier keep the colours they were painted with).
  static void activate(BrandId id) => _active = BrandProfile.of(id);

  static const primary = BrandColor(BrandToken.primary);
  static const secondary = BrandColor(BrandToken.secondary);
  /// Fill of primary actions (FilledButton, switches, focus).
  static const action = BrandColor(BrandToken.action);
  static const emergency = BrandColor(BrandToken.emergency);
  static const emergencyDark = BrandColor(BrandToken.emergencyDark);
  /// The SOS button (Beacon in the MA'AKUM brand).
  static const sos = BrandColor(BrandToken.sos);
  static const sosLight = BrandColor(BrandToken.sosLight);
  static const sosDark = BrandColor(BrandToken.sosDark);
  static const onSos = BrandColor(BrandToken.onSos);
  static const background = BrandColor(BrandToken.background);
  static const white = BrandColor(BrandToken.white);
  static const warning = BrandColor(BrandToken.warning);

  // Derived, contrast-checked companions (WCAG AA on white / on their tint).
  static const warningText = BrandColor(BrandToken.warningText);
  static const warningTint = BrandColor(BrandToken.warningTint);
  static const emergencyTint = BrandColor(BrandToken.emergencyTint);
  static const primaryTint = BrandColor(BrandToken.primaryTint);
  static const ink = BrandColor(BrandToken.ink);
  static const muted = BrandColor(BrandToken.muted);
  static const line = BrandColor(BrandToken.line);
  static const info = BrandColor(BrandToken.info);
  static const infoTint = BrandColor(BrandToken.infoTint);
  static const neutral = BrandColor(BrandToken.neutral);
  static const neutralTint = BrandColor(BrandToken.neutralTint);
  static const gold = BrandColor(BrandToken.gold);
  static const gradientEnd = BrandColor(BrandToken.gradientEnd);

  static const gradient = LinearGradient(colors: [primary, gradientEnd], begin: Alignment.topLeft, end: Alignment.bottomRight);
}

class AppTheme {
  AppTheme._();

  static ThemeData build({required bool arabic}) {
    final family = arabic ? 'IBMPlexSansArabic' : 'IBMPlexSans';
    final fallback = arabic ? const ['IBMPlexSans'] : const ['IBMPlexSansArabic'];
    final scheme = ColorScheme.fromSeed(seedColor: Brand.primary, brightness: Brightness.light).copyWith(
      primary: Brand.action,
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
          foregroundColor: Brand.action,
          side: const BorderSide(color: Brand.action, width: 1.2),
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
          textStyle: TextStyle(fontFamily: family, fontFamilyFallback: fallback, fontWeight: FontWeight.w600, fontSize: 15),
        ),
      ),
      textButtonTheme: TextButtonThemeData(
        style: TextButton.styleFrom(minimumSize: const Size(48, 48), foregroundColor: Brand.action),
      ),
      iconButtonTheme: IconButtonThemeData(style: IconButton.styleFrom(minimumSize: const Size(48, 48))),
      inputDecorationTheme: InputDecorationTheme(
        filled: true,
        fillColor: Brand.white,
        contentPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
        border: OutlineInputBorder(borderRadius: BorderRadius.circular(14), borderSide: const BorderSide(color: Brand.line)),
        enabledBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(14), borderSide: const BorderSide(color: Brand.line)),
        focusedBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(14), borderSide: const BorderSide(color: Brand.action, width: 1.6)),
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
        trackColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.selected) ? Brand.action : null),
      ),
    );
  }
}
