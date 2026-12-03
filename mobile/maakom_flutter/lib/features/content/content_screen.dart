import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import '../../core/models/models.dart';
import '../../core/state/app_state.dart';
import '../../l10n/strings.dart';
import '../../theme/app_theme.dart';
import '../../widgets/common.dart';

/// Awareness / safety content and FAQ.
class ContentScreen extends StatefulWidget {
  const ContentScreen({super.key});

  @override
  State<ContentScreen> createState() => _ContentScreenState();
}

class _ContentScreenState extends State<ContentScreen> {
  late Future<List<ContentArticle>> _future = context.read<AppState>().api.content();

  IconData _icon(String? name) => switch (name) {
        'luggage' => Icons.luggage_rounded,
        'phone' || 'call' => Icons.phone_in_talk_rounded,
        'shield' => Icons.shield_rounded,
        'medical' || 'health' => Icons.medical_services_rounded,
        'location' || 'map' => Icons.location_on_rounded,
        'passport' || 'id' => Icons.badge_rounded,
        _ => Icons.lightbulb_rounded,
      };

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return DefaultTabController(
      length: 2,
      child: Scaffold(
        appBar: AppBar(title: Text(s.safetyTips), bottom: TabBar(tabs: [Tab(text: s.awareness), Tab(text: s.faq)])),
        body: FutureBuilder<List<ContentArticle>>(
          future: _future,
          builder: (context, snap) {
            if (snap.connectionState != ConnectionState.done) return StateView.loading();
            if (snap.hasError) return StateView.error(snap.error!, onRetry: () => setState(() => _future = context.read<AppState>().api.content()));
            final all = List.of(snap.data!)..sort((a, b) => a.sortOrder.compareTo(b.sortOrder));
            final awareness = all.where((a) => a.type == 'Awareness').toList();
            final faq = all.where((a) => a.type == 'Faq').toList();
            return TabBarView(children: [
              awareness.isEmpty
                  ? StateView.empty(s.noContent)
                  : ListView.separated(
                      padding: const EdgeInsets.all(16),
                      itemCount: awareness.length,
                      separatorBuilder: (_, _) => const SizedBox(height: 10),
                      itemBuilder: (context, i) {
                        final a = awareness[i];
                        return Card(
                          child: Padding(
                            padding: const EdgeInsets.all(16),
                            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                              Container(
                                padding: const EdgeInsets.all(10),
                                decoration: BoxDecoration(color: Brand.primaryTint, borderRadius: BorderRadius.circular(12)),
                                child: Icon(_icon(a.icon), color: Brand.primary),
                              ),
                              const SizedBox(width: 12),
                              Expanded(
                                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                                  Text(pick(s.ar, a.titleAr, a.titleEn), style: Theme.of(context).textTheme.titleMedium),
                                  const SizedBox(height: 4),
                                  Text(pick(s.ar, a.bodyAr, a.bodyEn), style: const TextStyle(height: 1.5)),
                                ]),
                              ),
                            ]),
                          ),
                        );
                      },
                    ),
              faq.isEmpty
                  ? StateView.empty(s.noContent)
                  : ListView(padding: const EdgeInsets.all(16), children: [
                      Card(
                        child: Column(children: [
                          for (final a in faq)
                            ExpansionTile(
                              title: Text(pick(s.ar, a.titleAr, a.titleEn), style: const TextStyle(fontWeight: FontWeight.w600)),
                              childrenPadding: const EdgeInsets.fromLTRB(16, 0, 16, 16),
                              expandedCrossAxisAlignment: CrossAxisAlignment.start,
                              children: [Text(pick(s.ar, a.bodyAr, a.bodyEn), style: const TextStyle(height: 1.5))],
                            ),
                        ]),
                      ),
                    ]),
            ]);
          },
        ),
      ),
    );
  }
}
