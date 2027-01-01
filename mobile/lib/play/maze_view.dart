import 'dart:math';

import 'package:material_ui/material_ui.dart';

import '../books/book_screen.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import 'rules.dart';

/// A maze to go through with a finger, or with the four arrows.
class MazeView extends StatelessWidget {
  const MazeView({super.key, required this.play});

  final MazePlay play;

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, space) {
      final wide = space.maxWidth > space.maxHeight;
      final words = Words.of(context);
      final maze = LayoutBuilder(
        builder: (context, space) {
          final cell = min(
            space.maxWidth / play.columns,
            space.maxHeight / play.rows,
          );
          void go(Offset at) => play.towards((
            (at.dx / cell).floor().clamp(0, play.columns - 1),
            (at.dy / cell).floor().clamp(0, play.rows - 1),
          ));
          return Center(
            // Who can't see the maze goes with the four arrows, which have names.
            child: GestureDetector(
              excludeFromSemantics: true,
              onTapUp: (it) => go(it.localPosition),
              onPanStart: (it) => go(it.localPosition),
              onPanUpdate: (it) => go(it.localPosition),
              child: CustomPaint(
                size: Size(cell * play.columns, cell * play.rows),
                painter: _MazePainter(play),
              ),
            ),
          );
        },
      );
      Widget arrow(IconData icon, String name, int dx, int dy) => RoundButton(
        icon: icon,
        name: name,
        onPressed: () => play.step(dx, dy),
      );
      final arrows = Wrap(
        direction: wide ? Axis.vertical : Axis.horizontal,
        spacing: 12,
        children: [
          arrow(Icons.arrow_back_rounded, words.goLeft, -1, 0),
          arrow(Icons.arrow_upward_rounded, words.goUp, 0, -1),
          arrow(Icons.arrow_downward_rounded, words.goDown, 0, 1),
          arrow(Icons.arrow_forward_rounded, words.goRight, 1, 0),
        ],
      );
      return Flex(
        direction: wide ? Axis.horizontal : Axis.vertical,
        spacing: 16,
        children: [
          Expanded(child: maze),
          arrows,
        ],
      );
    },
  );
}

class _MazePainter extends CustomPainter {
  _MazePainter(this.play) : super(repaint: play);

  final MazePlay play;

  @override
  void paint(Canvas canvas, Size size) {
    final cell = size.width / play.columns;
    Offset middle(Cell c) => Offset((c.$1 + .5) * cell, (c.$2 + .5) * cell);
    final wall = Paint()
      ..color = Hue.line
      ..strokeWidth = max(3, cell * .09)
      ..strokeCap = StrokeCap.round;
    canvas.drawRect(Offset.zero & size, Paint()..color = Hue.paper);

    final way = Path()
      ..moveTo(middle(play.way.first).dx, middle(play.way.first).dy);
    for (final c in play.way.skip(1)) {
      way.lineTo(middle(c).dx, middle(c).dy);
    }
    canvas.drawPath(
      way,
      Paint()
        ..color = Hue.orange
        ..style = PaintingStyle.stroke
        ..strokeWidth = cell * .3
        ..strokeCap = StrokeCap.round
        ..strokeJoin = StrokeJoin.round,
    );
    for (final c in play.shown) {
      canvas.drawCircle(middle(c), cell * .14, Paint()..color = Hue.blue);
    }

    for (var x = 0; x < play.columns; x++) {
      for (var y = 0; y < play.rows; y++) {
        if (x == play.columns - 1 || !play.connected((x, y), (x + 1, y))) {
          canvas.drawLine(
            Offset((x + 1) * cell, y * cell),
            Offset((x + 1) * cell, (y + 1) * cell),
            wall,
          );
        }
        if (y == play.rows - 1 || !play.connected((x, y), (x, y + 1))) {
          canvas.drawLine(
            Offset(x * cell, (y + 1) * cell),
            Offset((x + 1) * cell, (y + 1) * cell),
            wall,
          );
        }
      }
    }
    canvas
      ..drawLine(Offset.zero, Offset(size.width, 0), wall)
      ..drawLine(Offset.zero, Offset(0, size.height), wall);

    void thing(Path path, Color color) {
      canvas
        ..drawPath(path, Paint()..color = color)
        ..drawPath(
          path,
          Paint()
            ..color = Hue.line
            ..style = PaintingStyle.stroke
            ..strokeJoin = StrokeJoin.round
            ..strokeWidth = max(2, cell * .05),
        );
    }

    final star = Size.square(cell * .7);
    thing(
      _star(star).shift(middle(play.goal) - star.center(Offset.zero)),
      Hue.yellow,
    );
    thing(
      Path()..addOval(
        Rect.fromCircle(center: middle(play.way.last), radius: cell * .28),
      ),
      Hue.tomato,
    );
  }

  static Path _star(Size size) => Path()
    ..addPolygon([
      for (var i = 0; i < 10; i++)
        size.center(Offset.zero) +
            Offset.fromDirection(
              -pi / 2 + i * pi / 5,
              size.width / 2 * (i.isEven ? 1 : .48),
            ),
    ], true);

  @override
  bool shouldRepaint(_MazePainter old) => old.play != play;
}
