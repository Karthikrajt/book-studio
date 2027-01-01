import 'package:material_ui/material_ui.dart';

import '../l10n/words.dart';
import '../look/look.dart';
import 'art.dart';
import 'steps.dart';

/// Five tools for a page of a book, and two more for a free drawing. Only those that draw a line have a brush.
enum Tool {
  fill(null, Icons.format_color_fill_rounded),
  brush(Brush.brush, Icons.brush_rounded),
  pencil(Brush.pencil, Icons.edit_rounded),
  marker(Brush.marker, Icons.border_color_rounded),
  rubber(Brush.rubber, Icons.auto_fix_normal_rounded),
  sticker(null, Icons.emoji_emotions_rounded),
  stamp(null, Icons.approval_rounded);

  const Tool(this.draws, this.icon);

  final Brush? draws;
  final IconData icon;

  bool get onlyFree => this == sticker || this == stamp;

  String label(Words words) => switch (this) {
    fill => words.toolFill,
    brush => words.toolBrush,
    pencil => words.toolPencil,
    marker => words.toolMarker,
    rubber => words.toolRubber,
    sticker => words.toolSticker,
    stamp => words.toolStamp,
  };
}

/// The widths of a line, in dots of the page (1400 from left to right).
const lineSizes = [12.0, 24.0, 44.0, 76.0, 120.0];

/// The longer side of a sticker or a stamp, in the same dots.
const artSizes = [160.0, 260.0, 400.0, 560.0, 760.0];

/// The ready colours, each with its name for children who hear the screen.
List<(Color, String)> readyColors(Words words) => [
  (const Color(0xFFE23B3B), words.cRed),
  (const Color(0xFFFF8A1F), words.cOrange),
  (const Color(0xFFFFD23F), words.cYellow),
  (const Color(0xFF9ED64A), words.cLightGreen),
  (const Color(0xFF2E9E4F), words.cGreen),
  (const Color(0xFF1FB5A8), words.cTurquoise),
  (const Color(0xFF7CCBF2), words.cSky),
  (const Color(0xFF2C6FD6), words.cBlue),
  (const Color(0xFF8548C9), words.cPurple),
  (const Color(0xFFF27BB0), words.cPink),
  (const Color(0xFFF6C7A1), words.cSkin),
  (const Color(0xFF8A5A33), words.cBrown),
  (const Color(0xFF9AA3A8), words.cGrey),
  (const Color(0xFF222222), words.cBlack),
];

/// A colour, or a tool, that can be taken. The one that is held stands out like a pulled crayon.
class Take extends StatelessWidget {
  const Take({
    super.key,
    required this.name,
    required this.held,
    required this.onTap,
    required this.child,
    this.color = Hue.paper,
  });

  final String name;
  final bool held;
  final VoidCallback onTap;
  final Widget? child;
  final Color color;

  @override
  Widget build(BuildContext context) => Semantics(
    button: true,
    selected: held,
    label: name,
    excludeSemantics: true,
    onTap: onTap,
    child: Tooltip(
      message: name,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: onTap,
        child: SizedBox.square(
          dimension: touch,
          child: Center(
            child: AnimatedContainer(
              duration: const Duration(milliseconds: 120),
              width: held ? 54 : 44,
              height: held ? 54 : 44,
              alignment: Alignment.center,
              decoration: BoxDecoration(
                color: color,
                shape: BoxShape.circle,
                border: Border.all(color: Hue.line, width: held ? 5 : 2),
              ),
              child: child,
            ),
          ),
        ),
      ),
    ),
  );
}

/// Any colour: which one, and how light.
Future<Color?> mixColor(BuildContext context, Color now) {
  var mixed = HSLColor.fromColor(now);
  if (mixed.saturation < .2) mixed = const HSLColor.fromAHSL(1, 200, .8, .5);
  return showModalBottomSheet<Color>(
    context: context,
    isScrollControlled: true,
    backgroundColor: Hue.paper,
    builder: (context) => StatefulBuilder(
      builder: (context, change) {
        Widget strip(List<Color> colors, double at, ValueChanged<double> set) =>
            Stack(
              alignment: Alignment.center,
              children: [
                Container(
                  height: 32,
                  margin: const EdgeInsets.symmetric(horizontal: 12),
                  decoration: BoxDecoration(
                    gradient: LinearGradient(colors: colors),
                    borderRadius: BorderRadius.circular(16),
                    border: Border.all(color: Hue.line, width: 2),
                  ),
                ),
                SliderTheme(
                  data: const SliderThemeData(
                    trackHeight: 0,
                    thumbColor: Hue.line,
                    activeTrackColor: Colors.transparent,
                    inactiveTrackColor: Colors.transparent,
                    thumbShape: RoundSliderThumbShape(enabledThumbRadius: 20),
                  ),
                  child: SizedBox(
                    height: touch,
                    child: Slider(value: at, onChanged: set),
                  ),
                ),
              ],
            );
        return SafeArea(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: Column(
              spacing: 16,
              children: [
                CircleAvatar(radius: 40, backgroundColor: mixed.toColor()),
                strip(
                  [
                    for (var hue = 0.0; hue <= 360; hue += 40)
                      HSLColor.fromAHSL(1, hue, .8, .5).toColor(),
                  ],
                  mixed.hue / 360,
                  (v) => change(() => mixed = mixed.withHue(v * 360)),
                ),
                strip(
                  [
                    for (final light in const [.1, .3, .5, .7, .92])
                      mixed.withLightness(light).toColor(),
                  ],
                  ((mixed.lightness - .1) / .82).clamp(0, 1),
                  (v) =>
                      change(() => mixed = mixed.withLightness(.1 + v * .82)),
                ),
                FilledButton(
                  onPressed: () => Navigator.pop(context, mixed.toColor()),
                  child: Text(Words.of(context).takeColour),
                ),
              ],
            ),
          ),
        );
      },
    ),
  );
}

/// Something to put on the paper, and how large. Returns what was taken; [onSize] is told at once.
Future<T?> chooseArt<T>(
  BuildContext context, {
  required String title,
  required List<(T, String, CustomPainter)> all,
  int? size,
  ValueChanged<int>? onSize,
  double shape = 1,
}) => showModalBottomSheet<T>(
  context: context,
  isScrollControlled: true,
  backgroundColor: Hue.paper,
  builder: (context) => StatefulBuilder(
    builder: (context, change) => SafeArea(
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: Column(
          spacing: 12,
          children: [
            Semantics(
              header: true,
              child: Text(title, style: Theme.of(context).textTheme.titleLarge),
            ),
            if (size != null)
              Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  for (var i = 0; i < artSizes.length; i++)
                    Take(
                      name: Words.of(context).howLarge(i + 1),
                      held: i == size,
                      onTap: () {
                        change(() => size = i);
                        onSize?.call(i);
                      },
                      child: Icon(
                        Icons.star_rounded,
                        color: Hue.line,
                        size: 12 + i * 6,
                      ),
                    ),
                ],
              ),
            Wrap(
              alignment: WrapAlignment.center,
              spacing: 8,
              runSpacing: 8,
              children: [
                for (final (what, name, painter) in all)
                  Semantics(
                    button: true,
                    label: name,
                    excludeSemantics: true,
                    onTap: () => Navigator.pop(context, what),
                    child: GestureDetector(
                      behavior: HitTestBehavior.opaque,
                      onTap: () => Navigator.pop(context, what),
                      child: CustomPaint(
                        size: Size(80, 80 / shape),
                        painter: painter,
                      ),
                    ),
                  ),
              ],
            ),
          ],
        ),
      ),
    ),
  ),
);

/// Draws one sticker, stamp or ground in the space it gets.
class ArtPainter extends CustomPainter {
  const ArtPainter(this.art, {this.color = Hue.line});

  final Enum art;
  final Color color;

  @override
  void paint(Canvas canvas, Size size) {
    final (middle, side) = (size.center(Offset.zero), size.shortestSide);
    switch (art) {
      case final Sticker art:
        art.paint(canvas, middle, side);
      case final Stamp art:
        art.paint(canvas, middle, side, color);
      case final Ground art:
        canvas.clipRRect(
          RRect.fromRectAndRadius(
            Offset.zero & size,
            const Radius.circular(10),
          ),
        );
        art.paint(canvas, size);
    }
  }

  @override
  bool shouldRepaint(ArtPainter old) => old.art != art || old.color != color;
}
