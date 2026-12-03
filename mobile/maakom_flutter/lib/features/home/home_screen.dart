import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/realtime/realtime_service.dart';
import '../../core/state/app_state.dart';
import '../../core/util/format.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';
import '../cases/case_widgets.dart';
import '../insurance/insurance_card_view.dart';
import '../sos/sos_status.dart';
import 'sos_button.dart';

class HomeScreen extends StatelessWidget {
  const HomeScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.watch<AppState>();
    final profile = app.profile;
    final trip = profile?.currentTrip;
    final abroad = trip?.isAbroad == true;
    final number = app.localEmergencyNumber;

    return Scaffold(
      appBar: AppBar(
        titleSpacing: 16,
        title: Row(children: [
          const BrandMark(size: 34),
          const SizedBox(width: 10),
          Text(s.appName, style: const TextStyle(color: Brand.primary)),
        ]),
        actions: [
          const _LiveDot(),
          IconButton(
            tooltip: s.language,
            onPressed: () => app.setLocale(app.arabic ? 'en' : 'ar'),
            icon: const Icon(Icons.translate_rounded),
          ),
          IconButton(
            tooltip: s.notificationsTitle,
            onPressed: () => context.go('/inbox'),
            icon: Badge(
              isLabelVisible: app.unreadNotifications > 0,
              label: Text('${app.unreadNotifications}'),
              child: const Icon(Icons.notifications_none_rounded),
            ),
          ),
          const SizedBox(width: 4),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: () => app.refreshHome(),
        child: LayoutBuilder(builder: (context, c) {
          final wide = c.maxWidth > 900;
          final left = <Widget>[
            _Greeting(name: profile?.firstName(s.ar), trip: trip, abroad: abroad),
            if (app.homeCachedAt != null) ...[const SizedBox(height: 12), OfflineNote(text: '${s.offlineCached} · ${s.savedAt(s.relative(app.homeCachedAt!))}')],
            if (app.homeError != null && profile == null) ...[
              const SizedBox(height: 12),
              StateView.error(app.homeError!, onRetry: () => app.refreshHome(), compact: true),
            ],
            const SizedBox(height: 12),
            const SosQueuePanel(),
            Center(child: SosButton(onPressed: () => context.push('/sos'))),
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: 8),
              child: Text(s.lifeDangerGuidance(number),
                  textAlign: TextAlign.center, style: const TextStyle(color: Brand.emergencyDark, fontWeight: FontWeight.w600, height: 1.4)),
            ),
            const SizedBox(height: 12),
            _EmergencyContacts(number: number, countryCode: app.currentCountryCode),
            if (app.activeCase != null) ...[
              const SizedBox(height: 16),
              ActiveCaseCard(summary: app.activeCase!, onTap: () => context.push('/cases/${app.activeCase!.id}')),
            ],
          ];
          final right = <Widget>[
            if (app.card != null) ...[
              Semantics(header: true, child: Text(s.insuranceCard, style: Theme.of(context).textTheme.titleMedium)),
              const SizedBox(height: 8),
              InsuranceCardView(card: app.card!, flippable: false, onTap: () => context.push('/insurance')),
              CardStatusHint(card: app.card!),
            ] else if (app.homeLoading)
              StateView.loading(compact: true),
            const SizedBox(height: 20),
            Semantics(header: true, child: Text(s.quickLinks, style: Theme.of(context).textTheme.titleMedium)),
            const SizedBox(height: 8),
            _ServicesGrid(app: app),
          ];
          final content = wide
              ? Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: left)),
                  const SizedBox(width: 24),
                  Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: right)),
                ])
              : Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [...left, const SizedBox(height: 20), ...right]);
          return ListView(
            padding: const EdgeInsets.fromLTRB(16, 4, 16, 24),
            children: [Center(child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 1200), child: content))],
          );
        }),
      ),
    );
  }
}

class _Greeting extends StatelessWidget {
  const _Greeting({required this.name, required this.trip, required this.abroad});
  final String? name;
  final TravelRecord? trip;
  final bool abroad;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Container(
      padding: const EdgeInsets.all(18),
      decoration: BoxDecoration(gradient: Brand.gradient, borderRadius: BorderRadius.circular(20)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text(name == null ? s.tagline : s.greeting(name!), style: const TextStyle(color: Brand.white, fontSize: 20, fontWeight: FontWeight.w700)),
        const SizedBox(height: 8),
        Row(children: [
          Icon(abroad ? Icons.flight_takeoff_rounded : Icons.home_rounded, color: Brand.white.withValues(alpha: 0.9), size: 20),
          const SizedBox(width: 8),
          Expanded(
            child: Text(
              abroad
                  ? '${s.currentlyIn(trip!.name(s.ar))}${trip!.city == null ? '' : ' · ${trip!.city}'} · ${s.since(Fmt.date(trip!.departedAt, s))}'
                  : s.inKingdom,
              style: TextStyle(color: Brand.white.withValues(alpha: 0.92)),
            ),
          ),
        ]),
      ]),
    );
  }
}

class _EmergencyContacts extends StatelessWidget {
  const _EmergencyContacts({required this.number, required this.countryCode});
  final String number;
  final String? countryCode;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Row(children: [
      Expanded(
        child: OutlinedButton.icon(
          style: OutlinedButton.styleFrom(foregroundColor: Brand.emergency, side: const BorderSide(color: Brand.emergency)),
          onPressed: () => showDemoCallDialog(context, number),
          icon: const Icon(Icons.phone_in_talk_rounded),
          label: Text(s.localEmergency(number), overflow: TextOverflow.ellipsis),
        ),
      ),
      const SizedBox(width: 10),
      Expanded(
        child: OutlinedButton.icon(
          onPressed: () => context.push(countryCode == null ? '/embassies' : '/embassies?country=$countryCode'),
          icon: const Icon(Icons.account_balance_rounded),
          label: Text(s.embassyLabel, overflow: TextOverflow.ellipsis),
        ),
      ),
    ]);
  }
}

class _ServicesGrid extends StatelessWidget {
  const _ServicesGrid({required this.app});
  final AppState app;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final tiles = [
      ActionTile(icon: Icons.local_hospital_rounded, label: s.nearbyHospitals, color: Brand.emergency, onTap: () => context.push('/hospitals')),
      ActionTile(icon: Icons.account_balance_rounded, label: s.embassies, onTap: () => context.push('/embassies')),
      ActionTile(icon: Icons.assignment_rounded, label: s.navCases, onTap: () => context.go('/my-cases')),
      ActionTile(icon: Icons.policy_rounded, label: s.benefits, onTap: () => context.push('/insurance/policy')),
      ActionTile(icon: Icons.dialpad_rounded, label: s.emergencyNumbers, color: Brand.emergency, onTap: () => context.push('/numbers')),
      ActionTile(icon: Icons.tips_and_updates_rounded, label: s.safetyTips, color: Brand.info, onTap: () => context.push('/safety')),
      ActionTile(icon: Icons.luggage_rounded, label: s.registerTrip, onTap: () => context.push('/trips')),
      ActionTile(icon: Icons.add_moderator_rounded, label: s.extraInsurance, color: Brand.warningText, onTap: () => context.push('/insurance/extra')),
    ];
    return LayoutBuilder(builder: (context, c) {
      final cols = c.maxWidth > 560 ? 4 : 3;
      return GridView.count(
        crossAxisCount: cols,
        shrinkWrap: true,
        physics: const NeverScrollableScrollPhysics(),
        mainAxisSpacing: 10,
        crossAxisSpacing: 10,
        childAspectRatio: 0.95,
        children: tiles,
      );
    });
  }
}

class _LiveDot extends StatelessWidget {
  const _LiveDot();
  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.read<AppState>();
    return ValueListenableBuilder<RealtimeStatus>(
      valueListenable: app.realtime.status,
      builder: (context, st, _) {
        final (color, label) = switch (st) {
          RealtimeStatus.connected => (const Color(0xFF2EAF6F), s.liveConnected),
          RealtimeStatus.connecting || RealtimeStatus.reconnecting => (Brand.warning, s.liveReconnecting),
          RealtimeStatus.disconnected => (Brand.neutral, s.liveOffline),
        };
        return Tooltip(
          message: label,
          child: Semantics(
            label: label,
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: 8),
              child: Container(width: 10, height: 10, decoration: BoxDecoration(color: color, shape: BoxShape.circle)),
            ),
          ),
        );
      },
    );
  }
}
