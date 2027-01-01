import 'dart:ui';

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

/// Colour over the whole area at this place, whatever is there.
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

enum Brush { brush, pencil, marker, rubber }

class StrokeStep extends Step {
  StrokeStep(this.brush, this.color, this.size, this.points);

  final Brush brush;
  final Color color;
  final double size;
  final List<Offset> points;
  Path? _path;

  /// A place closer than this to the last one adds nothing.
  static const _near = 3.0;

  void add(Offset point) {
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
