import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';

import 'core/state/app_state.dart';
import 'l10n/strings.dart';
import 'router.dart';
import 'theme/app_theme.dart';
import 'widgets/common.dart';

final scaffoldMessengerKey = GlobalKey<ScaffoldMessengerState>();

class MaakomApp extends StatefulWidget {
  const MaakomApp({super.key, required this.app});
  final AppState app;

  @override
  State<MaakomApp> createState() => _MaakomAppState();
}

class _MaakomAppState extends State<MaakomApp> {
  late final GoRouter _router = buildRouter(widget.app);
  final List<StreamSubscription<dynamic>> _subs = [];

  @override
  void initState() {
    super.initState();
    _subs.add(widget.app.crashAlerts.listen((id) => _router.push('/crash/$id')));
    _subs.add(widget.app.toasts.listen(_showToast));
  }

  void _showToast(InAppToast t) {
    final s = S(widget.app.arabic);
    scaffoldMessengerKey.currentState?.showSnackBar(SnackBar(
      backgroundColor: t.severity == 'Critical' || t.severity == 'Error' ? Brand.emergencyDark : Brand.ink,
      duration: const Duration(seconds: 6),
      content: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text(t.title, style: const TextStyle(fontWeight: FontWeight.w700, color: Brand.white)),
        if ((t.body ?? '').isNotEmpty) Text(t.body!, maxLines: 3, overflow: TextOverflow.ellipsis, style: const TextStyle(color: Brand.white)),
      ]),
      action: t.caseId == null ? null : SnackBarAction(label: s.openCase, textColor: Brand.gold, onPressed: () => _router.push('/cases/${t.caseId}')),
    ));
  }

  @override
  void dispose() {
    for (final s in _subs) {
      s.cancel();
    }
    _router.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return MultiProvider(
      providers: [
        ChangeNotifierProvider<AppState>.value(value: widget.app),
        ChangeNotifierProvider.value(value: widget.app.sos),
      ],
      child: Consumer<AppState>(
        builder: (context, app, _) => MaterialApp.router(
          title: '${Brand.nameAr} ${Brand.nameEn}',
          debugShowCheckedModeBanner: false,
          scaffoldMessengerKey: scaffoldMessengerKey,
          routerConfig: _router,
          locale: Locale(app.locale),
          supportedLocales: S.locales,
          localizationsDelegates: const [
            GlobalMaterialLocalizations.delegate,
            GlobalWidgetsLocalizations.delegate,
            GlobalCupertinoLocalizations.delegate,
          ],
          theme: AppTheme.build(arabic: app.arabic),
          builder: (context, child) => DemoFrame(child: child ?? const SizedBox.shrink()),
        ),
      ),
    );
  }
}

/// Persistent demonstration banner above every screen (also above dialogs' host navigator).
class DemoFrame extends StatelessWidget {
  const DemoFrame({super.key, required this.child});
  final Widget child;

  @override
  Widget build(BuildContext context) {
    return Column(children: [
      const DemoBanner(),
      Expanded(child: MediaQuery.removePadding(context: context, removeTop: true, child: child)),
    ]);
  }
}
