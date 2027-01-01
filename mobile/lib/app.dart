import 'dart:async';

import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import 'books/book_screen.dart';
import 'books/books_screen.dart';
import 'books/reader_screen.dart';
import 'data/library.dart';
import 'data/my_shelf.dart';
import 'data/remote_settings.dart';
import 'data/session.dart';
import 'draw/artworks.dart';
import 'draw/canvas_screen.dart';
import 'draw/pages_screen.dart';
import 'grownups/gate_screen.dart';
import 'l10n/words.dart';
import 'listen/listen_screen.dart';
import 'listen/listening.dart';
import 'look/crayon_box.dart';
import 'look/look.dart';
import 'parts/home_screen.dart';
import 'parts/part.dart';
import 'parts/part_screen.dart';
import 'play/game_screen.dart';
import 'play/my_games.dart';
import 'play/play_screen.dart';

/// The whole app. [locale] is only set by tests; otherwise the phone's language counts.
class KidsApp extends StatefulWidget {
  const KidsApp({
    super.key,
    required this.settings,
    required this.session,
    required this.library,
    required this.shelf,
    required this.player,
    required this.artworks,
    required this.games,
    this.locale,
  });

  final SettingsCubit settings;
  final SessionCubit session;
  final Library library;
  final MyShelf shelf;
  final ListenPlayer player;
  final Artworks artworks;
  final MyGames games;

  final Locale? locale;

  @override
  State<KidsApp> createState() => _KidsAppState();
}

class _KidsAppState extends State<KidsApp> {
  final GoRouter _ways = _routes();
  late final _life = AppLifecycleListener(
    onResume: () {
      widget.settings.refresh();
      widget.library.home.refresh();
      _tell();
    },
  );

  @override
  void initState() {
    super.initState();
    _life;
    _session = widget.session.stream
        .map((s) => s.signedIn)
        .distinct()
        .listen((signedIn) => signedIn ? _tell() : null);
    _tell();
  }

  late final StreamSubscription<void> _session;

  /// The other phones of the account, and the day's sums. Neither is ever waited for.
  void _tell() {
    unawaited(widget.shelf.sync(widget.session, widget.games));
    unawaited(widget.shelf.sendSums());
  }

  @override
  void dispose() {
    _life.dispose();
    _session.cancel();
    _ways.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => MultiBlocProvider(
    providers: [
      RepositoryProvider.value(value: widget.library),
      BlocProvider.value(value: widget.settings),
      BlocProvider.value(value: widget.session),
      BlocProvider.value(value: widget.shelf),
      BlocProvider.value(value: widget.player),
      BlocProvider.value(value: widget.artworks),
      BlocProvider.value(value: widget.games),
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
    GoRoute(
      path: '/book/:id',
      builder: (context, state) => BookScreen(id: state.pathParameters['id']!),
    ),
    GoRoute(
      path: '/read/:id',
      builder: (context, state) => ReaderScreen(
        key: state.pageKey,
        id: state.pathParameters['id']!,
        page: int.tryParse(state.uri.queryParameters['page'] ?? '') ?? 1,
      ),
    ),
    GoRoute(
      path: '/pages/:id',
      builder: (context, state) => PagesScreen(id: state.pathParameters['id']!),
    ),
    GoRoute(
      path: '/canvas/:id/:page',
      builder: (context, state) => CanvasScreen(
        key: state.pageKey,
        book: state.pathParameters['id']!,
        page: int.tryParse(state.pathParameters['page']!) ?? 1,
      ),
    ),
    GoRoute(
      path: '/game/:id',
      builder: (context, state) =>
          GameScreen(key: state.pageKey, id: state.pathParameters['id']!),
    ),
    GoRoute(
      path: '/hear/:id',
      builder: (context, state) => ListenScreen(
        key: state.pageKey,
        id: state.pathParameters['id']!,
        page: int.tryParse(state.uri.queryParameters['page'] ?? ''),
      ),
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
            pageBuilder: (context, state) => _page(context, switch (part) {
              Part.stories ||
              Part.colour ||
              Part.listen => BooksScreen(key: ValueKey(part), part: part),
              Part.play => const PlayScreen(),
              _ => PartScreen(part: part),
            }),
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
