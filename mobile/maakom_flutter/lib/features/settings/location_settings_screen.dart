import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:geolocator/geolocator.dart';
import 'package:provider/provider.dart';

import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Location-sharing preference (server-side consent, grant/revoke) and the device permission status.
class LocationSettingsScreen extends StatefulWidget {
  const LocationSettingsScreen({super.key});

  @override
  State<LocationSettingsScreen> createState() => _LocationSettingsScreenState();
}

class _LocationSettingsScreenState extends State<LocationSettingsScreen> {
  bool _busy = false;
  LocationPermission? _permission;

  @override
  void initState() {
    super.initState();
    _checkPermission();
  }

  Future<void> _checkPermission() async {
    final p = await context.read<AppState>().location.permissionStatus();
    if (mounted) setState(() => _permission = p);
  }

  Future<void> _set(String pref) async {
    final app = context.read<AppState>();
    final s = S.of(context);
    setState(() => _busy = true);
    try {
      app.setProfile(await app.api.setLocationPreference(pref));
      if (mounted) showSnack(context, s.saved);
    } catch (e) {
      if (mounted) showSnack(context, errorText(context, e), error: true);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.watch<AppState>();
    final current = app.locationPreference;
    final granted = _permission == LocationPermission.always || _permission == LocationPermission.whileInUse;
    return Scaffold(
      appBar: AppBar(title: Text(s.locationSharing)),
      body: ListView(padding: const EdgeInsets.all(16), children: [
        Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 640),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              if (_busy) const LinearProgressIndicator(),
              Card(
                child: RadioGroup<String>(
                  groupValue: current,
                  onChanged: (v) {
                    if (!_busy && v != null && v != current) _set(v);
                  },
                  child: Column(children: [
                    for (final p in S.locationPrefs)
                      RadioListTile<String>(
                        value: p,
                        title: Text(s.locationPref(p), style: const TextStyle(fontWeight: FontWeight.w600)),
                        subtitle: Text(s.locationPrefHint(p)),
                      ),
                  ]),
                ),
              ),
              if (app.profile?.locationSharingUpdatedAt != null)
                Padding(
                  padding: const EdgeInsets.only(top: 8),
                  child: Text(s.updatedAt(s.relative(app.profile!.locationSharingUpdatedAt!)), style: const TextStyle(color: Brand.muted, fontSize: 12.5)),
                ),
              const SizedBox(height: 8),
              if (current != 'Never')
                OutlinedButton.icon(
                  style: OutlinedButton.styleFrom(foregroundColor: Brand.emergencyDark, side: const BorderSide(color: Brand.emergency)),
                  onPressed: _busy ? null : () => _set('Never'),
                  icon: const Icon(Icons.location_off_rounded),
                  label: Text(s.revokeLocation),
                ),
              const SizedBox(height: 16),
              SectionCard(
                title: s.devicePermission,
                icon: Icons.phonelink_lock_rounded,
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Row(children: [
                    Icon(granted ? Icons.check_circle_rounded : Icons.cancel_rounded, color: granted ? Brand.secondary : Brand.neutral),
                    const SizedBox(width: 8),
                    Text(granted ? s.permissionGranted : s.permissionDenied),
                  ]),
                  const SizedBox(height: 8),
                  Wrap(spacing: 8, runSpacing: 8, children: [
                    if (!granted)
                      OutlinedButton(
                        onPressed: () async {
                          await app.location.requestPermission();
                          await _checkPermission();
                        },
                        child: Text(s.requestPermission),
                      ),
                    if (!kIsWeb) TextButton(onPressed: () => app.location.openSettings(), child: Text(s.openSettings)),
                  ]),
                ]),
              ),
            ]),
          ),
        ),
      ]),
    );
  }
}
