import 'dart:async';

import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../data/library.dart';
import '../data/pictures.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../parts/part.dart';
import 'book_screen.dart';
import 'shelf.dart';

/// Reads a book: one page at a time, the picture above and the words below, or beside each other when the phone lies on its side.
class ReaderScreen extends StatefulWidget {
  const ReaderScreen({super.key, required this.id});

  final String id;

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
            return _Pages(book: open);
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
  const _Pages({required this.book});

  final Book book;

  @override
  State<_Pages> createState() => _PagesState();
}

class _PagesState extends State<_Pages> {
  final _pages = PageController();
  final _place = GlobalKey();
  int _now = 0;

  Book get _book => widget.book;
  late final Part _part = partOf(_book.kind);

  @override
  void initState() {
    super.initState();
    _keep();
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
      onPageChanged: (page) => setState(() => _now = page),
      itemBuilder: (context, i) => i < count
          ? _OnePage(page: _book.pages[i])
          : _TheEnd(part: _part, onAgain: () => _turn(0)),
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
                      const SizedBox(width: touch),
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

class _OnePage extends StatelessWidget {
  const _OnePage({required this.page});

  final BookPage page;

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
          Text(
            page.text,
            style: text.bodyLarge?.copyWith(
              fontSize: 24,
              fontWeight: FontWeight.w400,
            ),
          ),
      ],
    );
    final picture = PictureOfPage(page: page);
    return LayoutBuilder(
      builder: (context, space) {
        if (page.text.isEmpty) {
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

/// A page's picture in its own shape, from the first moment on, so nothing jumps when it arrives.
class PictureOfPage extends StatefulWidget {
  const PictureOfPage({super.key, required this.page});

  final BookPage page;

  @override
  State<PictureOfPage> createState() => _PictureOfPageState();
}

class _PictureOfPageState extends State<PictureOfPage> {
  int _tries = 0;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final picture = widget.page.picture;
    return AspectRatio(
      aspectRatio: picture.shape,
      child: Image(
        key: ValueKey(_tries),
        image: BookPicture(context.read<Library>().pictures, picture.large),
        fit: BoxFit.contain,
        filterQuality: FilterQuality.medium,
        semanticLabel:
            widget.page.heading ?? words.pictureOfPage(widget.page.number),
        frameBuilder: (context, child, frame, _) =>
            frame == null ? const ColoredBox(color: Hue.sky) : child,
        errorBuilder: (context, _, _) => ColoredBox(
          color: Hue.sky,
          child: Center(
            child: SingleChildScrollView(
              padding: const EdgeInsets.all(16),
              child: Column(
                spacing: 12,
                children: [
                  Text(
                    words.pictureMissing,
                    textAlign: TextAlign.center,
                    style: Theme.of(context).textTheme.bodyLarge,
                  ),
                  FilledButton.icon(
                    onPressed: () => setState(() => _tries++),
                    icon: const Icon(Icons.refresh_rounded),
                    label: Text(words.tryAgain),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _TheEnd extends StatelessWidget {
  const _TheEnd({required this.part, required this.onAgain});

  final Part part;
  final VoidCallback onAgain;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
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
              label: Text(words.moreBooks),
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
          ],
        ),
      ),
    );
  }
}
