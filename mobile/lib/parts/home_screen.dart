import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../books/shelf.dart';
import '../data/downloads.dart';
import '../data/library.dart';
import '../data/my_shelf.dart';
import '../data/remote_settings.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../mine/mine_screen.dart';
import '../play/my_games.dart';

/// The first screen: the children, and rows of books.
class HomeScreen extends StatelessWidget {
  const HomeScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final text = Theme.of(context).textTheme;
    return CustomScrollView(
      slivers: [
        SliverToBoxAdapter(
          child: Container(
            color: Hue.sky,
            height: MediaQuery.sizeOf(context).height * .42,
            child: Stack(
              fit: StackFit.expand,
              children: [
                const ExcludeSemantics(
                  child: Image(
                    image: AssetImage('assets/pictures/ny-land.webp'),
                    fit: BoxFit.cover,
                    alignment: Alignment.bottomCenter,
                  ),
                ),
                const Align(
                  alignment: Alignment(.1, 1),
                  child: FractionallySizedBox(
                    heightFactor: .68,
                    child: ExcludeSemantics(
                      child: Image(
                        image: AssetImage('assets/pictures/brothers.webp'),
                      ),
                    ),
                  ),
                ),
                SafeArea(
                  bottom: false,
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Row(
                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Image.asset(
                          'assets/pictures/logo-emblem.webp',
                          width: 64,
                          semanticLabel: words.appName,
                        ),
                        if (context.select((MyGames g) => g.allStars)
                            case final stars when stars > 0)
                          StarCount(stars),
                        IconButton.filled(
                          onPressed: () => context.go('/grown-ups'),
                          tooltip: words.grownups,
                          style: IconButton.styleFrom(
                            backgroundColor: Hue.paper,
                            foregroundColor: Hue.line,
                            fixedSize: const Size.square(touch),
                          ),
                          icon: const Icon(Icons.lock_rounded),
                        ),
                      ],
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
        SliverPadding(
          padding:
              const EdgeInsets.all(24) +
              EdgeInsets.only(bottom: MediaQuery.paddingOf(context).bottom),
          sliver: SliverList.list(
            children: [
              if (context.select((SettingsCubit s) => s.state.updateNeeded))
                const _UpdateNote(),
              Semantics(
                header: true,
                child: Text(words.hello, style: text.headlineMedium),
              ),
              const SizedBox(height: 8),
              const _Rows(),
            ],
          ),
        ),
      ],
    );
  }
}

/// The rows the server sends. A row this app has no name for isn't shown.
class _Rows extends StatefulWidget {
  const _Rows();

  @override
  State<_Rows> createState() => _RowsState();
}

class _RowsState extends State<_Rows> {
  late final _home = context.read<Library>().home;

  @override
  void initState() {
    super.initState();
    _home.refresh();
  }

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final shelf = context.watch<MyShelf>();
    final begun = shelf.carryOn().take(10).toList();
    final here = [
      for (final download in context.watch<Downloads>().state)
        if (download.progress == Progress.ready) download.card,
    ];
    return BlocBuilder<Kept<List<BookRow>>, Shown<List<BookRow>>>(
      bloc: _home,
      builder: (context, shown) {
        final rows = [
          for (final row in shown.what ?? const <BookRow>[])
            if ((switch (row.key) {
                  'first' => words.rowFirst,
                  'popular' => words.rowPopular,
                  'new' => words.rowNew,
                  'stories' => words.stories,
                  'colouring' => words.colour,
                  _ => null,
                })
                case final title? when row.books.isNotEmpty)
              ShelfRow(title: title, books: row.books),
        ];
        return Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            if (shown.offline)
              OfflineNote(
                text: rows.isEmpty ? words.noBooksYet : words.offline,
                onTry: () => _home.refresh(now: true),
              )
            else if (shown.what != null && rows.isEmpty)
              Text(
                words.homeEmpty,
                style: Theme.of(context).textTheme.bodyLarge,
              ),
            if (shown.offline && here.isNotEmpty)
              ShelfRow(title: words.onThisPhone, books: here),
            if (begun.isNotEmpty) ShelfRow(title: words.carryOn, books: begun),
            ...rows,
          ],
        );
      },
    );
  }
}

/// The owner asks for a newer app. What is on the phone still opens, so this is a note and not a wall.
class _UpdateNote extends StatelessWidget {
  const _UpdateNote();

  @override
  Widget build(BuildContext context) => Container(
    margin: const EdgeInsets.only(bottom: 24),
    padding: const EdgeInsets.all(16),
    decoration: BoxDecoration(
      color: Hue.yellow,
      borderRadius: BorderRadius.circular(16),
    ),
    child: Text(
      Words.of(context).updateNeeded,
      style: Theme.of(context).textTheme.bodyLarge,
    ),
  );
}
