import 'dart:io';

import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../books/book_screen.dart';
import '../books/shelf.dart';
import '../data/database.dart';
import '../data/library.dart';
import '../data/pictures.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../parts/part.dart';
import 'artworks.dart';

/// All pages of a colouring book. One that was begun shows the child's own colours.
class PagesScreen extends StatefulWidget {
  const PagesScreen({super.key, required this.id});

  final String id;

  @override
  State<PagesScreen> createState() => _PagesScreenState();
}

class _PagesScreenState extends State<PagesScreen> with WithOneBook {
  bool _asked = false;

  @override
  String get bookId => widget.id;

  /// All pages come while the child chooses, so that colouring goes on in a tunnel.
  Future<void> _keep(Book what) async {
    if (_asked) return;
    _asked = true;
    try {
      await context.read<Library>().pictures.keep(what.pictures);
    } on Exception {
      // Each page tries by itself when it is opened.
    }
  }

  @override
  Widget build(BuildContext context) {
    const part = Part.colour;
    final words = Words.of(context);
    return Scaffold(
      backgroundColor: part.ground,
      body: SafeArea(
        child: BlocBuilder<OneBook, Shown<Book>>(
          bloc: book,
          builder: (context, shown) {
            final what = shown.what;
            if (what != null) _keep(what);
            return Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Padding(
                  padding: const EdgeInsets.all(8),
                  child: Row(
                    spacing: 12,
                    children: [
                      RoundButton(
                        icon: Icons.arrow_back_rounded,
                        name: words.back,
                        onPressed: () => leave(context, part),
                      ),
                      Expanded(
                        child: Semantics(
                          header: true,
                          child: Text(
                            words.choosePage,
                            style: Theme.of(context).textTheme.titleLarge,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
                Expanded(
                  child: switch (shown) {
                    Shown(what: final what?) =>
                      BlocBuilder<Artworks, List<Artwork>>(
                        builder: (context, _) => GridView.extent(
                          padding: const EdgeInsets.fromLTRB(16, 8, 16, 24),
                          maxCrossAxisExtent: 220,
                          childAspectRatio: what.pages.first.picture.shape,
                          mainAxisSpacing: 16,
                          crossAxisSpacing: 16,
                          children: [
                            for (final page in what.pages)
                              if (page.drawing != null)
                                _PageToChoose(book: what, page: page),
                          ],
                        ),
                      ),
                    Shown(gone: true) => const GoneNote(part: part),
                    Shown(offline: true) => Padding(
                      padding: const EdgeInsets.all(24),
                      child: OfflineNote(
                        text: words.noBooksYet,
                        onTry: () => book.refresh(now: true),
                      ),
                    ),
                    _ => const SizedBox(),
                  },
                ),
              ],
            );
          },
        ),
      ),
    );
  }
}

class _PageToChoose extends StatelessWidget {
  const _PageToChoose({required this.book, required this.page});

  final Book book;
  final BookPage page;

  @override
  Widget build(BuildContext context) {
    final own = context.read<Artworks>().of(book.id, page.number);
    final heading = page.heading;
    void open() => context.push('/canvas/${book.id}/${page.number}');
    return Semantics(
      button: true,
      label: heading ?? Words.of(context).colourPage('${page.number}'),
      excludeSemantics: true,
      onTap: open,
      child: GestureDetector(
        onTap: open,
        child: Container(
          decoration: BoxDecoration(
            color: Hue.paper,
            borderRadius: BorderRadius.circular(12),
          ),
          // Over the picture, whose corners would cover it.
          foregroundDecoration: BoxDecoration(
            borderRadius: BorderRadius.circular(12),
            border: Border.all(
              color: own == null ? Hue.line : Part.colour.crayon,
              width: own == null ? 2 : 5,
            ),
          ),
          clipBehavior: Clip.antiAlias,
          child: own == null
              ? Image(
                  image: BookPicture(
                    context.read<Library>().pictures,
                    page.picture.small,
                  ),
                  fit: BoxFit.contain,
                  errorBuilder: (context, _, _) => const SizedBox(),
                )
              : OwnPicture(work: own),
        ),
      ),
    );
  }
}

/// The small picture of something the child made.
class OwnPicture extends StatefulWidget {
  const OwnPicture({super.key, required this.work});

  final Artwork work;

  @override
  State<OwnPicture> createState() => _OwnPictureState();
}

class _OwnPictureState extends State<OwnPicture> {
  late final Future<File> _file = context.read<Artworks>().thumb(
    widget.work.id,
  );

  @override
  Widget build(BuildContext context) => FutureBuilder(
    future: _file,
    builder: (context, found) => switch (found.data) {
      final file? => Image.file(
        file,
        key: ValueKey(widget.work.changedAt),
        fit: BoxFit.contain,
        excludeFromSemantics: true,
        errorBuilder: (context, _, _) => const SizedBox(),
      ),
      null => const SizedBox(),
    },
  );
}
