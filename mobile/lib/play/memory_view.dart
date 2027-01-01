import 'dart:async';
import 'dart:math';

import 'package:material_ui/material_ui.dart';

import '../l10n/words.dart';
import '../listen/ears.dart';
import '../look/look.dart';
import 'game.dart';
import 'looks.dart';
import 'rules.dart';

/// Cards that lie face down. All of them are on the screen at once, because nobody remembers what they can't see.
class MemoryView extends StatefulWidget {
  const MemoryView({
    super.key,
    required this.game,
    required this.play,
    required this.ears,
  });

  final Game game;
  final MemoryPlay play;
  final Ears ears;

  @override
  State<MemoryView> createState() => _MemoryViewState();
}

class _MemoryViewState extends State<MemoryView> {
  Timer? _back;

  @override
  void initState() {
    super.initState();
    widget.play.addListener(_wait);
  }

  @override
  void dispose() {
    _back?.cancel();
    widget.play.removeListener(_wait);
    super.dispose();
  }

  void _wait() {
    _back?.cancel();
    if (widget.play.missed || widget.play.peeking) {
      _back = Timer(const Duration(milliseconds: 1500), widget.play.turnBack);
    }
  }

  void _turn(int card) {
    if (widget.play.turn(card)) unawaited(widget.ears.ding(Ding.right));
  }

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, space) {
      const gap = 10.0;
      final count = widget.play.cards.length;
      var across = 1;
      var side = 0.0;
      for (var n = 1; n <= count; n++) {
        final down = (count / n).ceil();
        final fits = min(
          (space.maxWidth - (n - 1) * gap) / n,
          (space.maxHeight - (down - 1) * gap) / down,
        );
        if (fits > side) (across, side) = (n, fits);
      }
      side = min(side, 200);
      return Center(
        child: SizedBox(
          width: across * side + (across - 1) * gap + .1,
          child: Wrap(
            spacing: gap,
            runSpacing: gap,
            alignment: WrapAlignment.center,
            children: [for (var i = 0; i < count; i++) _card(context, i, side)],
          ),
        ),
      );
    },
  );

  Widget _card(BuildContext context, int card, double side) {
    final words = Words.of(context);
    final play = widget.play;
    final thing = widget.game.things[play.cards[card]];
    final up = play.faceUp(card);
    final found = play.found.contains(play.cards[card]);
    final name = thing.word.isEmpty
        ? words.pictureNumber('${play.cards[card] + 1}')
        : thing.word;
    return Semantics(
      button: true,
      label: up
          ? words.cardOpen('${card + 1}', name)
          : words.card('${card + 1}'),
      excludeSemantics: true,
      onTap: () => _turn(card),
      child: GestureDetector(
        onTap: () => _turn(card),
        child: AnimatedSwitcher(
          duration: MediaQuery.disableAnimationsOf(context)
              ? Duration.zero
              : const Duration(milliseconds: 180),
          child: Container(
            key: ValueKey(up),
            width: side,
            height: side,
            clipBehavior: Clip.antiAlias,
            decoration: BoxDecoration(
              color: up ? Hue.paper : Hue.green,
              borderRadius: BorderRadius.circular(14),
            ),
            foregroundDecoration: BoxDecoration(
              borderRadius: BorderRadius.circular(14),
              border: Border.all(
                color: found ? Hue.yellow : Hue.line,
                width: found ? 6 : 3,
              ),
            ),
            child: up
                ? GamePicture(thing.picture!.small)
                : Center(
                    child: ShapePicture(
                      Shape.star,
                      Hue.yellow,
                      size: side * .45,
                    ),
                  ),
          ),
        ),
      ),
    );
  }
}
