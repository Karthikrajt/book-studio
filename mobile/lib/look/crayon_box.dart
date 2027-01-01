import 'package:material_ui/material_ui.dart';

import '../l10n/words.dart';
import '../parts/part.dart';
import 'look.dart';

/// The app's menu: a box with five crayons. The chosen one stands up.
class CrayonBox extends StatelessWidget {
  const CrayonBox({super.key, required this.chosen, required this.onChoose});

  final Part? chosen;
  final ValueChanged<Part> onChoose;

  // The chosen crayon springs a little too high first, so there is room above it.
  static const _box = 68.0, _down = 20.0, _up = 46.0, _spring = 6.0;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final below = MediaQuery.viewPaddingOf(context).bottom;
    return SizedBox(
      height: _box + _up + _spring + below,
      child: Stack(
        children: [
          Positioned(
            left: 0,
            right: 0,
            bottom: 0,
            height: _box + below,
            child: const DecoratedBox(
              decoration: BoxDecoration(
                color: Hue.yellow,
                border: Border(top: BorderSide(color: Hue.line, width: 4)),
              ),
            ),
          ),
          Padding(
            padding: EdgeInsets.only(left: 4, right: 4, bottom: below),
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                for (final part in Part.values)
                  Expanded(
                    child: _Crayon(
                      part: part,
                      label: part.label(words),
                      up: part == chosen,
                      onTap: () => onChoose(part),
                    ),
                  ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _Crayon extends StatelessWidget {
  const _Crayon({
    required this.part,
    required this.label,
    required this.up,
    required this.onTap,
  });

  final Part part;
  final String label;
  final bool up;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final still = MediaQuery.disableAnimationsOf(context);
    return Semantics(
      button: true,
      selected: up,
      label: label,
      excludeSemantics: true,
      onTap: onTap,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: onTap,
        child: Column(
          mainAxisAlignment: MainAxisAlignment.end,
          children: [
            AnimatedContainer(
              duration: still
                  ? Duration.zero
                  : const Duration(milliseconds: 220),
              curve: Curves.easeOutBack,
              width: 52,
              height: 40 + (up ? CrayonBox._up : CrayonBox._down),
              child: CustomPaint(
                painter: _CrayonPainter(part.crayon),
                child: Padding(
                  padding: const EdgeInsets.only(top: 14),
                  child: Icon(part.icon, color: part.onCrayon, size: 26),
                ),
              ),
            ),
            SizedBox(
              height: 28,
              child: FittedBox(
                fit: BoxFit.scaleDown,
                child: Text(
                  label,
                  style: Theme.of(context).textTheme.labelMedium,
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _CrayonPainter extends CustomPainter {
  const _CrayonPainter(this.colour);

  final Color colour;

  @override
  void paint(Canvas canvas, Size size) {
    final middle = size.width / 2;
    final tip = Path()
      ..moveTo(middle - 13, 15)
      ..lineTo(middle - 5, 0)
      ..lineTo(middle + 5, 0)
      ..lineTo(middle + 13, 15)
      ..close();
    final body = RRect.fromRectAndCorners(
      Rect.fromLTRB(0, 14, size.width, size.height),
      topLeft: const Radius.circular(8),
      topRight: const Radius.circular(8),
    );
    final paint = Paint()..color = colour;
    canvas
      ..drawPath(tip, paint)
      ..drawRRect(body, paint);
  }

  @override
  bool shouldRepaint(_CrayonPainter old) => old.colour != colour;
}
