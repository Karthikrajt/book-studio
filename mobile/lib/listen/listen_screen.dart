import 'dart:async';

import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../books/book_screen.dart';
import '../books/shelf.dart';
import '../data/library.dart';
import '../data/my_shelf.dart';
import '../data/pictures.dart';
import '../data/remote_settings.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../parts/part.dart';
import 'listening.dart';

const _part = Part.listen;

/// A book that is read aloud, on a dark ground for the evening: the picture of the page that is heard, its words, and big buttons.
class ListenScreen extends StatefulWidget {
  const ListenScreen({super.key, required this.id, this.page});

  final String id;

  /// Where to begin, counted from 1. Without it: where this child stopped.
  final int? page;

  @override
  State<ListenScreen> createState() => _ListenScreenState();
}

class _ListenScreenState extends State<ListenScreen> with WithOneBook {
  late final _player = context.read<ListenPlayer>();
  bool _begun = false;

  @override
  String get bookId => widget.id;

  Future<void> _begin(Book what) async {
    if (_begun) return;
    _begun = true;
    await _player.open(
      what,
      page: widget.page ?? context.read<MyShelf>().find(what.id)?.page ?? 1,
      phoneAllowed: context.read<SettingsCubit>().state.phoneVoice,
    );
    if (mounted) unawaited(_player.play());
  }

  @override
  void dispose() {
    unawaited(_player.leave(widget.id));
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    backgroundColor: _part.ground,
    body: SafeArea(
      child: BlocConsumer<OneBook, Shown<Book>>(
        bloc: book,
        listener: (context, shown) {
          if (shown.what case final what?) _begin(what);
        },
        builder: (context, shown) => BlocBuilder<ListenPlayer, Listening>(
          builder: (context, now) => switch (now.book) {
            final open? when open.id == widget.id => _Player(now: now),
            _ => Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Padding(padding: EdgeInsets.all(8), child: _Close()),
                if (shown.gone)
                  Expanded(
                    child: ColoredBox(
                      color: Hue.sky,
                      child: GoneNote(part: _part),
                    ),
                  )
                else if (shown.offline && shown.what == null)
                  Padding(
                    padding: const EdgeInsets.all(24),
                    child: OfflineNote(
                      text: Words.of(context).noBooksYet,
                      onTry: () => book.refresh(now: true),
                    ),
                  ),
              ],
            ),
          },
        ),
      ),
    ),
  );
}

class _Close extends StatelessWidget {
  const _Close();

  @override
  Widget build(BuildContext context) => RoundButton(
    icon: Icons.close_rounded,
    name: Words.of(context).hearLeave,
    onPressed: () => leave(context, _part),
  );
}

class _Player extends StatelessWidget {
  const _Player({required this.now});

  final Listening now;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final text = Theme.of(context).textTheme
        .apply(bodyColor: Hue.paper, displayColor: Hue.paper);
    final player = context.read<ListenPlayer>();
    final book = now.book!;
    final page = book.pages[now.page];
    final top = Padding(
      padding: const EdgeInsets.all(8),
      child: Row(
        children: [
          const _Close(),
          Expanded(
            child: Semantics(
              header: true,
              child: Text(
                book.name,
                maxLines: 2,
                overflow: TextOverflow.ellipsis,
                textAlign: TextAlign.center,
                style: text.titleLarge?.copyWith(color: Hue.paper),
              ),
            ),
          ),
          RoundButton(
            icon: now.sleepAt == null
                ? Icons.tune_rounded
                : Icons.bedtime_rounded,
            name: words.hearSettings,
            onPressed: () => _settings(context),
          ),
        ],
      ),
    );
    final picture = ClipRRect(
      borderRadius: BorderRadius.circular(20),
      child: AspectRatio(
        aspectRatio: page.picture.shape,
        child: Image(
          image: BookPicture(
            context.read<Library>().pictures,
            page.picture.large,
          ),
          fit: BoxFit.cover,
          excludeFromSemantics: true,
          gaplessPlayback: true,
          errorBuilder: (context, _, _) => const SizedBox(),
        ),
      ),
    );
    final note = now.stuck
        ? words.hearStuck
        : !now.hasTeller
        ? words.hearNoVoice
        : now.ended
        ? words.hearEnd
        : null;
    final said = note == null
        ? _LitWords(page: page, style: text.bodyLarge!)
        : Semantics(
            liveRegion: true,
            child: Text(
              note,
              textAlign: TextAlign.center,
              style: text.bodyLarge,
            ),
          );
    final buttons = Column(
      mainAxisSize: MainAxisSize.min,
      spacing: 12,
      children: [
        Text(
          words.pageOf(now.page + 1, book.pages.length),
          style: text.labelLarge?.copyWith(color: Hue.paper),
        ),
        Row(
          mainAxisAlignment: MainAxisAlignment.center,
          spacing: 20,
          children: [
            _step(Icons.skip_previous_rounded, words.pageBack, player, -1),
            IconButton.filled(
              onPressed: !now.hasTeller
                  ? null
                  : now.playing
                  ? player.pause
                  : player.play,
              tooltip: now.playing ? words.hearPause : words.hearPlay,
              style: IconButton.styleFrom(
                backgroundColor: Hue.yellow,
                foregroundColor: Hue.line,
                disabledBackgroundColor: Hue.paper.withValues(alpha: .3),
                fixedSize: const Size.square(88),
              ),
              icon: Icon(
                now.playing
                    ? Icons.pause_rounded
                    : now.ended
                    ? Icons.replay_rounded
                    : Icons.play_arrow_rounded,
                size: 52,
              ),
            ),
            _step(Icons.skip_next_rounded, words.pageOn, player, 1),
          ],
        ),
      ],
    );
    return LayoutBuilder(
      builder: (context, space) => space.maxWidth > space.maxHeight
          ? Column(
              children: [
                top,
                Expanded(
                  child: Padding(
                    padding: const EdgeInsets.fromLTRB(24, 0, 24, 16),
                    child: Row(
                      spacing: 24,
                      children: [
                        Expanded(child: Center(child: picture)),
                        Expanded(
                          child: Column(
                            children: [
                              Expanded(
                                child: Center(
                                  child: SingleChildScrollView(child: said),
                                ),
                              ),
                              buttons,
                            ],
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              ],
            )
          : Column(
              children: [
                top,
                Expanded(
                  flex: 3,
                  child: Padding(
                    padding: const EdgeInsets.symmetric(horizontal: 24),
                    child: Center(child: picture),
                  ),
                ),
                Expanded(
                  flex: 2,
                  child: Center(
                    child: SingleChildScrollView(
                      padding: const EdgeInsets.fromLTRB(24, 16, 24, 8),
                      child: said,
                    ),
                  ),
                ),
                Padding(
                  padding: const EdgeInsets.fromLTRB(16, 8, 16, 24),
                  child: buttons,
                ),
              ],
            ),
    );
  }

  Widget _step(IconData icon, String name, ListenPlayer player, int by) {
    final to = now.page + by;
    return to < 0 || to >= now.book!.pages.length
        ? const SizedBox.square(dimension: touch)
        : RoundButton(icon: icon, name: name, onPressed: () => player.go(to));
  }
}

/// The words of the page. The one that is heard lights up, where the teller says which it is.
class _LitWords extends StatelessWidget {
  const _LitWords({required this.page, required this.style});

  final BookPage page;
  final TextStyle style;

  @override
  Widget build(BuildContext context) => ListenableBuilder(
    listenable: Listenable.merge([
      context.read<ListenPlayer>().word,
      context.read<MyShelf>().textSize,
    ]),
    builder: (context, _) {
      final all = page.words;
      final lit = context.read<ListenPlayer>().word.value;
      final (from, to) = lit != null && lit.$2 <= all.length ? lit : (0, 0);
      return Text.rich(
        TextSpan(
          children: [
            TextSpan(text: all.substring(0, from)),
            TextSpan(
              text: all.substring(from, to),
              style: const TextStyle(
                color: Hue.line,
                backgroundColor: Hue.yellow,
              ),
            ),
            TextSpan(text: all.substring(to)),
          ],
        ),
        semanticsLabel: all,
        textAlign: TextAlign.center,
        style: style.copyWith(fontSize: 22),
      );
    },
  );
}

void _settings(BuildContext context) => unawaited(
  showModalBottomSheet<void>(
    context: context,
    isScrollControlled: true,
    backgroundColor: Hue.paper,
    builder: (context) => BlocBuilder<ListenPlayer, Listening>(
      builder: (context, now) {
        final words = Words.of(context);
        final text = Theme.of(context).textTheme;
        final player = context.read<ListenPlayer>();
        final book = now.book;
        if (book == null) return const SizedBox();
        Widget choices(List<(String, bool, VoidCallback)> all) => Wrap(
          spacing: 12,
          runSpacing: 12,
          children: [
            for (final (label, chosen, choose) in all)
              Semantics(
                selected: chosen,
                child: FilledButton(
                  onPressed: choose,
                  style: FilledButton.styleFrom(
                    backgroundColor: chosen ? _part.crayon : Hue.sky,
                    foregroundColor: chosen ? _part.onCrayon : Hue.line,
                  ),
                  child: Text(label),
                ),
              ),
          ],
        );
        Widget volume(String name, double share, ValueChanged<double> set) =>
            Row(
              children: [
                SizedBox(width: 90, child: Text(name, style: text.bodyLarge)),
                Expanded(
                  child: Slider(
                    value: share,
                    semanticFormatterCallback: (v) =>
                        '$name ${(v * 100).round()}%',
                    activeColor: _part.crayon,
                    divisions: 10,
                    onChanged: set,
                  ),
                ),
              ],
            );
        final left = now.sleepAt?.difference(DateTime.now()).inMinutes;
        return SafeArea(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              spacing: 12,
              children: [
                Text(words.hearSleep, style: text.titleLarge),
                choices([
                  for (final minutes in const [10, 20, 30])
                    (
                      words.hearMinutes(minutes),
                      left != null && left < minutes && left >= minutes - 10,
                      () => player.sleepIn(Duration(minutes: minutes)),
                    ),
                  (words.hearTillEnd, left == null, () => player.sleepIn(null)),
                ]),
                if (book.voices.length + (now.phoneSpeaks ? 1 : 0) > 1) ...[
                  Text(words.hearVoice, style: text.titleLarge),
                  choices([
                    for (final voice in book.voices)
                      (
                        voice.ai ? words.hearAi(voice.name) : voice.name,
                        now.voice == voice,
                        () => player.choose(voice),
                      ),
                    if (now.phoneSpeaks)
                      (
                        words.hearPhone,
                        now.voice == null,
                        () => player.choose(null),
                      ),
                  ]),
                ],
                Text(words.hearSpeed, style: text.titleLarge),
                choices([
                  for (final (i, name) in [
                    words.hearSlow,
                    words.hearNormal,
                    words.hearFast,
                  ].indexed)
                    (
                      name,
                      now.speed == speeds[i],
                      () => player.setSpeed(speeds[i]),
                    ),
                ]),
                volume(
                  words.hearVoiceVolume,
                  now.voiceVolume,
                  (v) => player.setVolumes(voice: v),
                ),
                if (book.music != null)
                  volume(
                    words.hearMusicVolume,
                    now.musicVolume,
                    (v) => player.setVolumes(music: v),
                  ),
                if (book.languages.isNotEmpty) ...[
                  Text(words.language, style: text.titleLarge),
                  Wrap(
                    spacing: 12,
                    runSpacing: 12,
                    children: [
                      for (final MapEntry(:key, :value)
                          in book.languages.entries)
                        FilledButton(
                          onPressed: () {
                            Navigator.pop(context);
                            GoRouter.of(context).pushReplacement(
                              '/hear/$value?page=${now.page + 1}',
                            );
                          },
                          child: Text(languageName(key)),
                        ),
                    ],
                  ),
                ],
                FilledButton(
                  onPressed: () => Navigator.pop(context),
                  style: FilledButton.styleFrom(
                    backgroundColor: Hue.sky,
                    foregroundColor: Hue.line,
                  ),
                  child: Text(words.done),
                ),
              ],
            ),
          ),
        );
      },
    ),
  ),
);
