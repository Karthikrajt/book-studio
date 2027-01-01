import 'dart:math';

import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:material_ui/material_ui.dart' hide Badge;

import '../data/badges.dart';
import '../l10n/words.dart';
import '../look/look.dart';

String badgeName(Words words, Badge badge) => switch (badge.deed) {
  Deed.stories => words.badgeStories(badge.at),
  Deed.pictures => words.badgePictures(badge.at),
  Deed.drawings => words.badgeDrawings(badge.at),
  Deed.games => words.badgeGames(badge.at),
  Deed.stars => words.starsWon(badge.at),
};

/// One badge: in colour when it is won, and otherwise how much is left.
class BadgeView extends StatelessWidget {
  const BadgeView({super.key, required this.badge});

  final Badge badge;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final text = Theme.of(context).textTheme;
    final badges = context.watch<Badges>();
    final won = badges.state[badge.id];
    final left = max(1, badge.at - badges.done(badge.deed));
    final name = badgeName(words, badge);
    final (color, icon) = switch (badge.deed) {
      Deed.stories => (Hue.tomato, Icons.menu_book_rounded),
      Deed.pictures => (Hue.orange, Icons.brush_rounded),
      Deed.drawings => (Hue.pink, Icons.palette_rounded),
      Deed.games => (Hue.green, Icons.extension_rounded),
      Deed.stars => (Hue.blue, Icons.star_rounded),
    };
    return Semantics(
      label: won == null
          ? words.badgeLeft(name, left)
          : [words.badgeWon(name), if (!won.seen) words.badgeNew].join(' '),
      excludeSemantics: true,
      child: Column(
        children: [
          Stack(
            clipBehavior: Clip.none,
            children: [
              CustomPaint(
                size: const Size(84, 92),
                painter: _Medal(won == null ? null : color),
                child: SizedBox(
                  width: 84,
                  height: 92,
                  child: Align(
                    alignment: const Alignment(0, -.42),
                    child: Icon(
                      won == null ? Icons.lock_rounded : icon,
                      size: 34,
                      color: won == null
                          ? Hue.line.withValues(alpha: .55)
                          : color == Hue.orange
                          ? Hue.line
                          : Hue.paper,
                    ),
                  ),
                ),
              ),
              if (won != null && !won.seen)
                Positioned(
                  top: -6,
                  right: -14,
                  child: Container(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 8,
                      vertical: 2,
                    ),
                    decoration: BoxDecoration(
                      color: Hue.yellow,
                      borderRadius: BorderRadius.circular(10),
                      border: Border.all(color: Hue.line, width: 2),
                    ),
                    child: Text(words.badgeNew, style: text.labelMedium),
                  ),
                ),
            ],
          ),
          const SizedBox(height: 4),
          Text(name, textAlign: TextAlign.center, style: text.labelMedium),
          if (won == null)
            Text(
              words.toGo(left),
              textAlign: TextAlign.center,
              style: text.bodyMedium,
            ),
        ],
      ),
    );
  }
}

/// A medal with two ribbons. Null: not won yet, so only its place.
class _Medal extends CustomPainter {
  const _Medal(this.color);

  final Color? color;

  @override
  void paint(Canvas canvas, Size size) {
    final line = Paint()
      ..style = PaintingStyle.stroke
      ..strokeWidth = 3
      ..strokeJoin = StrokeJoin.round
      ..color = color == null ? Hue.line.withValues(alpha: .4) : Hue.line;
    void shape(Path path, Color color) => canvas
      ..drawPath(path, Paint()..color = color)
      ..drawPath(path, line);
    final middle = Offset(size.width / 2, 38);
    for (final side in const [-1.0, 1.0]) {
      shape(
        Path()..addPolygon([
          middle + Offset(side * 4, 22),
          middle + Offset(side * 24, 18),
          middle + Offset(side * 28, 52),
          middle + Offset(side * 17, 44),
          middle + Offset(side * 8, 52),
        ], true),
        color == null ? Hue.paper : Hue.yellow,
      );
    }
    final edge = Path();
    for (var i = 0; i <= 120; i++) {
      final way = i * 2 * pi / 120;
      final at = middle + Offset.fromDirection(way, 33 + 2.5 * cos(way * 12));
      i == 0 ? edge.moveTo(at.dx, at.dy) : edge.lineTo(at.dx, at.dy);
    }
    shape(edge..close(), color ?? Hue.paper);
  }

  @override
  bool shouldRepaint(_Medal old) => old.color != color;
}
