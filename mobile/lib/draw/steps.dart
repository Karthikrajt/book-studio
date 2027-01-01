import 'dart:ui';

import 'art.dart';

/// Everything that changes a picture is a step. A picture is its steps: nothing else is kept, so any of them can be undone.
sealed class Step {
  const Step();

  /// Null: a step this app is too old for. It is left out of the picture.
  static Step? of(Object? json) {
    try {
      return switch (json) {
        {'k': 'fill', 'x': final int x, 'y': final int y, 'c': final int c} =>
          FillStep(x, y, Color(c)),
        {'k': 'clear'} => const ClearStep(),
        {'k': 'ground', 'n': final String n} => switch (Ground.values
            .asNameMap()[n]) {
          final ground? => GroundStep(ground),
          null => null,
        },
        {
          'k': 'sticker',
          'n': final String n,
          's': final num s,
          'x': final num x,
          'y': final num y,
        } =>
          switch (Sticker.values.asNameMap()[n]) {
            final sticker? => StickerStep(
              sticker,
              s.toDouble(),
              Offset(x.toDouble(), y.toDouble()),
            ),
            null => null,
          },
        {
          'k': 'stamp',
          'n': final String n,
          'c': final int c,
          's': final num s,
          'x': final num x,
          'y': final num y,
        } =>
          switch (Stamp.values.asNameMap()[n]) {
            final stamp? => StampStep(
              stamp,
              Color(c),
              s.toDouble(),
              Offset(x.toDouble(), y.toDouble()),
            ),
            null => null,
          },
        {
          'k': final String k,
          'c': final int c,
          's': final num s,
          'p': final List<dynamic> p,
        } =>
          Brush.values.asNameMap()[k] == null || p.isEmpty || p.length.isOdd
              ? null
              : StrokeStep(Brush.values.byName(k), Color(c), s.toDouble(), [
                  for (var i = 0; i < p.length; i += 2)
                    Offset(
                      (p[i] as num).toDouble(),
                      (p[i + 1] as num).toDouble(),
                    ),
                ]),
        _ => null,
      };
    } on TypeError {
      return null;
    }
  }

  Map<String, Object> toJson();
}

/// Colour over the whole area at this place, whatever is there. On an empty sheet it is the paper that gets the colour.
class FillStep extends Step {
  const FillStep(this.x, this.y, this.color);

  final int x, y;
  final Color color;

  @override
  Map<String, Object> toJson() => {
    'k': 'fill',
    'x': x,
    'y': y,
    'c': color.toARGB32(),
  };
}

/// "Start again". It can be undone like every other step.
class ClearStep extends Step {
  const ClearStep();

  @override
  Map<String, Object> toJson() => const {'k': 'clear'};
}

/// A picture below everything that is drawn. The next one, or a colour for the paper, takes its place.
class GroundStep extends Step {
  const GroundStep(this.ground);

  final Ground ground;

  @override
  Map<String, Object> toJson() => {'k': 'ground', 'n': ground.name};
}

/// What a finger puts on the paper, and changes until it lets go.
abstract class MarkStep extends Step {
  const MarkStep();

  void move(Offset to);
  void paint(Canvas canvas);
}

class StickerStep extends MarkStep {
  StickerStep(this.sticker, this.size, this.at);

  final Sticker sticker;
  final double size;
  Offset at;

  @override
  void move(Offset to) => at = to;

  @override
  void paint(Canvas canvas) => sticker.paint(canvas, at, size);

  @override
  Map<String, Object> toJson() => {
    'k': 'sticker',
    'n': sticker.name,
    's': size,
    'x': at.dx.round(),
    'y': at.dy.round(),
  };
}

class StampStep extends MarkStep {
  StampStep(this.stamp, this.color, this.size, this.at);

  final Stamp stamp;
  final Color color;
  final double size;
  Offset at;

  @override
  void move(Offset to) => at = to;

  @override
  void paint(Canvas canvas) => stamp.paint(canvas, at, size, color);

  @override
  Map<String, Object> toJson() => {
    'k': 'stamp',
    'n': stamp.name,
    'c': color.toARGB32(),
    's': size,
    'x': at.dx.round(),
    'y': at.dy.round(),
  };
}

enum Brush { brush, pencil, marker, rubber }

class StrokeStep extends MarkStep {
  StrokeStep(this.brush, this.color, this.size, this.points);

  final Brush brush;
  final Color color;
  final double size;
  final List<Offset> points;
  Path? _path;

  /// A place closer than this to the last one adds nothing.
  static const _near = 3.0;

  @override
  void move(Offset point) {
    if ((point - points.last).distance < _near) return;
    points.add(point);
    _path = null;
  }

  @override
  Map<String, Object> toJson() => {
    'k': brush.name,
    'c': color.toARGB32(),
    's': size,
    'p': [
      for (final point in points) ...[point.dx.round(), point.dy.round()],
    ],
  };

  @override
  void paint(Canvas canvas) {
    final paint = Paint()
      ..style = PaintingStyle.stroke
      ..strokeCap = StrokeCap.round
      ..strokeJoin = StrokeJoin.round
      ..strokeWidth = switch (brush) {
        Brush.pencil => size * .4,
        Brush.marker => size * 1.5,
        _ => size,
      }
      ..color = switch (brush) {
        Brush.pencil => color.withValues(alpha: .8),
        Brush.marker => color.withValues(alpha: .45),
        _ => color,
      };
    if (brush == Brush.rubber) paint.blendMode = BlendMode.clear;
    if (points.length == 1) {
      canvas.drawCircle(
        points.single,
        paint.strokeWidth / 2,
        paint..style = PaintingStyle.fill,
      );
    } else {
      canvas.drawPath(_path ??= _smooth(), paint);
    }
  }

  /// Through the middle between each two places, so that a quick finger leaves a curve and no corners.
  Path _smooth() {
    final path = Path()..moveTo(points.first.dx, points.first.dy);
    for (var i = 1; i < points.length - 1; i++) {
      final middle = (points[i] + points[i + 1]) / 2;
      path.quadraticBezierTo(points[i].dx, points[i].dy, middle.dx, middle.dy);
    }
    return path..lineTo(points.last.dx, points.last.dy);
  }
}
