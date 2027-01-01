import 'dart:async';

import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../data/library.dart';
import '../data/my_shelf.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../parts/part.dart';
import 'book_screen.dart';
import 'page_picture.dart';
import 'reader_settings.dart';
import 'shelf.dart';

/// Reads a book: one page at a time, the picture above and the words below, or beside each other when the phone lies on its side.
class ReaderScreen extends StatefulWidget {
  const ReaderScreen({super.key, required this.id, this.page = 1});

  final String id;

  /// Where to begin, counted from 1.
  final int page;

  @override
  State<ReaderScreen> createState() => _ReaderScreenState();
}

class _ReaderScreenState extends State<ReaderScreen> with WithOneBook {
  /// The copy this child began with. A newer one, or one taken out, never changes the page under their eyes.
  Book? _open;

  @override
  String get bookId => widget.id;

  @override
  Widget build(BuildContext context) => Scaffold(
    backgroundColor: Hue.paper,
    body: SafeArea(
      child: BlocBuilder<OneBook, Shown<Book>>(
        bloc: book,
        builder: (context, shown) {
          if ((_open ??= shown.what) case final open?) {
            return _Pages(book: open, first: widget.page);
          }
          final part = partOf(null);
          return switch (shown) {
            Shown(gone: true) => GoneNote(part: part),
            Shown(offline: true) => Padding(
              padding: const EdgeInsets.all(24),
              child: OfflineNote(
                text: Words.of(context).noBooksYet,
                onTry: () => book.refresh(now: true),
              ),
            ),
            _ => const SizedBox(),
          };
        },
      ),
    ),
  );
}

class _Pages extends StatefulWidget {
  const _Pages({required this.book, required this.first});

  final Book book;
  final int first;

  @override
  State<_Pages> createState() => _PagesState();
}

class _PagesState extends State<_Pages> {
  late final _pages = PageController(initialPage: _now);
  late final _shelf = context.read<MyShelf>();
  final _place = GlobalKey();
  late int _now = (widget.first - 1).clamp(0, _book.pages.length - 1);

  Book get _book => widget.book;
  late final Part _part = partOf(_book.kind);

  @override
  void initState() {
    super.initState();
    _keep();
    _shelf.opened(_book);
    _shelf.turned(_book, _now + 1);
  }

  void _arrived(int page) {
    setState(() => _now = page);
    if (page < _book.pages.length) {
      _shelf.turned(_book, page + 1);
    } else {
      _shelf.finished(_book);
    }
  }

  Future<void> _settings() async {
    final other = await showReaderSettings(context, _book);
    if (other == null || !mounted) return;
    // The same page in the other language.
    final page = _now < _book.pages.length ? _now + 1 : 1;
    context.pushReplacement('/read/$other?page=$page');
  }

  /// All pages come while the first is being read, so that the book goes on in a tunnel.
  Future<void> _keep() async {
    try {
      await context.read<Library>().pictures.keep(_book.pictures);
    } on Exception {
      // Each page tries by itself when it is opened.
    }
  }

  @override
  void dispose() {
    _pages.dispose();
    super.dispose();
  }

  void _turn(int to) => MediaQuery.disableAnimationsOf(context)
      ? _pages.jumpToPage(to)
      : unawaited(
          _pages.animateToPage(
            to,
            duration: const Duration(milliseconds: 320),
            curve: Curves.easeInOutCubic,
          ),
        );

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final text = Theme.of(context).textTheme;
    final count = _book.pages.length;
    final close = RoundButton(
      icon: Icons.close_rounded,
      name: words.close,
      onPressed: () => leave(context, _part),
    );
    final place = Semantics(
      liveRegion: true,
      child: Text(
        _now < count ? words.pageOf(_now + 1, count) : '',
        textAlign: TextAlign.center,
        style: text.labelLarge,
      ),
    );
    final letters = _part == Part.stories || _book.languages.isNotEmpty
        ? RoundButton(
            icon: Icons.text_fields_rounded,
            name: words.letters,
            onPressed: _settings,
          )
        : const SizedBox.square(dimension: touch);
    final back = _now > 0
        ? RoundButton(
            icon: Icons.arrow_back_rounded,
            name: words.pageBack,
            ground: _part.ground,
            onPressed: () => _turn(_now - 1),
          )
        : const SizedBox.square(dimension: touch);
    final on = _now < count
        ? RoundButton(
            icon: Icons.arrow_forward_rounded,
            name: words.pageOn,
            ground: _part.crayon,
            ink: _part.onCrayon,
            onPressed: () => _turn(_now + 1),
          )
        : const SizedBox.square(dimension: touch);
    final pages = PageView.builder(
      key: _place, // The same page after the phone was turned.
      controller: _pages,
      itemCount: count + 1,
      onPageChanged: _arrived,
      itemBuilder: (context, i) => _Hinge(
        pages: _pages,
        place: i,
        first: _now,
        child: i < count
            ? _OnePage(page: _book.pages[i], onGo: (page) => _turn(page - 1))
            : _TheEnd(book: _book, part: _part, onAgain: () => _turn(0)),
      ),
    );
    return LayoutBuilder(
      builder: (context, space) => space.maxHeight < 480
          // A phone on its side: the buttons stand beside the page, which gets the whole height.
          ? Padding(
              padding: const EdgeInsets.all(8),
              child: Row(
                children: [
                  Column(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [close, back],
                  ),
                  Expanded(child: pages),
                  SizedBox(
                    width: touch + 8,
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      children: [
                        letters,
                        FittedBox(fit: BoxFit.scaleDown, child: place),
                        on,
                      ],
                    ),
                  ),
                ],
              ),
            )
          : Column(
              children: [
                Padding(
                  padding: const EdgeInsets.all(8),
                  child: Row(
                    children: [
                      close,
                      Expanded(child: place),
                      letters,
                    ],
                  ),
                ),
                Expanded(child: pages),
                Padding(
                  padding: const EdgeInsets.fromLTRB(16, 8, 16, 16),
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [back, on],
                  ),
                ),
              ],
            ),
    );
  }
}

/// Two pages hang together at the edge between them, like in a real book, while a finger turns them.
class _Hinge extends StatelessWidget {
  const _Hinge({
    required this.pages,
    required this.place,
    required this.first,
    required this.child,
  });

  final PageController pages;
  final int place, first;
  final Widget child;

  @override
  Widget build(BuildContext context) => MediaQuery.disableAnimationsOf(context)
      ? child
      : AnimatedBuilder(
          animation: pages,
          builder: (context, child) {
            final now = pages.hasClients && pages.position.haveDimensions
                ? pages.page!
                : first.toDouble();
            final away = (place - now).clamp(-1.0, 1.0);
            return Transform(
              alignment: away < 0
                  ? Alignment.centerRight
                  : Alignment.centerLeft,
              transform: Matrix4.identity()
                ..setEntry(3, 2, .0012)
                ..rotateY(away * .9),
              child: child,
            );
          },
          child: child,
        );
}

class _OnePage extends StatelessWidget {
  const _OnePage({required this.page, required this.onGo});

  final BookPage page;
  final ValueChanged<int> onGo;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final heading = page.heading;
    final words = Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      spacing: 8,
      children: [
        if (heading != null && heading.isNotEmpty)
          Semantics(
            header: true,
            child: Text(heading, style: text.headlineMedium),
          ),
        if (page.text.isNotEmpty)
          ValueListenableBuilder(
            valueListenable: context.read<MyShelf>().textSize,
            builder: (context, step, _) => Text(
              page.text,
              style: text.bodyLarge?.copyWith(
                fontSize: letterSizes[step],
                fontWeight: FontWeight.w400,
              ),
            ),
          ),
      ],
    );
    final picture = PictureOfPage(page: page, onGo: onGo);
    return LayoutBuilder(
      builder: (context, space) {
        if (page.text.isEmpty || page.pictureOnly) {
          // A page to colour: the drawing has the whole place, and its name stands below.
          return Column(
            children: [
              Expanded(child: Center(child: picture)),
              if (heading != null && heading.isNotEmpty)
                Padding(
                  padding: const EdgeInsets.fromLTRB(24, 8, 24, 0),
                  child: Text(
                    heading,
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                    textAlign: TextAlign.center,
                    style: text.titleLarge,
                  ),
                ),
            ],
          );
        }
        if (space.maxWidth > space.maxHeight) {
          return Row(
            children: [
              Expanded(child: Center(child: picture)),
              Expanded(
                child: Center(
                  child: SingleChildScrollView(
                    padding: const EdgeInsets.all(24),
                    child: words,
                  ),
                ),
              ),
            ],
          );
        }
        return SingleChildScrollView(
          child: Column(
            children: [
              ConstrainedBox(
                constraints: BoxConstraints(maxHeight: space.maxHeight * .68),
                child: picture,
              ),
              Padding(
                padding: const EdgeInsets.fromLTRB(24, 20, 24, 16),
                child: words,
              ),
            ],
          ),
        );
      },
    );
  }
}

class _TheEnd extends StatelessWidget {
  const _TheEnd({
    required this.book,
    required this.part,
    required this.onAgain,
  });

  final Book book;
  final Part part;
  final VoidCallback onAgain;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final library = context.read<Library>();
    final shelf = context.read<MyShelf>();
    // The newest of the same kind that weren't read yet.
    final next = [
      for (final other
          in (part == Part.colour ? library.colouring : library.stories)
                  .state
                  .what
                  ?.books ??
              const <BookCard>[])
        if (other.id != book.id &&
            !book.languages.containsValue(other.id) &&
            shelf.find(other.id)?.finishedAt == null)
          other,
    ].take(3).toList();
    return Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(24),
        child: Column(
          spacing: 16,
          children: [
            ExcludeSemantics(
              child: Image.asset('assets/pictures/brothers.webp', height: 220),
            ),
            Semantics(
              header: true,
              child: Text(
                words.theEnd,
                style: Theme.of(context).textTheme.headlineMedium,
              ),
            ),
            FilledButton.icon(
              onPressed: () => context.go(part.path),
              style: FilledButton.styleFrom(
                backgroundColor: part.crayon,
                foregroundColor: part.onCrayon,
              ),
              icon: Icon(part.icon),
              label: Text(part.label(words)),
            ),
            FilledButton.icon(
              onPressed: onAgain,
              style: FilledButton.styleFrom(
                backgroundColor: part.ground,
                foregroundColor: part.onGround,
              ),
              icon: const Icon(Icons.replay_rounded),
              label: Text(words.again),
            ),
            if (next.isNotEmpty) ShelfRow(title: words.moreBooks, books: next),
          ],
        ),
      ),
    );
  }
}
