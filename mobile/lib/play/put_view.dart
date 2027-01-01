import 'dart:async';
import 'dart:math';

import 'package:material_ui/material_ui.dart';

import '../l10n/words.dart';
import '../listen/ears.dart';
import '../look/look.dart';
import 'game.dart';
import 'looks.dart';
import 'rules.dart';

/// Pieces that wait in a tray, and the places they belong to. A child drags a piece, or touches it and then its place.
class PutView extends StatelessWidget {
  const PutView({
    super.key,
    required this.game,
    required this.play,
    required this.ears,
  });

  final Game game;
  final PutPlay play;
  final Ears ears;

  void _put(int piece, int place) =>
      unawaited(ears.ding(play.put(piece, place) ? Ding.right : Ding.no));

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, space) {
      final wide = space.maxWidth > space.maxHeight;
      final strip = (min(space.maxWidth, space.maxHeight) * .3).clamp(
        84.0,
        150.0,
      );
      final tray = DecoratedBox(
        decoration: BoxDecoration(
          color: Hue.sky,
          borderRadius: BorderRadius.circular(20),
        ),
        child: ListView.separated(
          padding: const EdgeInsets.all(10),
          scrollDirection: wide ? Axis.vertical : Axis.horizontal,
          itemCount: play.tray.length,
          separatorBuilder: (_, _) => const SizedBox.square(dimension: 10),
          itemBuilder: (context, i) =>
              Center(child: _waiting(context, play.tray[i], strip - 20, wide)),
        ),
      );
      final board = switch (game.kind) {
        GameKind.jigsaw => _jigsaw(context),
        GameKind.sort => _boxes(context, space.biggest),
        _ => _pairs(context),
      };
      final parts = [
        Expanded(child: board),
        SizedBox(
          // Words need more room than pictures.
          width: wide ? strip + (game.kind == GameKind.words ? 90 : 40) : null,
          height: wide ? null : strip,
          child: tray,
        ),
      ];
      return wide
          ? Row(spacing: 16, children: parts)
          : Column(spacing: 16, children: parts);
    },
  );

  String _name(Words words, int piece) => switch (game.kind) {
    GameKind.jigsaw => words.piece('${piece + 1}'),
    GameKind.pictures when game.things[piece].word.isEmpty =>
      words.pictureNumber('${piece + 1}'),
    _ => game.things[piece].word,
  };

  Widget _waiting(BuildContext context, int piece, double size, bool wide) {
    final held = play.held == piece;
    final look = _piece(context, piece, size);
    return Semantics(
      button: true,
      selected: held,
      label: _name(Words.of(context), piece),
      excludeSemantics: true,
      onTap: () => play.hold(piece),
      child: Draggable<int>(
        data: piece,
        // Along the tray a finger scrolls, across it takes a piece out.
        affinity: wide ? Axis.horizontal : Axis.vertical,
        feedback: Material(color: Colors.transparent, child: look),
        childWhenDragging: Opacity(opacity: .25, child: look),
        child: GestureDetector(
          onTap: () => play.hold(piece),
          child: Container(
            foregroundDecoration: BoxDecoration(
              borderRadius: BorderRadius.circular(12),
              border: Border.all(
                color: held ? Hue.orange : Colors.transparent,
                width: 5,
              ),
            ),
            child: look,
          ),
        ),
      ),
    );
  }

  Widget _piece(BuildContext context, int piece, double size) {
    if (game.kind == GameKind.jigsaw) {
      final shape = game.picture!.shape;
      return ClipRRect(
        borderRadius: BorderRadius.circular(8),
        child: SizedBox(
          width: shape > 1 ? size : size * shape,
          height: shape > 1 ? size / shape : size,
          child: DecoratedBox(
            position: DecorationPosition.foreground,
            decoration: BoxDecoration(
              borderRadius: BorderRadius.circular(8),
              border: Border.all(color: Hue.line, width: 2),
            ),
            child: ColoredBox(
              color: Hue.paper,
              child: _Cut(game: game, piece: piece),
            ),
          ),
        ),
      );
    }
    final thing = game.things[piece];
    return switch (thing.picture) {
      final picture? when game.kind != GameKind.words => ClipRRect(
        borderRadius: BorderRadius.circular(12),
        child: SizedBox.square(
          dimension: size,
          child: GamePicture(picture.small),
        ),
      ),
      _ => _WordPiece(thing.word),
    };
  }

  /// A place that takes a piece, dropped or held.
  Widget _place(
    BuildContext context,
    int place, {
    required String name,
    required Widget Function(bool lit) child,
  }) {
    void touchHere() {
      if (play.held case final piece?) _put(piece, place);
    }

    return Semantics(
      button: true,
      label: name,
      excludeSemantics: true,
      onTap: touchHere,
      child: DragTarget<int>(
        onAcceptWithDetails: (it) => _put(it.data, place),
        builder: (context, over, _) => GestureDetector(
          behavior: HitTestBehavior.opaque,
          onTap: touchHere,
          child: child(over.isNotEmpty || play.shown == place),
        ),
      ),
    );
  }

  Widget _jigsaw(BuildContext context) {
    final n = game.across;
    final words = Words.of(context);
    return Center(
      child: AspectRatio(
        aspectRatio: game.picture!.shape,
        child: DecoratedBox(
          decoration: const BoxDecoration(color: Hue.paper),
          child: Stack(
            fit: StackFit.expand,
            children: [
              // A faint picture shows where things go.
              Opacity(
                opacity: .2,
                child: GamePicture(game.picture!.large, fit: BoxFit.fill),
              ),
              Column(
                children: [
                  for (var row = 0; row < n; row++)
                    Expanded(
                      child: Row(
                        crossAxisAlignment: CrossAxisAlignment.stretch,
                        children: [
                          for (var i = row * n; i < (row + 1) * n; i++)
                            Expanded(
                              child: _place(
                                context,
                                i,
                                name: play.placed[i].isEmpty
                                    ? words.place('${i + 1}')
                                    : words.piece('${i + 1}'),
                                child: (lit) => play.placed[i].isNotEmpty
                                    ? _Cut(game: game, piece: i)
                                    : DecoratedBox(
                                        decoration: BoxDecoration(
                                          color: lit
                                              ? Hue.yellow.withValues(alpha: .7)
                                              : null,
                                          border: Border.all(
                                            color: Hue.line.withValues(
                                              alpha: .35,
                                            ),
                                          ),
                                        ),
                                      ),
                              ),
                            ),
                        ],
                      ),
                    ),
                ],
              ),
              IgnorePointer(
                child: DecoratedBox(
                  decoration: BoxDecoration(
                    border: Border.all(color: Hue.line, width: 3),
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  Widget _pairs(BuildContext context) => GridView.extent(
    maxCrossAxisExtent: 190,
    mainAxisSpacing: 12,
    crossAxisSpacing: 12,
    childAspectRatio: game.kind == GameKind.words ? .8 : 1,
    children: [
      for (final (i, thing) in game.things.indexed)
        _place(
          context,
          i,
          name: play.placed[i].isEmpty
              ? Words.of(context).pictureNumber('${i + 1}')
              : _name(Words.of(context), i),
          child: (lit) {
            final done = play.placed[i].isNotEmpty;
            return Container(
              clipBehavior: Clip.antiAlias,
              decoration: BoxDecoration(
                color: lit ? Hue.yellow : Hue.paper,
                borderRadius: BorderRadius.circular(16),
              ),
              foregroundDecoration: BoxDecoration(
                borderRadius: BorderRadius.circular(16),
                border: Border.all(
                  color: done
                      ? Hue.green
                      : lit
                      ? Hue.orange
                      : Hue.line,
                  width: done || lit ? 6 : 2,
                ),
              ),
              child: Column(
                children: [
                  Expanded(
                    child: Stack(
                      fit: StackFit.expand,
                      children: [
                        GamePicture(thing.picture!.small),
                        if (done)
                          const Align(
                            alignment: Alignment.topRight,
                            child: Padding(
                              padding: EdgeInsets.all(10),
                              child: ShapePicture(
                                Shape.star,
                                Hue.yellow,
                                size: 36,
                              ),
                            ),
                          ),
                      ],
                    ),
                  ),
                  if (game.kind == GameKind.words)
                    SizedBox(
                      height: 44,
                      child: Center(
                        child: Padding(
                          padding: const EdgeInsets.symmetric(horizontal: 8),
                          child: FittedBox(
                            child: Text(
                              done ? thing.word : '?',
                              style: Theme.of(context).textTheme.labelLarge,
                            ),
                          ),
                        ),
                      ),
                    ),
                ],
              ),
            );
          },
        ),
    ],
  );

  Widget _boxes(BuildContext context, Size space) {
    const grounds = [Hue.sky, Hue.peach, Hue.rose, Color(0xFFFFF1B8)];
    final boxes = [
      for (final (i, name) in game.places.indexed)
        Expanded(
          child: _place(
            context,
            i,
            name: name,
            child: (lit) => Container(
              width: double.infinity,
              height: double.infinity,
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(
                color: lit ? Hue.yellow : grounds[i],
                borderRadius: BorderRadius.circular(20),
                border: Border.all(color: Hue.line, width: 3),
              ),
              child: Column(
                spacing: 6,
                children: [
                  Text(
                    name,
                    maxLines: 2,
                    textAlign: TextAlign.center,
                    style: Theme.of(context).textTheme.labelLarge,
                  ),
                  Expanded(
                    child: SingleChildScrollView(
                      child: Wrap(
                        spacing: 6,
                        runSpacing: 6,
                        alignment: WrapAlignment.center,
                        children: [
                          for (final piece in play.placed[i])
                            _piece(context, piece, 52),
                        ],
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
    ];
    // Two beside each other, and below them the next two.
    return Column(
      spacing: 12,
      children: [
        for (var i = 0; i < boxes.length; i += 2)
          Expanded(
            child: Row(
              spacing: 12,
              children: boxes.sublist(i, min(i + 2, boxes.length)),
            ),
          ),
      ],
    );
  }
}

/// One piece of the picture, as large as its place.
class _Cut extends StatelessWidget {
  const _Cut({required this.game, required this.piece});

  final Game game;
  final int piece;

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, space) {
      final n = game.across;
      return ClipRect(
        child: OverflowBox(
          maxWidth: space.maxWidth * n,
          maxHeight: space.maxHeight * n,
          alignment: Alignment(
            -1 + 2 * (piece % n) / (n - 1),
            -1 + 2 * (piece ~/ n) / (n - 1),
          ),
          child: SizedBox(
            width: space.maxWidth * n,
            height: space.maxHeight * n,
            child: GamePicture(game.picture!.large, fit: BoxFit.fill),
          ),
        ),
      );
    },
  );
}

class _WordPiece extends StatelessWidget {
  const _WordPiece(this.word);

  final String word;

  @override
  Widget build(BuildContext context) => Container(
    constraints: const BoxConstraints(
      minWidth: touch,
      minHeight: touch,
      maxWidth: 170,
    ),
    padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 10),
    decoration: BoxDecoration(
      color: Hue.yellow,
      borderRadius: BorderRadius.circular(12),
      border: Border.all(color: Hue.line, width: 2),
    ),
    child: Center(
      widthFactor: 1,
      heightFactor: 1,
      child: Text(
        word,
        textAlign: TextAlign.center,
        style: Theme.of(context).textTheme.labelLarge,
      ),
    ),
  );
}
