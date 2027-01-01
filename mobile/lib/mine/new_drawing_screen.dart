import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../draw/art.dart';
import '../draw/starters.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import 'mine_page.dart';

/// What to draw on: an empty sheet or a place.
class NewDrawingScreen extends StatefulWidget {
  const NewDrawingScreen({super.key});

  @override
  State<NewDrawingScreen> createState() => _NewDrawingScreenState();
}

class _NewDrawingScreenState extends State<NewDrawingScreen> {
  late final _stickers = Future.wait([
    for (final art in Sticker.values) art.load(),
  ]);

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    return MinePage(
      title: words.drawOn,
      children: [
        FutureBuilder(
          future: _stickers,
          builder: (context, loaded) => SliverGrid.extent(
            maxCrossAxisExtent: 220,
            childAspectRatio: starterSheet.width / starterSheet.height,
            mainAxisSpacing: 16,
            crossAxisSpacing: 16,
            children: [
              for (final starter in Starter.values)
                _Sheet(
                  starter: starter,
                  name: words.thing(starter.name),
                  // Painted again once the pictures of the children are there.
                  key: ValueKey((starter, loaded.connectionState)),
                ),
            ],
          ),
        ),
      ],
    );
  }
}

class _Sheet extends StatelessWidget {
  const _Sheet({super.key, required this.starter, required this.name});

  final Starter starter;
  final String name;

  @override
  Widget build(BuildContext context) {
    void open() => context.pushReplacement('/new-drawing/${starter.name}');
    return Semantics(
      button: true,
      label: name,
      excludeSemantics: true,
      onTap: open,
      child: GestureDetector(
        onTap: open,
        child: Container(
          clipBehavior: Clip.antiAlias,
          decoration: BoxDecoration(
            color: Hue.paper,
            borderRadius: BorderRadius.circular(12),
          ),
          foregroundDecoration: BoxDecoration(
            border: Border.all(color: Hue.line, width: 3),
            borderRadius: BorderRadius.circular(12),
          ),
          child: CustomPaint(painter: StarterPainter(starter)),
        ),
      ),
    );
  }
}
