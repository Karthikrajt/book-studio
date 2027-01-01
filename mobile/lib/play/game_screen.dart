import 'dart:async';
import 'dart:math';

import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../books/book_screen.dart';
import '../books/shelf.dart';
import '../data/library.dart';
import '../data/remote_settings.dart';
import '../l10n/words.dart';
import '../listen/ears.dart';
import '../listen/listening.dart';
import '../look/look.dart';
import '../parts/part.dart';
import 'choose_view.dart';
import 'find_view.dart';
import 'game.dart';
import 'looks.dart';
import 'maze_view.dart';
import 'memory_view.dart';
import 'my_games.dart';
import 'put_view.dart';
import 'rules.dart';

/// Plays one game, or the games of a challenge one after the other.
class GameScreen extends StatelessWidget {
  const GameScreen({super.key, required this.id, this.random});

  final String id;

  /// Only set by tests.
  final Random? random;

  @override
  Widget build(BuildContext context) => Scaffold(
    backgroundColor: Part.play.ground,
    body: SafeArea(
      child: _Loaded(
        id: id,
        builder: (game) => game.kind == GameKind.challenge
            ? _Challenge(game: game, random: random ?? Random())
            : _Alone(game: game, random: random ?? Random()),
      ),
    ),
  );
}

/// Gets a game from the phone or the server. What was begun stays as it is, whatever the owner changes meanwhile.
class _Loaded extends StatefulWidget {
  const _Loaded({super.key, required this.id, required this.builder});

  final String id;
  final Widget Function(Game) builder;

  @override
  State<_Loaded> createState() => _LoadedState();
}

class _LoadedState extends State<_Loaded> {
  late final Kept<Game> _game;
  Game? _open;

  @override
  void initState() {
    super.initState();
    _game = context.read<Library>().game(widget.id)..refresh();
  }

  @override
  void dispose() {
    _game.close();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => BlocBuilder<Kept<Game>, Shown<Game>>(
    bloc: _game,
    builder: (context, shown) {
      if ((_open ??= shown.what) case final game?) return widget.builder(game);
      if (!shown.gone && !shown.offline) return const SizedBox();
      final words = Words.of(context);
      return Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Padding(
            padding: const EdgeInsets.all(8),
            child: RoundButton(
              icon: Icons.arrow_back_rounded,
              name: words.back,
              onPressed: () => leave(context, Part.play),
            ),
          ),
          Padding(
            padding: const EdgeInsets.all(24),
            child: shown.gone
                ? Text(
                    words.gameGone,
                    style: Theme.of(context).textTheme.bodyLarge,
                  )
                : OfflineNote(
                    text: words.noGamesYet,
                    onTry: () => _game.refresh(now: true),
                  ),
          ),
        ],
      );
    },
  );
}

class _Alone extends StatefulWidget {
  const _Alone({required this.game, required this.random});

  final Game game;
  final Random random;

  @override
  State<_Alone> createState() => _AloneState();
}

class _AloneState extends State<_Alone> {
  int _times = 0;
  int? _stars;

  @override
  Widget build(BuildContext context) => switch (_stars) {
    final stars? => _WellDone(
      stars: stars,
      onAgain: () => setState(() {
        _times++;
        _stars = null;
      }),
    ),
    null => GameRound(
      key: ValueKey(_times),
      game: widget.game,
      random: widget.random,
      onDone: (stars) => setState(() => _stars = stars),
    ),
  };
}

class _Challenge extends StatefulWidget {
  const _Challenge({required this.game, required this.random});

  final Game game;
  final Random random;

  @override
  State<_Challenge> createState() => _ChallengeState();
}

class _ChallengeState extends State<_Challenge> {
  int _at = 0, _sum = 0, _times = 0;

  void _done(int stars) {
    setState(() {
      _at++;
      _sum += stars;
    });
    if (_at == widget.game.games.length) {
      context.read<MyGames>().won(widget.game.id, _stars);
    }
  }

  int get _stars => (_sum / widget.game.games.length).round().clamp(1, 3);

  @override
  Widget build(BuildContext context) {
    final games = widget.game.games;
    if (_at >= games.length) {
      return _WellDone(
        stars: _stars,
        onAgain: () => setState(() {
          _times++;
          _at = _sum = 0;
        }),
      );
    }
    return _Loaded(
      key: ValueKey((_times, _at)),
      id: games[_at].id,
      builder: (game) => GameRound(
        game: game,
        random: widget.random,
        title: Words.of(context).gameOf(_at + 1, games.length),
        onDone: _done,
      ),
    );
  }
}

/// One game from its first touch to the last, with what to do above it.
class GameRound extends StatefulWidget {
  const GameRound({
    super.key,
    required this.game,
    required this.random,
    required this.onDone,
    this.title,
  });

  final Game game;
  final Random random;
  final String? title;
  final ValueChanged<int> onDone;

  @override
  State<GameRound> createState() => _GameRoundState();
}

class _GameRoundState extends State<GameRound> {
  late final Ears _ears = context.read<ListenPlayer>().ears;
  Play? _play;
  bool _over = false;
  String _said = '';

  Game get _game => widget.game;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_play == null) {
      _play = _begin()..addListener(_look);
      WidgetsBinding.instance.addPostFrameCallback((_) => _look());
    }
  }

  @override
  void dispose() {
    _play?.dispose();
    unawaited(_ears.hushSaying());
    super.dispose();
  }

  Play _begin() {
    final random = widget.random;
    final make = Questions(_game.level, random);
    return switch (_game.kind) {
      GameKind.jigsaw => PutPlay(
        [for (var i = 0; i < _game.across * _game.across; i++) i],
        _game.across * _game.across,
        random,
      ),
      GameKind.pictures || GameKind.words => PutPlay(
        [for (var i = 0; i < _game.things.length; i++) i],
        _game.things.length,
        random,
      ),
      GameKind.sort => PutPlay(
        [for (final t in _game.things) t.place],
        _game.places.length,
        random,
      ),
      GameKind.memory => MemoryPlay(_game.things.length, random),
      GameKind.hidden => FindPlay(_game.hidden.length),
      GameKind.maze => () {
        final (short, long) = const [(5, 6), (7, 9), (9, 12)][_game.level - 1];
        final size = MediaQuery.sizeOf(context);
        return size.width > size.height
            ? MazePlay(long, short, random)
            : MazePlay(short, long, random);
      }(),
      GameKind.counting => ChoosePlay(make.counting(_game.rounds)),
      GameKind.numbers => ChoosePlay(make.numbers(_game.rounds)),
      GameKind.letters => ChoosePlay(
        make.letters(_game.rounds, tamil: _game.language == 'Tamil'),
      ),
      GameKind.shapes => ChoosePlay(make.shapes(_game.rounds)),
      GameKind.colours => ChoosePlay(make.colors(_game.rounds)),
      GameKind.quiz || GameKind.challenge => ChoosePlay([
        for (final (i, q) in _game.questions.indexed)
          () {
            final order = [for (var a = 0; a < q.answers.length; a++) a]
              ..shuffle(random);
            return Question(
              Ask.own,
              [for (final a in order) Choice(word: q.answers[a])],
              order.indexOf(0),
              about: q.text,
              picture: i,
            );
          }(),
      ]),
    };
  }

  /// What the child has to do now: the question, or the game's one sentence.
  String _todo(Words words) => switch (_play) {
    final ChoosePlay play => askedIn(play.now, words),
    _ => _game.kind.todo(words) ?? '',
  };

  /// After each move: a new question is said, and the last move ends the game.
  void _look() {
    if (!mounted || _over) return;
    if (_play!.solved) {
      _over = true;
      unawaited(_ears.ding(Ding.done));
      unawaited(context.read<MyGames>().won(_game.id, _play!.stars));
      // The child sees the finished thing for a moment.
      Timer(const Duration(milliseconds: 1100), () {
        if (mounted) widget.onDone(_play!.stars);
      });
      return;
    }
    final now = _play is ChoosePlay ? '${(_play! as ChoosePlay).at}' : 'all';
    if (_said != now) {
      _said = now;
      // A screen reader says it by itself.
      if (!MediaQuery.accessibleNavigationOf(context)) _say();
    }
  }

  void _say() {
    if (!context.read<SettingsCubit>().state.phoneVoice) return;
    final own = _game.kind == GameKind.quiz ? _game.language : null;
    final tamil = Localizations.localeOf(context).languageCode == 'ta';
    unawaited(
      _ears.say(_todo(Words.of(context)), own ?? (tamil ? 'Tamil' : 'English')),
    );
  }

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final text = Theme.of(context).textTheme;
    final play = _play!;
    return ListenableBuilder(
      listenable: play,
      builder: (context, _) => Column(
        children: [
          Padding(
            padding: const EdgeInsets.all(8),
            child: Row(
              children: [
                RoundButton(
                  icon: Icons.arrow_back_rounded,
                  name: words.back,
                  onPressed: () => leave(context, Part.play),
                ),
                Expanded(
                  child: Text(
                    widget.title ?? _game.name,
                    textAlign: TextAlign.center,
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                    style: text.labelLarge,
                  ),
                ),
                if (context.select((SettingsCubit s) => s.state.phoneVoice))
                  RoundButton(
                    icon: Icons.volume_up_rounded,
                    name: words.sayAgain,
                    onPressed: _say,
                  ),
                const SizedBox(width: 8),
                _Help(onPressed: play.solved ? null : play.hint),
              ],
            ),
          ),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 16),
            child: Semantics(
              liveRegion: true,
              header: true,
              child: Text(
                _todo(words),
                textAlign: TextAlign.center,
                style: text.titleLarge,
              ),
            ),
          ),
          Expanded(
            child: Padding(
              padding: const EdgeInsets.fromLTRB(16, 12, 16, 16),
              child: switch (play) {
                final PutPlay play => PutView(
                  game: _game,
                  play: play,
                  ears: _ears,
                ),
                final MemoryPlay play => MemoryView(
                  game: _game,
                  play: play,
                  ears: _ears,
                ),
                final ChoosePlay play => ChooseView(
                  game: _game,
                  play: play,
                  ears: _ears,
                ),
                final FindPlay play => FindView(
                  game: _game,
                  play: play,
                  ears: _ears,
                ),
                final MazePlay play => MazeView(play: play),
                _ => const SizedBox(),
              },
            ),
          ),
        ],
      ),
    );
  }
}

/// One of the children helps.
class _Help extends StatelessWidget {
  const _Help({required this.onPressed});

  final VoidCallback? onPressed;

  @override
  Widget build(BuildContext context) => IconButton.filled(
    onPressed: onPressed,
    tooltip: Words.of(context).hint,
    padding: EdgeInsets.zero,
    style: IconButton.styleFrom(
      backgroundColor: Hue.yellow,
      disabledBackgroundColor: Hue.yellow,
      fixedSize: const Size.square(touch),
      side: const BorderSide(color: Hue.line, width: 3),
    ),
    icon: const ClipOval(
      child: Image(
        image: AssetImage('assets/pictures/friend-boy.webp'),
        width: 50,
        height: 50,
        fit: BoxFit.cover,
        alignment: Alignment.topCenter,
        excludeFromSemantics: true,
      ),
    ),
  );
}

class _WellDone extends StatelessWidget {
  const _WellDone({required this.stars, required this.onAgain});

  final int stars;
  final VoidCallback onAgain;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final wide =
        MediaQuery.sizeOf(context).width > MediaQuery.sizeOf(context).height;
    final children = ExcludeSemantics(
      child: Image.asset(
        'assets/pictures/brothers.webp',
        height: MediaQuery.sizeOf(context).height * (wide ? .7 : .36),
      ),
    );
    final rest = Column(
      mainAxisSize: MainAxisSize.min,
      spacing: 16,
      children: [
        Semantics(
          liveRegion: true,
          header: true,
          child: Text(
            words.gameDone,
            textAlign: TextAlign.center,
            style: Theme.of(context).textTheme.headlineMedium,
          ),
        ),
        Stars(stars, size: 64),
        FilledButton.icon(
          onPressed: onAgain,
          icon: const Icon(Icons.replay_rounded),
          label: Text(words.playAgain),
        ),
        FilledButton.icon(
          onPressed: () => context.go(Part.play.path),
          style: FilledButton.styleFrom(
            backgroundColor: Hue.paper,
            foregroundColor: Hue.line,
          ),
          icon: const Icon(Icons.extension_rounded),
          label: Text(words.moreGames),
        ),
      ],
    );
    return Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(24),
        child: wide
            ? Row(
                mainAxisAlignment: MainAxisAlignment.center,
                spacing: 32,
                children: [
                  Flexible(child: children),
                  Flexible(child: rest),
                ],
              )
            : Column(spacing: 16, children: [children, rest]),
      ),
    );
  }
}
