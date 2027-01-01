import 'dart:async';
import 'dart:math';

import 'package:material_ui/material_ui.dart';

import '../listen/ears.dart';
import '../look/look.dart';
import 'game.dart';
import 'looks.dart';
import 'rules.dart';

/// A page with hidden things, and their names to tick off.
class FindView extends StatelessWidget {
  const FindView({
    super.key,
    required this.game,
    required this.play,
    required this.ears,
  });

  final Game game;
  final FindPlay play;
  final Ears ears;

  void _find(int spot) {
    if (play.find(spot)) unawaited(ears.ding(Ding.right));
  }

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, space) {
      final wide = space.maxWidth > space.maxHeight;
      final picture = Center(
        child: AspectRatio(
          aspectRatio: game.picture!.shape,
          child: LayoutBuilder(
            builder: (context, space) => Stack(
              fit: StackFit.expand,
              children: [
                ClipRRect(
                  borderRadius: BorderRadius.circular(12),
                  child: GamePicture(game.picture!.large, fit: BoxFit.fill),
                ),
                for (final (i, thing) in game.hidden.indexed)
                  _spot(i, thing, space.biggest),
              ],
            ),
          ),
        ),
      );
      final names = SingleChildScrollView(
        child: Wrap(
          spacing: 8,
          runSpacing: 8,
          alignment: WrapAlignment.center,
          children: [
            for (final (i, thing) in game.hidden.indexed)
              Container(
                padding: const EdgeInsets.symmetric(
                  horizontal: 14,
                  vertical: 8,
                ),
                decoration: BoxDecoration(
                  color: play.found.contains(i) ? Hue.yellow : Hue.paper,
                  borderRadius: BorderRadius.circular(20),
                  border: Border.all(color: Hue.line, width: 2),
                ),
                child: Row(
                  mainAxisSize: MainAxisSize.min,
                  spacing: 6,
                  children: [
                    if (play.found.contains(i))
                      const ShapePicture(Shape.star, Hue.paper, size: 20),
                    Flexible(
                      child: Text(
                        thing.label,
                        style: Theme.of(context).textTheme.labelLarge,
                      ),
                    ),
                  ],
                ),
              ),
          ],
        ),
      );
      return wide
          ? Row(
              spacing: 16,
              children: [
                Expanded(flex: 2, child: picture),
                Expanded(child: names),
              ],
            )
          : Column(
              spacing: 12,
              children: [
                Expanded(child: picture),
                ConstrainedBox(
                  constraints: BoxConstraints(maxHeight: space.maxHeight * .3),
                  child: names,
                ),
              ],
            );
    },
  );

  Widget _spot(int i, HiddenThing thing, Size size) {
    final wide = max(thing.r * 2 * size.width, touch);
    final found = play.found.contains(i);
    return Positioned(
      left: thing.x * size.width - wide / 2,
      top: thing.y * size.height - wide / 2,
      width: wide,
      height: wide,
      child: Semantics(
        button: true,
        label: thing.label,
        excludeSemantics: true,
        onTap: () => _find(i),
        child: GestureDetector(
          behavior: HitTestBehavior.opaque,
          onTap: () => _find(i),
          child: AnimatedOpacity(
            opacity: found || play.shown == i ? 1 : 0,
            duration: const Duration(milliseconds: 300),
            child: DecoratedBox(
              decoration: BoxDecoration(
                shape: BoxShape.circle,
                border: Border.all(
                  color: found ? Hue.yellow : Hue.orange,
                  width: 6,
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
