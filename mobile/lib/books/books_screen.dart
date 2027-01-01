import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:material_ui/material_ui.dart';

import '../data/library.dart';
import '../l10n/words.dart';
import '../parts/part.dart';
import '../parts/part_screen.dart';
import 'shelf.dart';

/// All books of a part: two beside each other on a phone, more on a tablet.
class BooksScreen extends StatefulWidget {
  const BooksScreen({super.key, required this.part});

  final Part part;

  @override
  State<BooksScreen> createState() => _BooksScreenState();
}

class _BooksScreenState extends State<BooksScreen> {
  late final BooksOfAKind _books = switch (widget.part) {
    Part.colour => context.read<Library>().colouring,
    _ => context.read<Library>().stories,
  };

  @override
  void initState() {
    super.initState();
    _books.refresh();
  }

  @override
  Widget build(BuildContext context) {
    final part = widget.part;
    final words = Words.of(context);
    return BlocBuilder<Kept<BookList>, Shown<BookList>>(
      bloc: _books,
      builder: (context, shown) {
        final books = shown.what?.books ?? const <BookCard>[];
        if (shown.what != null && books.isEmpty) return PartScreen(part: part);
        final width = MediaQuery.sizeOf(context).width;
        final beside = (width / 190).floor().clamp(2, 6);
        final rows = (books.length / beside).ceil();
        return ColoredBox(
          color: part.ground,
          child: CustomScrollView(
            slivers: [
              SliverPadding(
                padding:
                    const EdgeInsets.fromLTRB(16, 24, 16, 8) +
                    EdgeInsets.only(top: MediaQuery.paddingOf(context).top),
                sliver: SliverList.list(
                  children: [
                    Semantics(
                      header: true,
                      child: Text(
                        part.title(words),
                        style: Theme.of(context).textTheme.headlineMedium,
                      ),
                    ),
                    const SizedBox(height: 16),
                    if (shown.offline)
                      OfflineNote(
                        text: books.isEmpty ? words.noBooksYet : words.offline,
                        onTry: () => _books.refresh(now: true),
                      ),
                  ],
                ),
              ),
              SliverPadding(
                padding:
                    const EdgeInsets.symmetric(horizontal: 8) +
                    EdgeInsets.only(
                      bottom: MediaQuery.paddingOf(context).bottom + 16,
                    ),
                // Rows and not a grid: a long name at double text size makes its own row taller.
                sliver: SliverList.builder(
                  itemCount: rows,
                  itemBuilder: (context, row) {
                    if (row >= rows - 2 && !shown.offline) _books.more();
                    return Padding(
                      padding: const EdgeInsets.only(bottom: 12),
                      child: Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          for (
                            var i = row * beside;
                            i < (row + 1) * beside;
                            i++
                          )
                            Expanded(
                              child: i < books.length
                                  ? StandingBook(book: books[i], lines: 3)
                                  : const SizedBox(),
                            ),
                        ],
                      ),
                    );
                  },
                ),
              ),
            ],
          ),
        );
      },
    );
  }
}
