import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../books/shelf.dart';
import '../data/library.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../parts/part.dart';
import '../parts/part_screen.dart';
import 'game.dart';
import 'looks.dart';
import 'my_games.dart';

/// All games, and the stars won in each.
class PlayScreen extends StatefulWidget {
  const PlayScreen({super.key});

  @override
  State<PlayScreen> createState() => _PlayScreenState();
}

class _PlayScreenState extends State<PlayScreen> {
  late final _games = context.read<Library>().games;

  @override
  void initState() {
    super.initState();
    _games.refresh();
  }

  @override
  Widget build(BuildContext context) {
    const part = Part.play;
    final words = Words.of(context);
    final safe = MediaQuery.paddingOf(context);
    return BlocBuilder<Kept<List<GameCard>>, Shown<List<GameCard>>>(
      bloc: _games,
      builder: (context, shown) {
        final games = shown.what ?? const <GameCard>[];
        if (shown.what != null && games.isEmpty) {
          return const PartScreen(part: part);
        }
        return ColoredBox(
          color: part.ground,
          child: CustomScrollView(
            slivers: [
              SliverPadding(
                padding: EdgeInsets.fromLTRB(16, 16 + safe.top, 16, 16),
                sliver: SliverList.list(
                  children: [
                    SizedBox(
                      height: touch,
                      child: Align(
                        alignment: AlignmentDirectional.centerStart,
                        child: Semantics(
                          header: true,
                          child: Text(
                            part.title(words),
                            style: Theme.of(context).textTheme.headlineMedium,
                          ),
                        ),
                      ),
                    ),
                    if (shown.offline)
                      OfflineNote(
                        text: games.isEmpty ? words.noGamesYet : words.offline,
                        onTry: () => _games.refresh(now: true),
                      ),
                  ],
                ),
              ),
              SliverPadding(
                padding: EdgeInsets.fromLTRB(16, 0, 16, 24 + safe.bottom),
                sliver: SliverGrid.builder(
                  gridDelegate: SliverGridDelegateWithMaxCrossAxisExtent(
                    maxCrossAxisExtent: 220,
                    mainAxisSpacing: 16,
                    crossAxisSpacing: 16,
                    mainAxisExtent:
                        184 + MediaQuery.textScalerOf(context).scale(44),
                  ),
                  itemCount: games.length,
                  itemBuilder: (context, i) => GameTile(game: games[i]),
                ),
              ),
            ],
          ),
        );
      },
    );
  }
}

/// A game to choose: its picture or its sign, its name and the stars.
class GameTile extends StatelessWidget {
  const GameTile({super.key, required this.game});

  final GameCard game;

  @override
  Widget build(BuildContext context) {
    final stars = context.select((MyGames g) => g.stars(game.id));
    void open() => context.push('/game/${game.id}');
    return Semantics(
      button: true,
      label: stars == 0
          ? game.name
          : '${game.name}, ${Words.of(context).starsWon(stars)}',
      excludeSemantics: true,
      onTap: open,
      child: GestureDetector(
        onTap: open,
        child: Container(
          clipBehavior: Clip.antiAlias,
          decoration: BoxDecoration(
            color: Hue.paper,
            borderRadius: BorderRadius.circular(20),
          ),
          foregroundDecoration: BoxDecoration(
            borderRadius: BorderRadius.circular(20),
            border: Border.all(color: Hue.line, width: 3),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Expanded(
                child: Stack(
                  fit: StackFit.expand,
                  children: [
                    if (game.picture case final picture?) GamePicture(picture),
                    Align(
                      alignment: game.picture == null
                          ? Alignment.center
                          : Alignment.bottomRight,
                      child: Container(
                        margin: const EdgeInsets.all(8),
                        padding: const EdgeInsets.all(8),
                        decoration: const BoxDecoration(
                          color: Hue.green,
                          shape: BoxShape.circle,
                        ),
                        child: Icon(
                          game.kind.icon,
                          color: Hue.paper,
                          size: game.picture == null ? 56 : 24,
                        ),
                      ),
                    ),
                  ],
                ),
              ),
              Padding(
                padding: const EdgeInsets.fromLTRB(12, 8, 12, 4),
                child: Text(
                  game.name,
                  maxLines: 2,
                  overflow: TextOverflow.ellipsis,
                  textAlign: TextAlign.center,
                  style: Theme.of(context).textTheme.labelMedium,
                ),
              ),
              Padding(
                padding: const EdgeInsets.only(bottom: 10),
                child: Center(child: Stars(stars)),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
