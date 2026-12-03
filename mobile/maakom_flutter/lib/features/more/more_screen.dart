import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../core/sos/sos_queue.dart';
import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

class MoreScreen extends StatelessWidget {
  const MoreScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.watch<AppState>();
    final p = app.profile;
    Widget tile(IconData icon, String title, String route, {String? subtitle, Color color = Brand.primary}) => ListTile(
          leading: Icon(icon, color: color),
          title: Text(title),
          subtitle: subtitle == null ? null : Text(subtitle),
          trailing: const Icon(Icons.chevron_right_rounded),
          onTap: () => context.push(route),
        );
    return Scaffold(
      appBar: AppBar(title: Text(s.navMore)),
      body: ListView(padding: const EdgeInsets.all(16), children: [
        Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 680),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Card(
                child: ListTile(
                  contentPadding: const EdgeInsets.all(14),
                  leading: CircleAvatar(
                    radius: 26,
                    backgroundColor: Brand.primaryTint,
                    child: Text(p == null || p.name(s.ar).isEmpty ? '?' : p.name(s.ar).characters.first, style: const TextStyle(color: Brand.primary, fontSize: 22, fontWeight: FontWeight.w700)),
                  ),
                  title: Text(p?.name(s.ar) ?? app.me?.name ?? '—', style: const TextStyle(fontWeight: FontWeight.w700)),
                  subtitle: Text([p?.nationalIdMasked, app.me?.userName].whereType<String>().join(' · '), textDirection: TextDirection.ltr),
                  trailing: const Icon(Icons.chevron_right_rounded),
                  onTap: () => context.push('/profile'),
                ),
              ),
              const SizedBox(height: 12),
              Card(
                child: Column(children: [
                  tile(Icons.badge_rounded, s.insuranceCard, '/insurance'),
                  tile(Icons.policy_rounded, s.benefits, '/insurance/policy'),
                  tile(Icons.luggage_rounded, s.tripsTitle, '/trips'),
                  tile(Icons.family_restroom_rounded, s.familyTitle, '/family'),
                  tile(Icons.contact_phone_rounded, s.contactsTitle, '/contacts'),
                ]),
              ),
              const SizedBox(height: 12),
              Card(
                child: Column(children: [
                  tile(Icons.local_hospital_rounded, s.nearbyHospitals, '/hospitals', color: Brand.emergency),
                  tile(Icons.account_balance_rounded, s.embassies, '/embassies'),
                  tile(Icons.dialpad_rounded, s.emergencyNumbers, '/numbers', color: Brand.emergency),
                  tile(Icons.tips_and_updates_rounded, s.safetyTips, '/safety', color: Brand.info),
                  tile(Icons.add_moderator_rounded, s.extraInsurance, '/insurance/extra', subtitle: s.futureBadge, color: Brand.warningText),
                ]),
              ),
              const SizedBox(height: 12),
              Card(
                child: Column(children: [
                  tile(Icons.location_on_rounded, s.locationSharing, '/settings/location', subtitle: s.locationPref(app.locationPreference)),
                  tile(Icons.car_crash_rounded, s.crashTitle, '/settings/crash'),
                  ListTile(
                    leading: const Icon(Icons.translate_rounded, color: Brand.primary),
                    title: Text(s.language),
                    trailing: SegmentedButton<String>(
                      segments: const [ButtonSegment(value: 'ar', label: Text('العربية')), ButtonSegment(value: 'en', label: Text('English'))],
                      selected: {app.locale},
                      showSelectedIcon: false,
                      onSelectionChanged: (v) => app.setLocale(v.first),
                    ),
                  ),
                  tile(Icons.privacy_tip_rounded, s.privacyTitle, '/privacy'),
                ]),
              ),
              const SizedBox(height: 12),
              Card(
                child: ExpansionTile(
                  leading: const Icon(Icons.info_outline_rounded, color: Brand.primary),
                  title: Text(s.about),
                  childrenPadding: const EdgeInsets.fromLTRB(16, 0, 16, 16),
                  children: [
                    Text(s.aboutBody, style: const TextStyle(height: 1.5)),
                    const SizedBox(height: 8),
                    Text('${s.version} 1.0.0 · ${app.config.apiBaseUrl}', textDirection: TextDirection.ltr, style: const TextStyle(color: Brand.muted, fontSize: 12)),
                  ],
                ),
              ),
              const SizedBox(height: 16),
              OutlinedButton.icon(
                style: OutlinedButton.styleFrom(foregroundColor: Brand.emergencyDark, side: const BorderSide(color: Brand.emergency)),
                onPressed: () async {
                  final pending = context.read<SosQueue>().items.length;
                  final ok = await confirmDialog(
                    context,
                    title: s.signOut,
                    body: pending == 0 ? s.signOutConfirm : '${s.signOutConfirm}\n\n${s.t('$pending unsent emergency request(s) on this device will be deleted.', 'سيتم حذف $pending من طلبات الطوارئ غير المرسلة على هذا الجهاز.')}',
                    destructive: true,
                    confirmLabel: s.signOut,
                  );
                  if (ok) await app.signOut();
                },
                icon: const Icon(Icons.logout_rounded),
                label: Text(s.signOut),
              ),
            ]),
          ),
        ),
      ]),
    );
  }
}
