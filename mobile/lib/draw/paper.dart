import 'dart:math';

import 'package:flutter/gestures.dart';
import 'package:material_ui/material_ui.dart';

import '../look/look.dart';
import 'painting.dart';
import 'steps.dart';

/// What the finger does.
class Hold {
  const Hold({
    required this.brush,
    required this.color,
    required this.size,
    this.put,
  });

  /// A line begins at this place with the brush, or something is put there. Null: it fills.
  MarkStep? begin(Offset at) =>
      put?.call(at) ??
      (brush == null ? null : StrokeStep(brush!, color, size, [at]));

  final Brush? brush;

  /// A sticker or a stamp for this place.
  final MarkStep Function(Offset at)? put;
  final Color color;
  final double size;
}

/// The sheet of paper. One finger draws or fills, two fingers move it and make it larger.
class Paper extends StatefulWidget {
  const Paper({super.key, required this.painting, required this.hold});

  final Painting painting;
  final Hold hold;

  @override
  State<Paper> createState() => _PaperState();
}

class _PaperState extends State<Paper> {
  static const _closest = 8.0;

  final _fingers = <int, Offset>{};

  /// How much larger than the whole page, and how far the page's middle is from the middle of the screen.
  double _zoom = 1;
  Offset _shift = Offset.zero;
  Size _space = Size.zero;

  /// Two fingers were down: until all are up, nothing is drawn.
  bool _moving = false;
  Offset? _touchedAt;

  Painting get _painting => widget.painting;
  double get _fit =>
      min(_space.width / _painting.width, _space.height / _painting.height);
  double get _scale => _fit * _zoom;
  Offset get _corner =>
      _space.center(Offset.zero) +
      _shift -
      Offset(_painting.width * _scale / 2, _painting.height * _scale / 2);

  Offset _onPage(Offset at) => (at - _corner) / _scale;

  void _down(PointerDownEvent event) {
    _fingers[event.pointer] = event.localPosition;
    if (_fingers.length > 1) {
      _moving = true;
      _touchedAt = null;
      _painting.dropLive();
      return;
    }
    if (_moving) return;
    final at = _onPage(event.localPosition);
    if (widget.hold.begin(at) case final mark?) {
      _painting.begin(mark);
    } else {
      _touchedAt = event.localPosition;
    }
  }

  void _move(PointerMoveEvent event) {
    if (!_fingers.containsKey(event.pointer)) return;
    if (!_moving) {
      _fingers[event.pointer] = event.localPosition;
      _painting.move(_onPage(event.localPosition));
      return;
    }
    if (_fingers.length < 2) return;
    final (middle, apart) = _pinch();
    _fingers[event.pointer] = event.localPosition;
    final (middleNow, apartNow) = _pinch();
    setState(() {
      final under = _onPage(middle);
      _zoom = (_zoom * (apart > 0 ? apartNow / apart : 1)).clamp(1, _closest);
      // The place between the fingers stays between the fingers.
      _shift += middleNow - (_corner + under * _scale);
      final free = Offset(
        max(0, (_painting.width * _scale - _space.width) / 2 + 24),
        max(0, (_painting.height * _scale - _space.height) / 2 + 24),
      );
      _shift = _zoom == 1
          ? Offset.zero
          : Offset(
              _shift.dx.clamp(-free.dx, free.dx),
              _shift.dy.clamp(-free.dy, free.dy),
            );
    });
  }

  (Offset, double) _pinch() {
    final [a, b, ...] = _fingers.values.toList();
    return ((a + b) / 2, (a - b).distance);
  }

  void _up(PointerEvent event) {
    _fingers.remove(event.pointer);
    final touched = _touchedAt;
    _touchedAt = null;
    if (_moving) {
      _moving = _fingers.isNotEmpty;
      return;
    }
    if (event is PointerCancelEvent) return _painting.dropLive();
    if (touched != null) {
      if ((event.localPosition - touched).distance < 2 * kTouchSlop) {
        _painting.fill(_onPage(touched), widget.hold.color);
      }
      return;
    }
    _painting.end();
  }

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, space) {
      _space = space.biggest;
      return Listener(
        behavior: HitTestBehavior.opaque,
        onPointerDown: _down,
        onPointerMove: _move,
        onPointerUp: _up,
        onPointerCancel: _up,
        child: ClipRect(
          child: RepaintBoundary(
            child: CustomPaint(
              size: Size.infinite,
              painter: _PaperPainter(_painting, _corner, _scale),
            ),
          ),
        ),
      );
    },
  );
}

class _PaperPainter extends CustomPainter {
  _PaperPainter(this.painting, this.corner, this.scale)
    : super(repaint: painting);

  final Painting painting;
  final Offset corner;
  final double scale;

  @override
  void paint(Canvas canvas, Size size) {
    canvas
      ..translate(corner.dx, corner.dy)
      ..scale(scale);
    painting.paintWhole(canvas);
    canvas.drawRect(
      Rect.fromLTWH(
        0,
        0,
        painting.width.toDouble(),
        painting.height.toDouble(),
      ),
      Paint()
        ..style = PaintingStyle.stroke
        ..strokeWidth = 3 / scale
        ..color = Hue.line,
    );
  }

  @override
  bool shouldRepaint(_PaperPainter old) =>
      old.painting != painting || old.corner != corner || old.scale != scale;
}
