import 'package:material_ui/material_ui.dart';

import '../data/database.dart';
import '../draw/pages_screen.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../parts/part.dart';
import 'names.dart';

/// A picture the child made, in its frame. A crayon says that it isn't finished, a heart that it is a favourite.
class WorkTile extends StatelessWidget {
  const WorkTile({super.key, required this.work, required this.onTap});

  final Artwork work;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final signs = [
      if (!work.finished)
        (Icons.brush_rounded, Part.colour.crayon, words.picturesBegun),
      if (work.heart)
        (Icons.favorite_rounded, Part.mine.ground, words.picturesHearts),
    ];
    return Semantics(
      button: true,
      label: [
        nameOf(words, work.name),
        for (final (_, _, name) in signs) name,
      ].join(', '),
      excludeSemantics: true,
      onTap: onTap,
      child: GestureDetector(
        onTap: onTap,
        child: Container(
          decoration: BoxDecoration(
            color: Hue.paper,
            borderRadius: BorderRadius.circular(12),
          ),
          foregroundDecoration: BoxDecoration(
            border: Border.all(color: Hue.line, width: 3),
            borderRadius: BorderRadius.circular(12),
          ),
          clipBehavior: Clip.antiAlias,
          child: Stack(
            fit: StackFit.expand,
            children: [
              OwnPicture(key: ValueKey((work.id, work.changedAt)), work: work),
              Align(
                alignment: Alignment.bottomRight,
                child: Padding(
                  padding: const EdgeInsets.all(8),
                  child: Row(
                    mainAxisSize: MainAxisSize.min,
                    spacing: 4,
                    children: [
                      for (final (icon, color, _) in signs)
                        CircleAvatar(
                          radius: 14,
                          backgroundColor: color,
                          child: Icon(icon, size: 18, color: Hue.line),
                        ),
                    ],
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
