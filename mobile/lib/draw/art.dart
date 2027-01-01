import 'dart:math';
import 'dart:ui' as ui;

import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart' hide Step;

/// What lies below a free drawing. All of it is drawn by the app, so it is sharp in every size and needs no network.
enum Ground {
  meadow,
  beach,
  sea,
  snow,
  night,
  space;

  void paint(Canvas canvas, Size size) {
    final (w, h) = (size.width, size.height);
    void fill(int top, int bottom) => canvas.drawRect(
      Offset.zero & size,
      Paint()
        ..shader = ui.Gradient.linear(Offset.zero, Offset(0, h), [
          Color(top),
          Color(bottom),
        ]),
    );
    void hill(double y, double rise, int color, [double from = 0]) =>
        canvas.drawPath(
          Path()
            ..moveTo(0, h)
            ..lineTo(0, h * y)
            ..cubicTo(
              w * (.25 + from),
              h * (y - rise),
              w * (.6 + from),
              h * (y + rise),
              w,
              h * (y - rise / 3),
            )
            ..lineTo(w, h)
            ..close(),
          Paint()..color = Color(color),
        );
    void dot(double x, double y, double r, int color) => canvas.drawCircle(
      Offset(w * x, h * y),
      w * r,
      Paint()..color = Color(color),
    );
    void cloud(double x, double y, double s, [int color = 0xFFFFFFFF]) {
      dot(x - .07 * s, y, .05 * s, color);
      dot(x, y - .02 * s, .075 * s, color);
      dot(x + .08 * s, y, .055 * s, color);
      canvas.drawRRect(
        RRect.fromRectAndRadius(
          Rect.fromLTRB(
            w * (x - .11 * s),
            h * y,
            w * (x + .13 * s),
            h * y + w * .055 * s,
          ),
          Radius.circular(w * .03 * s),
        ),
        Paint()..color = Color(color),
      );
    }

    void stars(int seed, int count, double until) {
      final dice = Random(seed);
      for (var i = 0; i < count; i++) {
        dot(
          dice.nextDouble(),
          dice.nextDouble() * until,
          .002 + dice.nextDouble() * .005,
          0xFFFFF6CF,
        );
      }
    }

    switch (this) {
      case meadow:
        fill(0xFFA9E0F7, 0xFFEAF9FF);
        cloud(.25, .14, 1);
        cloud(.74, .22, .8);
        hill(.66, .07, 0xFFA7DB8A, .1);
        hill(.76, -.05, 0xFF83C76B);
        hill(.88, .04, 0xFF62AF52, -.05);
      case beach:
        fill(0xFF9FDCF5, 0xFFDFF6FD);
        dot(.8, .13, .08, 0xFFFFD86B);
        canvas.drawRect(
          Rect.fromLTWH(0, h * .5, w, h * .2),
          Paint()..color = const Color(0xFF49B4D6),
        );
        hill(.66, .02, 0xFFBFE9F2);
        hill(.69, .025, 0xFFF7DFA4);
      case sea:
        fill(0xFF8FDCEB, 0xFF1F7FB0);
        for (var i = 0; i < 4; i++) {
          canvas.drawPath(
            Path()
              ..moveTo(w * (.08 + i * .25), 0)
              ..lineTo(w * (.18 + i * .25), 0)
              ..lineTo(w * (.1 + i * .22), h * .7)
              ..lineTo(w * (-.1 + i * .22), h * .7)
              ..close(),
            Paint()..color = const Color(0x22FFFFFF),
          );
        }
        hill(.9, .03, 0xFFF1D79B);
        for (final (x, tall) in [
          (.1, .2),
          (.18, .13),
          (.86, .24),
          (.94, .15),
        ]) {
          canvas.drawPath(
            Path()
              ..moveTo(w * x, h * .93)
              ..cubicTo(
                w * (x - .06),
                h * (.93 - tall / 3),
                w * (x + .07),
                h * (.93 - tall * .6),
                w * x,
                h * (.93 - tall),
              ),
            Paint()
              ..style = PaintingStyle.stroke
              ..strokeCap = StrokeCap.round
              ..strokeWidth = w * .024
              ..color = const Color(0xFF2E9A6B),
          );
        }
      case snow:
        fill(0xFFB9D9F2, 0xFFEFF7FD);
        hill(.68, .06, 0xFFDDEBF7);
        hill(.78, -.05, 0xFFFFFFFF);
        final dice = Random(4);
        for (var i = 0; i < 70; i++) {
          dot(
            dice.nextDouble(),
            dice.nextDouble() * .75,
            .004 + dice.nextDouble() * .006,
            0xFFFFFFFF,
          );
        }
      case night:
        fill(0xFF16326B, 0xFF4B5FA8);
        stars(7, 60, .6);
        dot(.78, .15, .085, 0xFFFFEFB5);
        dot(.745, .135, .075, 0xFF1D3971);
        hill(.78, .05, 0xFF24477A);
        hill(.87, -.03, 0xFF1A3560);
      case space:
        fill(0xFF1B1440, 0xFF3A2470);
        stars(3, 110, 1);
        dot(.2, .2, .11, 0xFFF08A5B);
        dot(.17, .185, .03, 0xFFF6AC84);
        dot(.23, .215, .02, 0xFFF6AC84);
        dot(.82, .72, .15, 0xFF57B7C9);
        canvas
          ..save()
          ..translate(w * .82, h * .72)
          ..rotate(-.35)
          ..drawOval(
            Rect.fromCenter(
              center: Offset.zero,
              width: w * .46,
              height: w * .1,
            ),
            Paint()
              ..style = PaintingStyle.stroke
              ..strokeWidth = w * .016
              ..color = const Color(0xFFFFD98A),
          )
          ..restore();
    }
  }
}

/// A shape in the chosen colour, like a rubber stamp.
enum Stamp {
  star(Icons.star_rounded),
  heart(Icons.favorite_rounded),
  flower(Icons.local_florist_rounded),
  paw(Icons.pets_rounded),
  leaf(Icons.eco_rounded),
  flake(Icons.ac_unit_rounded),
  moon(Icons.nightlight_round),
  cloud(Icons.cloud_rounded),
  bolt(Icons.bolt_rounded),
  note(Icons.music_note_rounded),
  car(Icons.directions_car_rounded),
  rocket(Icons.rocket_launch_rounded);

  const Stamp(this.icon);

  final IconData icon;

  void paint(Canvas canvas, Offset middle, double size, Color color) {
    final sign = TextPainter(
      textDirection: TextDirection.ltr,
      text: TextSpan(
        text: String.fromCharCode(icon.codePoint),
        style: TextStyle(
          fontFamily: icon.fontFamily,
          package: icon.fontPackage,
          fontSize: size,
          height: 1,
          color: color,
        ),
      ),
    )..layout();
    sign
      ..paint(canvas, middle - sign.size.center(Offset.zero))
      ..dispose();
  }
}

/// A coloured picture to put on the paper: the children of the brand, and things the app draws.
enum Sticker {
  brothers('brothers'),
  boy('friend-boy'),
  girl('friend-girl'),
  little('friend-little'),
  grandma('ny-grandma'),
  sun,
  rainbow,
  flower,
  tree,
  house,
  balloon,
  butterfly,
  fish;

  const Sticker([this._file]);

  /// Null: the app draws it.
  final String? _file;

  static final _ready = <Sticker, ui.Image>{};

  /// Has to be done once before the sticker can be seen.
  Future<void> load() async {
    final file = _file;
    if (file == null || _ready.containsKey(this)) return;
    final bytes = await rootBundle.load('assets/pictures/$file.webp');
    final codec = await ui.instantiateImageCodec(bytes.buffer.asUint8List());
    _ready[this] = (await codec.getNextFrame()).image;
  }

  /// [size] is the longer side.
  void paint(Canvas canvas, Offset middle, double size) {
    if (_file != null) {
      final image = _ready[this];
      if (image == null) return;
      final scale = size / max(image.width, image.height);
      canvas.drawImageRect(
        image,
        Rect.fromLTWH(0, 0, image.width.toDouble(), image.height.toDouble()),
        Rect.fromCenter(
          center: middle,
          width: image.width * scale,
          height: image.height * scale,
        ),
        Paint()..filterQuality = FilterQuality.medium,
      );
      return;
    }
    canvas
      ..save()
      ..translate(middle.dx, middle.dy)
      ..scale(size / 100);
    _draw(canvas);
    canvas.restore();
  }

  /// In a square of 100, its middle at 0.
  void _draw(Canvas canvas) {
    final line = Paint()
      ..style = PaintingStyle.stroke
      ..strokeWidth = 3
      ..strokeCap = StrokeCap.round
      ..strokeJoin = StrokeJoin.round
      ..color = const Color(0xFF173B2C);
    Paint ink(int color) => Paint()..color = Color(color);
    void shape(Path path, int color) => canvas
      ..drawPath(path, ink(color))
      ..drawPath(path, line);
    void round(double x, double y, double r, int color, {bool edge = true}) {
      canvas.drawCircle(Offset(x, y), r, ink(color));
      if (edge) canvas.drawCircle(Offset(x, y), r, line);
    }

    Path oval(double x, double y, double w, double h) =>
        Path()
          ..addOval(Rect.fromCenter(center: Offset(x, y), width: w, height: h));
    void eye(double x, double y) => round(x, y, 2.6, 0xFF173B2C, edge: false);
    void smile(double x, double y, double r) => canvas.drawArc(
      Rect.fromCircle(center: Offset(x, y), radius: r),
      .35,
      pi - .7,
      false,
      line,
    );

    switch (this) {
      case sun:
        for (var i = 0; i < 12; i++) {
          final way = Offset.fromDirection(i * pi / 6);
          canvas.drawLine(
            way * 33,
            way * (i.isEven ? 46 : 41),
            Paint()
              ..strokeWidth = 6
              ..strokeCap = StrokeCap.round
              ..color = const Color(0xFFFF9F1C),
          );
        }
        round(0, 0, 27, 0xFFFFD23F);
        eye(-9, -4);
        eye(9, -4);
        smile(0, 2, 11);
      case rainbow:
        for (final (i, color) in const [
          0xFFE23B3B,
          0xFFFF8A1F,
          0xFFFFD23F,
          0xFF2E9E4F,
          0xFF2C6FD6,
          0xFF8548C9,
        ].indexed) {
          canvas.drawArc(
            Rect.fromCircle(center: const Offset(0, 24), radius: 44 - i * 5),
            pi,
            pi,
            false,
            Paint()
              ..style = PaintingStyle.stroke
              ..strokeWidth = 5.4
              ..color = Color(color),
          );
        }
        for (final x in const [-32.0, 32.0]) {
          for (final (dx, r) in const [(-8.0, 8.0), (8.0, 8.0), (0.0, 11.0)]) {
            round(x + dx, 24, r, 0xFFF2F8FB, edge: false);
          }
        }
      case flower:
        canvas.drawLine(
          const Offset(0, 8),
          const Offset(0, 46),
          line
            ..strokeWidth = 5
            ..color = const Color(0xFF2E9E4F),
        );
        line
          ..strokeWidth = 3
          ..color = const Color(0xFF173B2C);
        shape(oval(11, 34, 20, 10), 0xFF7CC45A);
        for (var i = 0; i < 6; i++) {
          final at = Offset.fromDirection(i * pi / 3) * 17;
          round(at.dx, at.dy - 12, 12, 0xFFF27BB0);
        }
        round(0, -12, 11, 0xFFFFD23F);
      case tree:
        shape(
          Path()..addRRect(
            RRect.fromRectAndRadius(
              const Rect.fromLTWH(-7, 8, 14, 38),
              const Radius.circular(4),
            ),
          ),
          0xFF9A6A3F,
        );
        var leaves = Path();
        for (final (x, y, r) in const [
          (-20.0, 2.0, 18.0),
          (20.0, 2.0, 18.0),
          (0.0, -20.0, 25.0),
          (0.0, 2.0, 18.0),
        ]) {
          leaves = Path.combine(
            PathOperation.union,
            leaves,
            oval(x, y, r * 2, r * 2),
          );
        }
        shape(leaves, 0xFF5DB758);
        for (final (x, y) in const [(-16.0, 0.0), (8.0, -24.0), (20.0, 4.0)]) {
          round(x, y, 4.5, 0xFFE23B3B, edge: false);
        }
      case house:
        shape(
          Path()..addRect(const Rect.fromLTWH(-32, -6, 64, 50)),
          0xFFFFE2A8,
        );
        shape(
          Path()..addPolygon(const [
            Offset(-43, -4),
            Offset(0, -45),
            Offset(43, -4),
          ], true),
          0xFFD93A43,
        );
        shape(
          Path()..addRRect(
            RRect.fromRectAndCorners(
              const Rect.fromLTWH(-22, 14, 19, 30),
              topLeft: const Radius.circular(9),
              topRight: const Radius.circular(9),
            ),
          ),
          0xFF2C6FD6,
        );
        shape(Path()..addRect(const Rect.fromLTWH(7, 10, 17, 17)), 0xFFCFEFFA);
        canvas
          ..drawLine(const Offset(15.5, 10), const Offset(15.5, 27), line)
          ..drawLine(const Offset(7, 18.5), const Offset(24, 18.5), line);
      case balloon:
        canvas.drawPath(
          Path()
            ..moveTo(0, 18)
            ..cubicTo(8, 28, -8, 36, 2, 48),
          line,
        );
        shape(oval(0, -14, 54, 62), 0xFFE23B3B);
        shape(
          Path()..addPolygon(const [
            Offset(0, 16),
            Offset(-6, 24),
            Offset(6, 24),
          ], true),
          0xFFE23B3B,
        );
        canvas.drawOval(const Rect.fromLTWH(-18, -36, 10, 16), ink(0xAAFFFFFF));
      case butterfly:
        for (final side in const [-1.0, 1.0]) {
          shape(oval(side * 21, -14, 36, 38), 0xFF8548C9);
          shape(oval(side * 17, 18, 28, 28), 0xFFFF8A1F);
          round(side * 22, -14, 7, 0xFFFFD23F, edge: false);
          round(side * 17, 18, 5, 0xFFFFF2C2, edge: false);
          canvas.drawPath(
            Path()
              ..moveTo(0, -24)
              ..quadraticBezierTo(side * 4, -38, side * 13, -41),
            line,
          );
        }
        shape(oval(0, 1, 11, 54), 0xFF173B2C);
      case fish:
        shape(
          Path()..addPolygon(const [
            Offset(20, 0),
            Offset(46, -22),
            Offset(40, 0),
            Offset(46, 22),
          ], true),
          0xFFFFD23F,
        );
        shape(oval(-8, 0, 72, 50), 0xFFFF8A1F);
        for (final x in const [-8.0, 8.0]) {
          canvas.drawArc(
            Rect.fromCenter(center: Offset(x, 0), width: 18, height: 34),
            -pi / 2,
            pi,
            false,
            line..color = const Color(0xFFFFF2C2),
          );
        }
        line.color = const Color(0xFF173B2C);
        round(-26, -7, 6, 0xFFFFFFFF);
        eye(-27, -7);
        canvas.drawArc(
          const Rect.fromLTWH(-38, 2, 14, 10),
          .2,
          pi * .6,
          false,
          line,
        );
      default:
    }
  }
}
