import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart' hide Badge;

import '../books/shelf.dart';
import '../data/badges.dart';
import '../data/my_shelf.dart';
import '../data/remote_settings.dart';
import '../draw/artworks.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../parts/part.dart';
import '../play/my_games.dart';
import 'badge_view.dart';
import 'mine_page.dart';
import 'work_tile.dart';

const _part = Part.mine;

/// The child's own world: what it drew, what it won, and the books it loves.
class MineScreen extends StatefulWidget {
  const MineScreen({super.key});

  @override
  State<MineScreen> createState() => _MineScreenState();
}

class _MineScreenState extends State<MineScreen> {
  late final _badges = context.read<Badges>();

  @override
  void initState() {
    super.initState();
    _badges;
  }

  @override
  void dispose() {
    _badges.seen(); // "New" stays until the child leaves.
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final text = Theme.of(context).textTheme;
    final works = context.watch<Artworks>().state;
    final shelf = context.watch<MyShelf>();
    final stars = context.select((MyGames g) => g.allStars);
    Widget title(String what) =>
        Semantics(header: true, child: Text(what, style: text.titleLarge));
    return ColoredBox(
      color: _part.ground,
      child: ListView(
        padding:
            const EdgeInsets.fromLTRB(16, 16, 16, 24) +
            MediaQuery.paddingOf(context),
        children: [
          Wrap(
            alignment: WrapAlignment.spaceBetween,
            crossAxisAlignment: WrapCrossAlignment.center,
            spacing: 12,
            runSpacing: 8,
            children: [
              Semantics(
                header: true,
                child: Text(_part.title(words), style: text.headlineMedium),
              ),
              if (stars > 0) StarCount(stars),
            ],
          ),
          const SizedBox(height: 16),
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: FilledButton.icon(
              onPressed: () => context.push('/new-drawing'),
              style: FilledButton.styleFrom(
                backgroundColor: _part.crayon,
                foregroundColor: _part.onCrayon,
              ),
              icon: const Icon(Icons.draw_rounded),
              label: Text(words.drawNew),
            ),
          ),
          const SizedBox(height: 24),
          title(words.myPictures),
          const SizedBox(height: 12),
          if (works.isEmpty)
            Row(
              spacing: 16,
              children: [
                ExcludeSemantics(child: Image.asset(_part.child, height: 120)),
                Expanded(child: Text(words.mineEmpty, style: text.bodyLarge)),
              ],
            )
          else ...[
            SingleChildScrollView(
              scrollDirection: Axis.horizontal,
              clipBehavior: Clip.none,
              child: Row(
                spacing: 12,
                children: [
                  for (final work in works.take(10))
                    SizedBox(
                      width: 132,
                      height: 176,
                      child: WorkTile(
                        key: ValueKey(work.id),
                        work: work,
                        onTap: () => context.push('/picture/${work.id}'),
                      ),
                    ),
                ],
              ),
            ),
          ],
          if (works.isNotEmpty || context.read<Artworks>().bin.isNotEmpty) ...[
            const SizedBox(height: 12),
            Align(
              alignment: AlignmentDirectional.centerStart,
              child: PaperButton(
                icon: Icons.grid_view_rounded,
                label: words.showAll,
                onPressed: () => context.push('/gallery'),
              ),
            ),
          ],
          const SizedBox(height: 24),
          title(words.badges),
          const SizedBox(height: 12),
          const _NextBadges(),
          const SizedBox(height: 12),
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: PaperButton(
              icon: Icons.emoji_events_rounded,
              label: words.allBadges,
              onPressed: () => context.push('/badges'),
            ),
          ),
          for (final (name, books) in [
            (words.hearts, shelf.hearts((_) => true)),
            (words.readBefore, shelf.readBefore()),
          ])
            if (books.isNotEmpty) ShelfRow(title: name, books: books),
        ],
      ),
    );
  }
}

/// The newest badges, and the next one of each kind.
class _NextBadges extends StatelessWidget {
  const _NextBadges();

  @override
  Widget build(BuildContext context) {
    final all = context.select((SettingsCubit s) => s.state.badges);
    final won = context.watch<Badges>().state;
    final mine = [
      for (final badge in all)
        if (won.containsKey(badge.id)) badge,
    ]..sort((a, b) => won[b.id]!.at.compareTo(won[a.id]!.at));
    final next = <Deed, Badge>{};
    for (final badge in all) {
      if (!won.containsKey(badge.id)) next.putIfAbsent(badge.deed, () => badge);
    }
    return SingleChildScrollView(
      scrollDirection: Axis.horizontal,
      clipBehavior: Clip.none,
      padding: const EdgeInsets.only(top: 6),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        spacing: 12,
        children: [
          for (final badge in [...mine.take(3), ...next.values])
            SizedBox(width: 124, child: BadgeView(badge: badge)),
        ],
      ),
    );
  }
}

/// All badges there are.
class BadgesScreen extends StatelessWidget {
  const BadgesScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final all = context.select((SettingsCubit s) => s.state.badges);
    return MinePage(
      title: Words.of(context).badges,
      children: [
        SliverToBoxAdapter(
          child: Wrap(
            alignment: WrapAlignment.center,
            spacing: 12,
            runSpacing: 20,
            children: [
              for (final badge in all)
                SizedBox(width: 140, child: BadgeView(badge: badge)),
            ],
          ),
        ),
      ],
    );
  }
}

/// All stars of all games.
class StarCount extends StatelessWidget {
  const StarCount(this.stars, {super.key});

  final int stars;

  @override
  Widget build(BuildContext context) => Semantics(
    label: Words.of(context).starsWon(stars),
    excludeSemantics: true,
    child: Container(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
      decoration: BoxDecoration(
        color: Hue.paper,
        borderRadius: BorderRadius.circular(24),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        spacing: 4,
        children: [
          const Icon(Icons.star_rounded, color: Hue.orange, size: 28),
          Text('$stars', style: Theme.of(context).textTheme.titleLarge),
        ],
      ),
    ),
  );
}
