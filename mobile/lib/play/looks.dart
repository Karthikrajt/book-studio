import 'dart:math';

import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:material_ui/material_ui.dart';

import '../data/library.dart';
import '../data/pictures.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import 'game.dart';
import 'rules.dart';

extension GameKindLook on GameKind {
  IconData get icon => switch (this) {
    GameKind.jigsaw => Icons.extension_rounded,
    GameKind.pictures => Icons.photo_library_rounded,
    GameKind.words => Icons.abc_rounded,
    GameKind.memory => Icons.style_rounded,
    GameKind.quiz => Icons.help_rounded,
    GameKind.counting => Icons.filter_5_rounded,
    GameKind.numbers => Icons.pin_rounded,
    GameKind.letters => Icons.sort_by_alpha_rounded,
    GameKind.shapes => Icons.category_rounded,
    GameKind.colours => Icons.palette_rounded,
    GameKind.hidden => Icons.search_rounded,
    GameKind.maze => Icons.route_rounded,
    GameKind.sort => Icons.move_to_inbox_rounded,
    GameKind.challenge => Icons.emoji_events_rounded,
  };

  /// What to do, in one sentence. A question says it by itself.
  String? todo(Words words) => switch (this) {
    GameKind.jigsaw => words.doJigsaw,
    GameKind.pictures => words.doPictures,
    GameKind.words => words.doWords,
    GameKind.memory => words.doMemory,
    GameKind.hidden => words.doHidden,
    GameKind.maze => words.doMaze,
    GameKind.sort => words.doSort,
    _ => null,
  };
}

extension CrayonLook on Crayon {
  Color get color => switch (this) {
    Crayon.red => Hue.tomato,
    Crayon.blue => Hue.blue,
    Crayon.green => Hue.green,
    Crayon.yellow => Hue.yellow,
    Crayon.orange => Hue.orange,
    Crayon.pink => const Color(0xFFF48FC0),
  };

  String label(Words words) => switch (this) {
    Crayon.red => words.colorRed,
    Crayon.blue => words.colorBlue,
    Crayon.green => words.colorGreen,
    Crayon.yellow => words.colorYellow,
    Crayon.orange => words.colorOrange,
    Crayon.pink => words.colorPink,
  };
}

extension ShapeLook on Shape {
  String label(Words words) => switch (this) {
    Shape.circle => words.shapeCircle,
    Shape.square => words.shapeSquare,
    Shape.triangle => words.shapeTriangle,
    Shape.star => words.shapeStar,
    Shape.heart => words.shapeHeart,
    Shape.drop => words.shapeDrop,
  };

  /// The shape in a box of this size.
  Path path(Size size) {
    final w = size.width, h = size.height;
    Offset at(double angle, double r) =>
        Offset(w / 2 + cos(angle) * r * w / 2, h / 2 + sin(angle) * r * h / 2);
    return switch (this) {
      Shape.circle => Path()..addOval(Offset.zero & size),
      Shape.square =>
        Path()..addRect(Rect.fromLTWH(w * .06, h * .06, w * .88, h * .88)),
      Shape.triangle =>
        Path()..addPolygon([
          Offset(w / 2, 0),
          Offset(w, h * .9),
          Offset(0, h * .9),
        ], true),
      Shape.star =>
        Path()..addPolygon([
          for (var i = 0; i < 10; i++)
            at(-pi / 2 + i * pi / 5, i.isEven ? 1 : .48),
        ], true),
      Shape.heart =>
        Path()
          ..moveTo(w / 2, h * .95)
          ..cubicTo(w * -.25, h * .45, w * .15, h * -.12, w / 2, h * .25)
          ..cubicTo(w * .85, h * -.12, w * 1.25, h * .45, w / 2, h * .95)
          ..close(),
      Shape.drop =>
        Path()
          ..moveTo(w / 2, 0)
          ..cubicTo(w * .62, h * .25, w * .9, h * .45, w * .9, h * .62)
          ..arcToPoint(
            Offset(w * .1, h * .62),
            radius: Radius.elliptical(w * .4, h * .38),
          )
          ..cubicTo(w * .1, h * .45, w * .38, h * .25, w / 2, 0)
          ..close(),
    };
  }
}

/// A shape in a crayon's colour, with the app's dark outline.
class ShapePicture extends StatelessWidget {
  const ShapePicture(this.shape, this.color, {super.key, this.size = 64});

  final Shape shape;
  final Color color;
  final double size;

  @override
  Widget build(BuildContext context) => CustomPaint(
    size: Size.square(size),
    painter: _ShapePainter(shape, color),
  );
}

class _ShapePainter extends CustomPainter {
  _ShapePainter(this.shape, this.color);

  final Shape shape;
  final Color color;

  @override
  void paint(Canvas canvas, Size size) {
    final line = max(2.0, size.width / 22);
    canvas.translate(line, line);
    final path = shape.path(
      Size(size.width - 2 * line, size.height - 2 * line),
    );
    canvas
      ..drawPath(path, Paint()..color = color)
      ..drawPath(
        path,
        Paint()
          ..color = Hue.line
          ..style = PaintingStyle.stroke
          ..strokeJoin = StrokeJoin.round
          ..strokeWidth = line,
      );
  }

  @override
  bool shouldRepaint(_ShapePainter old) =>
      old.shape != shape || old.color != color;
}

/// A page of a book inside a game.
class GamePicture extends StatelessWidget {
  const GamePicture(this.hash, {super.key, this.fit = BoxFit.cover});

  final String hash;
  final BoxFit fit;

  @override
  Widget build(BuildContext context) => Image(
    image: BookPicture(context.read<Library>().pictures, hash),
    fit: fit,
    excludeFromSemantics: true,
    gaplessPlayback: true,
    errorBuilder: (context, _, _) => const ColoredBox(
      color: Hue.sky,
      child: Center(child: Icon(Icons.image_rounded, color: Hue.line)),
    ),
  );
}

/// Stars won, and the places of those that could be.
class Stars extends StatelessWidget {
  const Stars(this.count, {super.key, this.size = 20});

  final int count;
  final double size;

  @override
  Widget build(BuildContext context) => Semantics(
    label: count == 0 ? null : Words.of(context).starsWon(count),
    excludeSemantics: true,
    child: Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        for (var i = 0; i < 3; i++)
          Padding(
            padding: EdgeInsets.all(size / 12),
            child: ShapePicture(
              Shape.star,
              i < count ? Hue.yellow : Hue.paper,
              size: size,
            ),
          ),
      ],
    ),
  );
}
