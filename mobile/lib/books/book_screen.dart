import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../data/downloads.dart';
import '../data/library.dart';
import '../data/my_shelf.dart';
import '../data/remote_settings.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../parts/part.dart';
import '../play/game.dart';
import 'shelf.dart';

/// Where a book of this kind lives in the app.
Part partOf(BookKind? kind) =>
    kind == BookKind.colouring ? Part.colour : Part.stories;

/// Keeps one book of the library for a screen.
mixin WithOneBook<W extends StatefulWidget> on State<W> {
  String get bookId;
  late final OneBook book = context.read<Library>().book(bookId)..refresh();

  @override
  void initState() {
    super.initState();
    book;
  }

  @override
  void dispose() {
    book.close();
    super.dispose();
  }
}

/// A book before it is opened: its cover, what it is about, and one big button.
class BookScreen extends StatefulWidget {
  const BookScreen({super.key, required this.id});

  final String id;

  @override
  State<BookScreen> createState() => _BookScreenState();
}

class _BookScreenState extends State<BookScreen> with WithOneBook {
  @override
  String get bookId => widget.id;

  @override
  Widget build(BuildContext context) => BlocConsumer<OneBook, Shown<Book>>(
    bloc: book,
    listener: (context, shown) =>
        shown.gone ? context.read<MyShelf>().forget(widget.id) : null,
    builder: (context, shown) {
      final part = partOf(shown.what?.kind);
      return Scaffold(
        backgroundColor: part.ground,
        body: SafeArea(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Padding(
                padding: const EdgeInsets.all(8),
                child: Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    RoundButton(
                      icon: Icons.arrow_back_rounded,
                      name: Words.of(context).back,
                      onPressed: () => leave(context, part),
                    ),
                    if (shown.what case final what?) _Heart(book: what),
                  ],
                ),
              ),
              Expanded(
                child: switch (shown) {
                  Shown(what: final what?) => _About(book: what, part: part),
                  Shown(gone: true) => GoneNote(part: part),
                  Shown(offline: true) => Padding(
                    padding: const EdgeInsets.all(24),
                    child: OfflineNote(
                      text: Words.of(context).noBooksYet,
                      onTry: () => book.refresh(now: true),
                    ),
                  ),
                  _ => const SizedBox(),
                },
              ),
            ],
          ),
        ),
      );
    },
  );
}

/// Back to where the child came from, or to the part's books when the app was opened right here.
void leave(BuildContext context, Part part) =>
    context.canPop() ? context.pop() : context.go(part.path);

class _About extends StatelessWidget {
  const _About({required this.book, required this.part});

  final Book book;
  final Part part;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final text = Theme.of(context).textTheme;
    final cover = Center(
      child: AspectRatio(
        aspectRatio: book.cover.shape,
        child: Cover(hash: book.cover.large, name: book.name),
      ),
    );
    final about = Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Semantics(
          header: true,
          child: Text(book.name, style: text.headlineMedium),
        ),
        const SizedBox(height: 8),
        Text(
          '${words.ages(book.ageFrom, book.ageTo)}, ${languageName(book.language)}',
          style: text.bodyMedium,
        ),
        const SizedBox(height: 12),
        Text(book.blurb, style: text.bodyLarge),
        const SizedBox(height: 16),
        _KeepHere(book: book),
        Theme(
          data: Theme.of(context).copyWith(dividerColor: Colors.transparent),
          child: ExpansionTile(
            tilePadding: EdgeInsets.zero,
            childrenPadding: const EdgeInsets.only(bottom: 16),
            expandedCrossAxisAlignment: CrossAxisAlignment.start,
            title: Text(words.howMade, style: text.bodyMedium),
            children: [Text(book.ai, style: text.bodyMedium)],
          ),
        ),
      ],
    );
    final page = context.select((MyShelf s) => s.find(book.id)?.page ?? 0);
    final goesOn = !book.canColour && page > 1 && page <= book.pages.length;
    final start = FilledButton.icon(
      onPressed: () => context.push(
        book.canColour
            ? '/pages/${book.id}'
            : '/read/${book.id}${goesOn ? '?page=$page' : ''}',
      ),
      style: FilledButton.styleFrom(
        backgroundColor: part.crayon,
        foregroundColor: part.onCrayon,
        minimumSize: const Size.fromHeight(64),
      ),
      icon: Icon(part.icon),
      label: Text(
        book.canColour
            ? words.colour
            : goesOn
            ? (book.kind == BookKind.colouring
                  ? words.carryOn
                  : words.carryOnReading)
            : book.kind == BookKind.colouring
            ? words.lookAtPages
            : words.read,
      ),
    );
    final open = Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        start,
        if (book.hasWords &&
            (book.voices.isNotEmpty ||
                context.select((SettingsCubit s) => s.state.phoneVoice)))
          Padding(
            padding: const EdgeInsets.only(top: 12),
            child: FilledButton.icon(
              onPressed: () => context.push('/hear/${book.id}'),
              style: FilledButton.styleFrom(
                backgroundColor: Part.listen.crayon,
                foregroundColor: Part.listen.onCrayon,
                minimumSize: const Size.fromHeight(touch),
              ),
              icon: Icon(Part.listen.icon),
              label: Text(words.listen),
            ),
          ),
        _Games(of: book.id),
        if (goesOn)
          TextButton(
            onPressed: () => context.push('/read/${book.id}'),
            style: TextButton.styleFrom(
              foregroundColor: Hue.line,
              minimumSize: const Size(touch, touch),
            ),
            child: Text(words.fromTheStart),
          ),
      ],
    );
    return LayoutBuilder(
      builder: (context, space) => space.maxWidth > space.maxHeight
          ? Padding(
              padding: const EdgeInsets.fromLTRB(24, 0, 24, 24),
              child: Row(
                spacing: 32,
                children: [
                  Expanded(child: cover),
                  Expanded(
                    child: Column(
                      children: [
                        Expanded(child: SingleChildScrollView(child: about)),
                        open,
                      ],
                    ),
                  ),
                ],
              ),
            )
          : Column(
              children: [
                Expanded(
                  child: SingleChildScrollView(
                    padding: const EdgeInsets.fromLTRB(24, 0, 24, 16),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        SizedBox(height: space.maxHeight * .46, child: cover),
                        const SizedBox(height: 24),
                        about,
                      ],
                    ),
                  ),
                ),
                Padding(
                  padding: const EdgeInsets.fromLTRB(24, 8, 24, 24),
                  child: open,
                ),
              ],
            ),
    );
  }
}

/// Everything of the book for a day without a network, and how far it is.
class _KeepHere extends StatelessWidget {
  const _KeepHere({required this.book});

  final Book book;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final downloads = context.watch<Downloads>();
    final here = downloads.find(book.id);
    if (here == null) {
      return FilledButton.icon(
        onPressed: () => downloads.add(book),
        style: FilledButton.styleFrom(
          backgroundColor: Hue.paper,
          foregroundColor: Hue.line,
        ),
        icon: const Icon(Icons.download_rounded),
        label: Text(words.keepHere(megabytes(book.bytes))),
      );
    }
    return Semantics(liveRegion: true, child: DownloadState(download: here));
  }
}

/// In one line, how far a download is.
class DownloadState extends StatelessWidget {
  const DownloadState({super.key, required this.download});

  final Download download;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final (icon, text) = switch (download.progress) {
      Progress.ready => (Icons.download_done_rounded, words.keptHere),
      Progress.running => (
        Icons.downloading_rounded,
        words.keeping((download.share * 100).floor()),
      ),
      Progress.waiting => (Icons.hourglass_empty_rounded, words.keepWaits),
      Progress.waitsForWifi => (Icons.wifi_rounded, words.keepWaitsWifi),
      Progress.tooLarge => (Icons.sd_card_alert_rounded, words.keepTooLarge),
      Progress.phoneFull => (Icons.sd_card_alert_rounded, words.keepPhoneFull),
    };
    return Row(
      spacing: 8,
      children: [
        Icon(icon, color: Hue.line),
        Expanded(
          child: Text(text, style: Theme.of(context).textTheme.bodyMedium),
        ),
      ],
    );
  }
}

/// The games made of this book's pages.
class _Games extends StatefulWidget {
  const _Games({required this.of});

  final String of;

  @override
  State<_Games> createState() => _GamesState();
}

class _GamesState extends State<_Games> {
  late final _games = context.read<Library>().games;

  @override
  void initState() {
    super.initState();
    _games.refresh();
  }

  @override
  Widget build(BuildContext context) =>
      BlocBuilder<Kept<List<GameCard>>, Shown<List<GameCard>>>(
        bloc: _games,
        builder: (context, shown) {
          final own = [
            for (final game in shown.what ?? const <GameCard>[])
              if (game.books.contains(widget.of)) game,
          ];
          if (own.isEmpty) return const SizedBox();
          return Padding(
            padding: const EdgeInsets.only(top: 12),
            child: FilledButton.icon(
              onPressed: () => context.push('/game/${own.first.id}'),
              style: FilledButton.styleFrom(
                minimumSize: const Size.fromHeight(touch),
              ),
              icon: Icon(Part.play.icon),
              label: Text(Words.of(context).playThis),
            ),
          );
        },
      );
}

class _Heart extends StatelessWidget {
  const _Heart({required this.book});

  final Book book;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final on = context.select((MyShelf s) => s.find(book.id)?.heart ?? false);
    return RoundButton(
      icon: on ? Icons.favorite_rounded : Icons.favorite_border_rounded,
      name: on ? words.heartOff : words.heartOn,
      ink: on ? Hue.pink : Hue.line,
      onPressed: () => context.read<MyShelf>().setHeart(book, !on),
    );
  }
}

/// A book's language in that language.
String languageName(String language) => switch (language) {
  'Tamil' => 'தமிழ்',
  'Hindi' => 'हिन्दी',
  _ => language,
};

/// The owner took the book out of the app.
class GoneNote extends StatelessWidget {
  const GoneNote({super.key, required this.part});

  final Part part;

  @override
  Widget build(BuildContext context) => Center(
    child: SingleChildScrollView(
      padding: const EdgeInsets.all(24),
      child: Column(
        children: [
          ExcludeSemantics(child: Image.asset(part.child, height: 220)),
          const SizedBox(height: 16),
          Text(
            Words.of(context).bookGone,
            textAlign: TextAlign.center,
            style: Theme.of(context).textTheme.bodyLarge,
          ),
          const SizedBox(height: 16),
          FilledButton(
            onPressed: () => context.go(part.path),
            style: FilledButton.styleFrom(
              backgroundColor: part.crayon,
              foregroundColor: part.onCrayon,
            ),
            child: Text(Words.of(context).moreBooks),
          ),
        ],
      ),
    ),
  );
}

/// A round button with a picture and a spoken name.
class RoundButton extends StatelessWidget {
  const RoundButton({
    super.key,
    required this.icon,
    required this.name,
    required this.onPressed,
    this.ground = Hue.paper,
    this.ink = Hue.line,
  });

  final IconData icon;
  final String name;
  final VoidCallback? onPressed;
  final Color ground, ink;

  @override
  Widget build(BuildContext context) => IconButton.filled(
    onPressed: onPressed,
    tooltip: name,
    style: IconButton.styleFrom(
      backgroundColor: ground,
      foregroundColor: ink,
      disabledBackgroundColor: Colors.transparent,
      disabledForegroundColor: Colors.transparent,
      fixedSize: const Size.square(touch),
    ),
    icon: Icon(icon, size: 30),
  );
}
