import 'package:material_ui/material_ui.dart' hide Step;

import 'art.dart';
import 'artworks.dart';
import 'steps.dart';

/// The paper of a free drawing.
const starterSheet = Sheet(width: 1400, height: 1900);

/// Ways to begin a free drawing: an empty sheet, or a place with something in it already.
enum Starter {
  blank,
  meadow,
  beach,
  sea,
  snow,
  night,
  space;

  List<Step> get steps {
    StickerStep put(Sticker art, double size, double x, double y) =>
        StickerStep(art, size, Offset(x, y));
    StampStep press(Stamp art, int color, double size, double x, double y) =>
        StampStep(art, Color(color), size, Offset(x, y));
    return switch (this) {
      blank => const [],
      meadow => [
        const GroundStep(Ground.meadow),
        put(Sticker.sun, 300, 1160, 240),
        put(Sticker.house, 600, 400, 1230),
        put(Sticker.tree, 560, 1060, 1210),
      ],
      beach => [
        const GroundStep(Ground.beach),
        put(Sticker.brothers, 760, 660, 1440),
        put(Sticker.balloon, 380, 320, 420),
      ],
      sea => [
        const GroundStep(Ground.sea),
        put(Sticker.fish, 480, 940, 560),
        put(Sticker.fish, 300, 360, 900),
        put(Sticker.fish, 220, 980, 1240),
      ],
      snow => [
        const GroundStep(Ground.snow),
        put(Sticker.little, 620, 480, 1460),
        press(Stamp.flake, 0xFF2C6FD6, 200, 1060, 360),
        press(Stamp.flake, 0xFF7CCBF2, 140, 300, 560),
      ],
      night => [
        const GroundStep(Ground.night),
        put(Sticker.house, 560, 480, 1350),
        put(Sticker.tree, 520, 1060, 1330),
        press(Stamp.star, 0xFFFFD23F, 160, 420, 380),
      ],
      space => [
        const GroundStep(Ground.space),
        press(Stamp.rocket, 0xFFFFFFFF, 620, 680, 900),
        press(Stamp.star, 0xFFFFD23F, 180, 1060, 380),
      ],
    };
  }
}

/// A starter as it will look. Its stickers have to be loaded before.
class StarterPainter extends CustomPainter {
  const StarterPainter(this.starter);

  final Starter starter;

  @override
  void paint(Canvas canvas, Size size) {
    const all = Size(1400, 1900);
    canvas
      ..clipRect(Offset.zero & size)
      ..scale(size.width / all.width)
      ..drawColor(const Color(0xFFFFFFFF), BlendMode.src);
    for (final step in starter.steps) {
      switch (step) {
        case GroundStep(:final ground):
          ground.paint(canvas, all);
        case MarkStep():
          step.paint(canvas);
        default:
      }
    }
  }

  @override
  bool shouldRepaint(StarterPainter old) => old.starter != starter;
}
