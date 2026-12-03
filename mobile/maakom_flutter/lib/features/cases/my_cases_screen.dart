import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../widgets/common.dart';
import 'case_widgets.dart';

/// Own cases plus cases of family members the citizen is authorised to follow.
class MyCasesScreen extends StatefulWidget {
  const MyCasesScreen({super.key});

  @override
  State<MyCasesScreen> createState() => _MyCasesScreenState();
}

class _MyCasesScreenState extends State<MyCasesScreen> {
  late Future<List<CaseSummary>> _future = _load();

  Future<List<CaseSummary>> _load() => context.read<AppState>().api.myCases(max: 100);

  Future<void> _refresh() async {
    setState(() => _future = _load());
    await _future;
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final app = context.watch<AppState>();
    final myNames = {app.profile?.fullNameEn, app.profile?.fullNameAr, app.me?.name}.whereType<String>().toSet();
    return Scaffold(
      appBar: AppBar(title: Text(s.navCases), actions: [IconButton(onPressed: _refresh, tooltip: s.refresh, icon: const Icon(Icons.refresh_rounded))]),
      body: RefreshIndicator(
        onRefresh: _refresh,
        child: FutureBuilder<List<CaseSummary>>(
          future: _future,
          builder: (context, snap) {
            if (snap.connectionState != ConnectionState.done) return ListView(children: [StateView.loading()]);
            if (snap.hasError) return ListView(children: [StateView.error(snap.error!, onRetry: _refresh)]);
            final items = snap.data!;
            if (items.isEmpty) return ListView(children: [StateView.empty(s.noCases, icon: Icons.assignment_outlined)]);
            final active = items.where((c) => c.isActive).toList();
            final past = items.where((c) => !c.isActive).toList();
            Widget tile(CaseSummary c) => Padding(
                  padding: const EdgeInsets.only(bottom: 10),
                  child: CaseListTile(
                    summary: c,
                    isFamily: app.profile != null && c.patientDisplayName != null && !myNames.contains(c.patientDisplayName) && (app.profile!.followedCitizens.isNotEmpty),
                    onTap: () => context.push('/cases/${c.id}'),
                  ),
                );
            return ListView(padding: const EdgeInsets.all(16), children: [
              Center(
                child: ConstrainedBox(
                  constraints: const BoxConstraints(maxWidth: 820),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    if (active.isNotEmpty) ...[
                      Text(s.activeCase, style: Theme.of(context).textTheme.titleMedium),
                      const SizedBox(height: 8),
                      ...active.map(tile),
                      const SizedBox(height: 8),
                    ],
                    if (past.isNotEmpty) ...[
                      Text(s.t('Previous cases', 'الحالات السابقة'), style: Theme.of(context).textTheme.titleMedium),
                      const SizedBox(height: 8),
                      ...past.map(tile),
                    ],
                  ]),
                ),
              ),
            ]);
          },
        ),
      ),
    );
  }
}
