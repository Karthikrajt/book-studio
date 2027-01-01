import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../data/library.dart';
import '../data/pictures.dart';
import '../l10n/words.dart';
import '../look/look.dart';

/// A row of books that stand on a shelf. Tall and wide covers keep their own shape, as on a real one.
class ShelfRow extends StatelessWidget {
  const ShelfRow({
    super.key,
    required this.title,
    required this.books,
    this.toHear = false,
  });

  final String title;
  final List<BookCard> books;

  /// In the part Listen: on its dark ground, and a touch begins to read aloud.
  final bool toHear;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(top: 24),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Semantics(
          header: true,
          child: Text(
            title,
            style: Theme.of(context).textTheme.titleLarge
                ?.copyWith(color: toHear ? Hue.paper : Hue.line),
          ),
        ),
        const SizedBox(height: 12),
        SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          // Books may run to the edge of the screen, past the page's margin.
          clipBehavior: Clip.none,
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              for (final book in books)
                SizedBox(
                  width: 152,
                  child: StandingBook(book: book, toHear: toHear),
                ),
            ],
          ),
        ),
      ],
    ),
  );
}

/// One book on its piece of the shelf, with its name below.
class StandingBook extends StatelessWidget {
  const StandingBook({
    super.key,
    required this.book,
    this.toHear = false,
    this.lines = 2,
  });

  final BookCard book;
  final bool toHear;
  final int lines;

  @override
  Widget build(BuildContext context) {
    final ink = toHear ? Hue.paper : Hue.line;
    return Semantics(
      button: true,
      label: book.name,
      excludeSemantics: true,
      onTap: () => _open(context),
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: () => _open(context),
        child: Column(
          children: [
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: 8),
              child: AspectRatio(
                aspectRatio: .78,
                child: Cover(hash: book.cover, name: book.name),
              ),
            ),
            SizedBox(
              height: 4,
              width: double.infinity,
              child: ColoredBox(color: ink),
            ),
            Padding(
              padding: const EdgeInsets.fromLTRB(8, 8, 8, 8),
              child: Text(
                book.name,
                maxLines: lines,
                overflow: TextOverflow.ellipsis,
                textAlign: TextAlign.center,
                style: Theme.of(context).textTheme.labelMedium
                    ?.copyWith(color: ink),
              ),
            ),
          ],
        ),
      ),
    );
  }

  void _open(BuildContext context) =>
      context.push('/${toHear ? 'hear' : 'book'}/${book.id}');
}

/// A cover that stands on the bottom of its place. Until it is there, and when it can't come, a plain book in the crayon box's yellow.
class Cover extends StatelessWidget {
  const Cover({super.key, required this.hash, required this.name});

  final String hash, name;

  @override
  Widget build(BuildContext context) {
    final plain = Container(
      alignment: Alignment.center,
      decoration: BoxDecoration(
        color: Hue.yellow,
        border: Border.all(color: Hue.line, width: 3),
        borderRadius: const BorderRadius.only(
          topRight: Radius.circular(12),
          topLeft: Radius.circular(4),
        ),
      ),
      child: const Icon(Icons.auto_stories_rounded, color: Hue.line, size: 40),
    );
    return Image(
      image: BookPicture(context.read<Library>().pictures, hash),
      fit: BoxFit.contain,
      alignment: Alignment.bottomCenter,
      excludeFromSemantics: true,
      gaplessPlayback: true,
      frameBuilder: (context, child, frame, _) => frame == null ? plain : child,
      errorBuilder: (context, _, _) => plain,
    );
  }
}

/// One sentence and a way to try again. What is on the phone stays below it.
class OfflineNote extends StatelessWidget {
  const OfflineNote({super.key, required this.text, required this.onTry});

  final String text;
  final VoidCallback onTry;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(16),
    decoration: BoxDecoration(
      color: Hue.paper,
      borderRadius: BorderRadius.circular(16),
      border: Border.all(color: Hue.line, width: 3),
    ),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(text, style: Theme.of(context).textTheme.bodyLarge),
        const SizedBox(height: 12),
        FilledButton.icon(
          onPressed: onTry,
          icon: const Icon(Icons.refresh_rounded),
          label: Text(Words.of(context).tryAgain),
        ),
      ],
    ),
  );
}
