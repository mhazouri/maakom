import 'package:flutter/material.dart';
import 'package:geolocator/geolocator.dart';
import 'package:provider/provider.dart';

import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';

/// Privacy & permissions explanation. Nothing is requested silently: the citizen may grant location access here or
/// later at the moment of an emergency request.
class PermissionsScreen extends StatefulWidget {
  const PermissionsScreen({super.key, this.fromSettings = false});

  /// Opened from "More" after onboarding: the button just closes the screen.
  final bool fromSettings;

  @override
  State<PermissionsScreen> createState() => _PermissionsScreenState();
}

class _PermissionsScreenState extends State<PermissionsScreen> {
  LocationPermission? _location;

  @override
  void initState() {
    super.initState();
    context.read<AppState>().location.permissionStatus().then((p) {
      if (mounted) setState(() => _location = p);
    });
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.read<AppState>();
    final granted = _location == LocationPermission.always || _location == LocationPermission.whileInUse;
    return Scaffold(
      appBar: AppBar(title: Text(s.privacyTitle)),
      body: SafeArea(
        child: Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 600),
            child: ListView(padding: const EdgeInsets.all(20), children: [
              Text(s.privacyIntro, style: Theme.of(context).textTheme.bodyLarge?.copyWith(color: Brand.muted)),
              const SizedBox(height: 16),
              _PermissionCard(
                icon: Icons.location_on_rounded,
                title: s.permLocationTitle,
                body: s.permLocationBody,
                extra: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  for (final p in S.locationPrefs)
                    Padding(
                      padding: const EdgeInsets.only(top: 6),
                      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Icon(p == 'OnEmergencyOnly' ? Icons.radio_button_checked : Icons.radio_button_off, size: 18, color: Brand.secondary),
                        const SizedBox(width: 8),
                        Expanded(child: Text('${s.locationPref(p)} – ${s.locationPrefHint(p)}', style: const TextStyle(fontSize: 13.5))),
                      ]),
                    ),
                  const SizedBox(height: 10),
                  if (granted)
                    Row(children: [
                      const Icon(Icons.check_circle, color: Brand.secondary, size: 20),
                      const SizedBox(width: 6),
                      Text(s.permissionGranted, style: const TextStyle(color: Brand.secondary, fontWeight: FontWeight.w600)),
                    ])
                  else
                    OutlinedButton.icon(
                      onPressed: () async {
                        final p = await app.location.requestPermission();
                        if (mounted) setState(() => _location = p);
                      },
                      icon: const Icon(Icons.my_location_rounded),
                      label: Text(s.allowLocationNow),
                    ),
                ]),
              ),
              const SizedBox(height: 12),
              _PermissionCard(icon: Icons.notifications_active_rounded, title: s.permNotificationsTitle, body: s.permNotificationsBody),
              const SizedBox(height: 12),
              _PermissionCard(icon: Icons.mic_rounded, title: s.permMicrophoneTitle, body: s.permMicrophoneBody),
              const SizedBox(height: 20),
              FilledButton(
                onPressed: widget.fromSettings ? () => Navigator.of(context).maybePop() : app.completeOnboarding,
                child: Text(widget.fromSettings ? s.done : s.iUnderstand),
              ),
            ]),
          ),
        ),
      ),
    );
  }
}

class _PermissionCard extends StatelessWidget {
  const _PermissionCard({required this.icon, required this.title, required this.body, this.extra});
  final IconData icon;
  final String title;
  final String body;
  final Widget? extra;

  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Container(
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(color: Brand.primaryTint, borderRadius: BorderRadius.circular(12)),
            child: Icon(icon, color: Brand.primary),
          ),
          const SizedBox(width: 14),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(title, style: Theme.of(context).textTheme.titleMedium),
              const SizedBox(height: 4),
              Text(body, style: const TextStyle(color: Brand.muted, height: 1.5)),
              if (extra != null) ...[const SizedBox(height: 8), extra!],
            ]),
          ),
        ]),
      ),
    );
  }
}
