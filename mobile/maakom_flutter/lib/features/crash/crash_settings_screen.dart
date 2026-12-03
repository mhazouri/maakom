import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Crash-detection consent, device capability (from `register-device`) and an honest summary of platform limits.
class CrashSettingsScreen extends StatefulWidget {
  const CrashSettingsScreen({super.key});

  @override
  State<CrashSettingsScreen> createState() => _CrashSettingsScreenState();
}

class _CrashSettingsScreenState extends State<CrashSettingsScreen> {
  bool _busy = false;
  bool _checking = false;
  Object? _capError;

  Future<void> _consent(bool v) async {
    final app = context.read<AppState>();
    setState(() => _busy = true);
    try {
      app.setProfile(await app.api.setCrashConsent(v));
    } catch (e) {
      if (mounted) showSnack(context, errorText(context, e), error: true);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _check() async {
    setState(() {
      _checking = true;
      _capError = null;
    });
    try {
      await context.read<AppState>().registerDevice();
    } catch (e) {
      _capError = e;
    }
    if (mounted) setState(() => _checking = false);
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.watch<AppState>();
    final cap = app.deviceCapability;
    return Scaffold(
      appBar: AppBar(title: Text(s.crashTitle)),
      body: ListView(padding: const EdgeInsets.all(16), children: [
        Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 680),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Card(
                child: SwitchListTile(
                  value: app.profile?.crashDetectionConsent ?? false,
                  onChanged: _busy || app.profile == null ? null : _consent,
                  title: Text(s.crashConsent, style: const TextStyle(fontWeight: FontWeight.w600)),
                  subtitle: Text(s.crashConsentHint),
                  secondary: const Icon(Icons.car_crash_rounded, color: Brand.primary),
                ),
              ),
              const SizedBox(height: 12),
              SectionCard(
                title: s.deviceCapability,
                icon: Icons.phone_android_rounded,
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  if (cap != null) _Capability(cap: cap),
                  if (_capError != null) Text(errorText(context, _capError!), style: const TextStyle(color: Brand.emergencyDark)),
                  const SizedBox(height: 8),
                  OutlinedButton.icon(
                    onPressed: _checking ? null : _check,
                    icon: _checking ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2)) : const Icon(Icons.app_registration_rounded),
                    label: Text(s.checkDevice),
                  ),
                ]),
              ),
              const SizedBox(height: 12),
              SectionCard(
                title: s.platformLimitsTitle,
                icon: Icons.info_rounded,
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  _Limit(icon: Icons.phone_iphone_rounded, text: s.limitIos),
                  _Limit(icon: Icons.android_rounded, text: s.limitAndroid),
                  _Limit(icon: Icons.language_rounded, text: s.limitWeb),
                  _Limit(icon: Icons.sensors_off_rounded, text: s.limitDemo),
                ]),
              ),
            ]),
          ),
        ),
      ]),
    );
  }
}

class _Capability extends StatelessWidget {
  const _Capability({required this.cap});
  final DeviceCapability cap;
  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Wrap(spacing: 8, runSpacing: 8, children: [
        StatusChip(label: cap.platform ?? '—', color: Brand.primary),
        StatusChip(
          label: cap.crashDetectionSupported ? s.supportedLabel : s.notSupported,
          color: cap.crashDetectionSupported ? Brand.secondary : Brand.emergencyDark,
          icon: cap.crashDetectionSupported ? Icons.check_rounded : Icons.close_rounded,
        ),
        if (cap.requiresEntitlement) StatusChip(label: s.requiresEntitlement, color: Brand.warningText, icon: Icons.verified_user_outlined),
      ]),
      if ((cap.mechanism ?? '').isNotEmpty) InfoRow(label: s.mechanism, value: cap.mechanism),
      if ((cap.limitations ?? '').isNotEmpty) InfoRow(label: s.limitations, value: cap.limitations),
    ]);
  }
}

class _Limit extends StatelessWidget {
  const _Limit({required this.icon, required this.text});
  final IconData icon;
  final String text;
  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.symmetric(vertical: 6),
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Icon(icon, size: 20, color: Brand.muted),
          const SizedBox(width: 10),
          Expanded(child: Text(text, style: const TextStyle(height: 1.45))),
        ]),
      );
}
