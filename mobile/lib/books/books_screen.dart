import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:material_ui/material_ui.dart';

import '../ads/ads.dart';
import '../data/library.dart';
import '../data/my_shelf.dart';
import '../data/remote_settings.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../parts/part.dart';
import '../parts/part_screen.dart';
import '../draw/own_pictures.dart';
import 'book_screen.dart';
import 'shelf.dart';

/// All books of a part: two beside each other on a phone, more on a tablet. Above them what was begun and what has a heart.
class BooksScreen extends StatefulWidget {
  const BooksScreen({super.key, required this.part});

  final Part part;

  @override
  State<BooksScreen> createState() => _BooksScreenState();
}

class _BooksScreenState extends State<BooksScreen> {
  static const _ages = [3, 5, 7, 9];

  late final _library = context.read<Library>();
  late BooksOfAKind _books = _all;
  int? _age;
  String _words = '';
  bool _searching = false;

  bool get _colours => widget.part == Part.colour;
  bool get _toHear => widget.part == Part.listen;

  /// Without the phone's own voice only recorded stories can be heard.
  late final _recorded =
      _toHear && !context.read<SettingsCubit>().state.phoneVoice;
  BooksOfAKind get _all => _colours
      ? _library.colouring
      : _recorded
      ? _library.recorded
      : _library.stories;
  bool get _isAll => _age == null && _words.isEmpty;

  @override
  void initState() {
    super.initState();
    _books.refresh();
  }

  @override
  void dispose() {
    if (_books != _all) _books.close();
    super.dispose();
  }

  void _choose({int? age, String words = ''}) {
    if (_books != _all) _books.close();
    setState(() {
      _age = age;
      _words = words;
      _books = _isAll
          ? _all
          : _library.some(
              _colours ? 'colouring' : 'story',
              age: age,
              words: words,
              voice: _recorded,
            );
    });
    _books.refresh();
  }

  @override
  Widget build(BuildContext context) {
    final part = widget.part;
    final words = Words.of(context);
    final shelf = context.watch<MyShelf>();
    bool mine(BookKind kind) => (kind == BookKind.colouring) == _colours;
    final text = Theme.of(context).textTheme;
    return BlocBuilder<Kept<BookList>, Shown<BookList>>(
      bloc: _books,
      builder: (context, shown) {
        final books = shown.what?.books ?? const <BookCard>[];
        final none = shown.what != null && books.isEmpty;
        if (none && _isAll) return PartScreen(part: part);
        final width = MediaQuery.sizeOf(context).width;
        final beside = (width / 190).floor().clamp(2, 6);
        final rows = (books.length / beside).ceil();
        final before = _isAll && !_toHear
            ? shelf.readBefore().where((b) => mine(b.kind)).take(10).toList()
            : const <BookCard>[];
        final safe = MediaQuery.paddingOf(context);
        return ColoredBox(
          color: part.ground,
          child: CustomScrollView(
            slivers: [
              SliverPadding(
                padding:
                    const EdgeInsets.fromLTRB(16, 16, 16, 8) +
                    EdgeInsets.only(top: safe.top),
                sliver: SliverList.list(
                  children: [
                    Row(
                      children: [
                        Expanded(
                          child: Semantics(
                            header: true,
                            child: Text(
                              part.title(words),
                              style: text.headlineMedium?.copyWith(
                                color: part.onGround,
                              ),
                            ),
                          ),
                        ),
                        RoundButton(
                          icon: _searching
                              ? Icons.close_rounded
                              : Icons.search_rounded,
                          name: _searching ? words.showAll : words.search,
                          onPressed: () {
                            setState(() => _searching = !_searching);
                            if (!_searching && _words.isNotEmpty) {
                              _choose(age: _age);
                            }
                          },
                        ),
                      ],
                    ),
                    if (_searching)
                      Padding(
                        padding: const EdgeInsets.only(top: 12),
                        child: TextField(
                          autofocus: true,
                          maxLength: 60,
                          textInputAction: TextInputAction.search,
                          onSubmitted: (typed) =>
                              _choose(age: _age, words: typed.trim()),
                          style: text.bodyLarge,
                          decoration: InputDecoration(
                            labelText: words.searchHint,
                            counterText: '',
                            filled: true,
                            fillColor: Hue.paper,
                            border: const OutlineInputBorder(
                              borderRadius: BorderRadius.all(
                                Radius.circular(16),
                              ),
                            ),
                          ),
                        ),
                      ),
                    const SizedBox(height: 12),
                    SingleChildScrollView(
                      scrollDirection: Axis.horizontal,
                      clipBehavior: Clip.none,
                      child: Row(
                        spacing: 12,
                        children: [
                          for (final age in [null, ..._ages])
                            _Choice(
                              label: age == null
                                  ? words.allAges
                                  : words.years(age),
                              chosen: age == _age,
                              part: part,
                              onTap: () => _choose(age: age, words: _words),
                            ),
                        ],
                      ),
                    ),
                    const SizedBox(height: 16),
                    if (shown.offline)
                      OfflineNote(
                        text: books.isEmpty ? words.noBooksYet : words.offline,
                        onTry: () => _books.refresh(now: true),
                      ),
                    if (none) ...[
                      Text(
                        words.nothingFound,
                        style: text.bodyLarge?.copyWith(color: part.onGround),
                      ),
                      const SizedBox(height: 12),
                      Align(
                        alignment: AlignmentDirectional.centerStart,
                        child: FilledButton(
                          onPressed: () {
                            _searching = false;
                            _choose();
                          },
                          style: FilledButton.styleFrom(
                            backgroundColor: part.crayon,
                            foregroundColor: part.onCrayon,
                          ),
                          child: Text(words.showAll),
                        ),
                      ),
                    ],
                    if (_isAll && _colours) const OwnPictures(),
                    if (_isAll && !_recorded)
                      for (final (title, some) in [
                        (
                          words.carryOn,
                          [...shelf.carryOn().where((b) => mine(b.kind))],
                        ),
                        (words.hearts, shelf.hearts(mine)),
                      ])
                        if (some.isNotEmpty)
                          ShelfRow(
                            title: title,
                            books: some.take(10).toList(),
                            toHear: _toHear,
                          ),
                    if (_isAll &&
                        !_recorded &&
                        (shelf.hearts(mine).isNotEmpty ||
                            shelf.carryOn().any((b) => mine(b.kind))))
                      const SizedBox(height: 24),
                  ],
                ),
              ),
              SliverPadding(
                padding: const EdgeInsets.symmetric(horizontal: 8),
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
                                  ? StandingBook(
                                      book: books[i],
                                      lines: 3,
                                      toHear: _toHear,
                                    )
                                  : const SizedBox(),
                            ),
                        ],
                      ),
                    );
                  },
                ),
              ),
              SliverPadding(
                padding: EdgeInsets.fromLTRB(16, 0, 16, safe.bottom + 16),
                sliver: SliverToBoxAdapter(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      if (before.isNotEmpty)
                        ShelfRow(title: words.readBefore, books: before),
                      if (books.isNotEmpty && !shown.offline)
                        ?switch (part) {
                          Part.stories => const AdPlace(AdSpot.stories),
                          Part.colour => const AdPlace(AdSpot.colouring),
                          _ => null,
                        },
                    ],
                  ),
                ),
              ),
            ],
          ),
        );
      },
    );
  }
}

class _Choice extends StatelessWidget {
  const _Choice({
    required this.label,
    required this.chosen,
    required this.part,
    required this.onTap,
  });

  final String label;
  final bool chosen;
  final Part part;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Semantics(
    selected: chosen,
    child: FilledButton(
      onPressed: onTap,
      style: FilledButton.styleFrom(
        backgroundColor: chosen ? part.crayon : Hue.paper,
        foregroundColor: chosen ? part.onCrayon : Hue.line,
        padding: const EdgeInsets.symmetric(horizontal: 20),
      ),
      child: Text(label),
    ),
  );
}
