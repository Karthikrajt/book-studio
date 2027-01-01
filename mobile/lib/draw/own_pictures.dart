import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../l10n/words.dart';
import '../mine/work_tile.dart';
import 'artworks.dart';

/// Pictures the child began and hasn't called done.
class OwnPictures extends StatelessWidget {
  const OwnPictures({super.key});

  @override
  Widget build(BuildContext context) {
    final begun = context
        .watch<Artworks>()
        .state
        .where((a) => a.book != null && !a.finished)
        .take(10)
        .toList();
    if (begun.isEmpty) return const SizedBox();
    return Padding(
      padding: const EdgeInsets.only(bottom: 24),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        spacing: 12,
        children: [
          Semantics(
            header: true,
            child: Text(
              Words.of(context).carryOn,
              style: Theme.of(context).textTheme.titleLarge,
            ),
          ),
          SingleChildScrollView(
            scrollDirection: Axis.horizontal,
            clipBehavior: Clip.none,
            child: Row(
              spacing: 12,
              children: [
                for (final work in begun)
                  SizedBox(
                    width: 120,
                    height: 160,
                    child: WorkTile(
                      key: ValueKey(work.id),
                      work: work,
                      onTap: () => context.push('/draw/${work.id}'),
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
