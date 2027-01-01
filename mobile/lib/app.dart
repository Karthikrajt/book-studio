import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import 'data/remote_settings.dart';
import 'data/session.dart';
import 'grownups/gate_screen.dart';
import 'l10n/words.dart';
import 'look/crayon_box.dart';
import 'look/look.dart';
import 'parts/home_screen.dart';
import 'parts/part.dart';
import 'parts/part_screen.dart';

/// The whole app. [locale] is only set by tests; otherwise the phone's language counts.
class KidsApp extends StatefulWidget {
  const KidsApp({
    super.key,
    required this.settings,
    required this.session,
    this.locale,
  });

  final SettingsCubit settings;
  final SessionCubit session;

  final Locale? locale;

  @override
  State<KidsApp> createState() => _KidsAppState();
}

class _KidsAppState extends State<KidsApp> {
  final GoRouter _ways = _routes();
  late final _life = AppLifecycleListener(onResume: widget.settings.refresh);

  @override
  void initState() {
    super.initState();
    _life;
  }

  @override
  void dispose() {
    _life.dispose();
    _ways.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => MultiBlocProvider(
    providers: [
      BlocProvider.value(value: widget.settings),
      BlocProvider.value(value: widget.session),
    ],
    child: MaterialApp.router(
      onGenerateTitle: (context) => Words.of(context).appName,
      debugShowCheckedModeBanner: false,
      theme: kidsTheme(),
      locale: widget.locale,
      localizationsDelegates: Words.localizationsDelegates,
      supportedLocales: Words.supportedLocales,
      routerConfig: _ways,
    ),
  );
}

GoRouter _routes() => GoRouter(
  initialLocation: '/',
  // An address nobody knows, such as an old link, opens home.
  onException: (context, state, router) => router.go('/'),
  routes: [
    GoRoute(
      path: '/grown-ups',
      builder: (context, state) => const GateScreen(),
    ),
    ShellRoute(
      builder: (context, state, child) => PopScope(
        // The phone's back key leads home first, and only from there out of the app.
        canPop: state.uri.path == '/',
        onPopInvokedWithResult: (left, _) => left ? null : context.go('/'),
        child: Scaffold(
          backgroundColor: Hue.paper,
          // The page's own colour goes on behind the crayons.
          extendBody: true,
          body: child,
          bottomNavigationBar: CrayonBox(
            chosen: Part.of(state.uri.path),
            onChoose: (part) => context.go(part.path),
          ),
        ),
      ),
      routes: [
        GoRoute(
          path: '/',
          pageBuilder: (context, state) => _page(context, const HomeScreen()),
        ),
        for (final part in Part.values)
          GoRoute(
            path: part.path,
            pageBuilder: (context, state) =>
                _page(context, PartScreen(part: part)),
          ),
      ],
    ),
  ],
);

/// A short fade between the parts, and none at all when the phone asks for less movement.
Page<void> _page(BuildContext context, Widget child) => CustomTransitionPage(
  transitionDuration: MediaQuery.disableAnimationsOf(context)
      ? Duration.zero
      : const Duration(milliseconds: 180),
  transitionsBuilder: (context, animation, _, child) =>
      FadeTransition(opacity: animation, child: child),
  child: child,
);
