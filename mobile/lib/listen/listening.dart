import 'dart:async';
import 'dart:convert';

import 'package:flutter/foundation.dart';
import 'package:flutter_bloc/flutter_bloc.dart';

import '../data/database.dart';
import '../data/library.dart';
import '../data/my_shelf.dart';
import 'ears.dart';
import 'teller.dart';

const speeds = [.75, 1.0, 1.25];

/// What is heard now. Tellers and the screen both go by [page], so the page shown is the page heard.
class Listening {
  const Listening({
    this.book,
    this.page = 0,
    this.playing = false,
    this.ended = false,
    this.stuck = false,
    this.voice,
    this.phoneSpeaks = false,
    this.speed = 1,
    this.voiceVolume = 1,
    this.musicVolume = .3,
    this.sleepAt,
  });

  final Book? book;

  /// Counted from 0.
  final int page;
  final bool playing, ended;

  /// The page couldn't be read: it isn't on the phone and there is no network.
  final bool stuck;

  /// Who reads. Null: the phone.
  final Voice? voice;

  /// The phone has a voice for this book's language, and the owner allows it.
  final bool phoneSpeaks;
  final double speed, voiceVolume, musicVolume;
  final DateTime? sleepAt;

  bool get hasTeller => voice != null || phoneSpeaks;

  Listening copy({
    int? page,
    bool? playing,
    bool? ended,
    bool? stuck,
    Voice? Function()? voice,
    double? speed,
    double? voiceVolume,
    double? musicVolume,
    DateTime? Function()? sleepAt,
  }) => Listening(
    book: book,
    page: page ?? this.page,
    playing: playing ?? this.playing,
    ended: ended ?? this.ended,
    stuck: stuck ?? this.stuck,
    voice: voice == null ? this.voice : voice(),
    phoneSpeaks: phoneSpeaks,
    speed: speed ?? this.speed,
    voiceVolume: voiceVolume ?? this.voiceVolume,
    musicVolume: musicVolume ?? this.musicVolume,
    sleepAt: sleepAt == null ? this.sleepAt : sleepAt(),
  );
}

/// Reads a book aloud, page after page, with the screen on or off.
class ListenPlayer extends Cubit<Listening> {
  ListenPlayer(this._database, this._library, this._shelf, this._ears)
    : super(const Listening());

  static const _key = 'listen';

  /// Between two pages, and for a page without words.
  static const breath = Duration(milliseconds: 700),
      look = Duration(seconds: 4);
  static const fading = 10;

  final KidsDatabase _database;
  final Library _library;
  final MyShelf _shelf;
  final Ears _ears;
  Ears get ears => _ears;

  /// Goes up whenever something else is to be heard, so that what runs knows it is over.
  int _turn = 0;
  Timer? _clock;

  Teller get _teller => switch (state.voice) {
    final voice? => _ears.recorded(voice),
    null => _ears.phone,
  };

  ValueListenable<Span?> get word => _teller.word;

  /// Gets a book ready. With [page], counted from 1, it begins there.
  Future<void> open(
    Book book, {
    int page = 1,
    required bool phoneAllowed,
  }) async {
    if (state.book?.id == book.id && state.book?.release == book.release) {
      return;
    }
    await leave();
    Json chosen = const {};
    try {
      chosen = jsonDecode(await _database.read(_key) ?? '{}') as Json;
    } on FormatException {
      // The usual, then.
    }
    double share(String name, double usual) => switch (chosen[name]) {
      final num it => it.toDouble().clamp(0, 1),
      _ => usual,
    };
    final speaks = phoneAllowed && await _ears.phoneSpeaks(book.language);
    final speed = switch (chosen['speed']) {
      final num it when speeds.contains(it.toDouble()) => it.toDouble(),
      _ => 1.0,
    };
    final first = page.clamp(1, book.pages.length) - 1;
    emit(
      Listening(
        book: book,
        page: first,
        voice:
            book.voices.where((v) => v.id == chosen['voice']).firstOrNull ??
            book.voices.firstOrNull,
        phoneSpeaks: speaks,
        speed: speed,
        voiceVolume: share('voiceVolume', 1),
        musicVolume: share('musicVolume', .3),
      ),
    );
    unawaited(_keep(book));
  }

  Future<void> _keep(Book book) async {
    try {
      await _library.pictures.keep(book.pictures);
      await _library.pictures.keepSounds(book.sounds);
    } on Exception {
      // Each page tries by itself when its turn comes.
    }
  }

  Future<void> play() async {
    final book = state.book;
    if (book == null || state.playing || !state.hasTeller) return;
    final turn = ++_turn;
    emit(
      state.copy(
        playing: true,
        stuck: false,
        ended: false,
        page: state.ended ? 0 : null,
      ),
    );
    if (!await _ears.begin(this, hush: pause)) {
      if (turn == _turn) emit(state.copy(playing: false));
      return;
    }
    if (turn != _turn) return;
    await _sound();
    unawaited(_music(turn));
    await _shelf.opened(book);
    await _run(turn);
  }

  Future<void> _run(int turn) async {
    final book = state.book!;
    while (turn == _turn) {
      final page = book.pages[state.page];
      await _shelf.turned(book, state.page + 1);
      if (turn != _turn) return;
      if (page.words.isEmpty) {
        await Future<void>.delayed(look);
      } else {
        try {
          final whole = await _teller.tell(book, page);
          if (!whole && turn == _turn) return await pause();
        } on Object {
          if (turn == _turn) {
            await pause();
            emit(state.copy(stuck: true));
          }
          return;
        }
      }
      if (turn != _turn) return;
      if (state.page + 1 == book.pages.length) {
        await _shelf.finished(book);
        if (turn != _turn) return;
        await pause();
        _sleepOff();
        _teller.forget();
        emit(state.copy(ended: true));
        return;
      }
      await Future<void>.delayed(breath);
      if (turn == _turn) emit(state.copy(page: state.page + 1));
    }
  }

  Future<void> _music(int turn) async {
    final hash = state.book?.music;
    if (hash == null) return;
    try {
      final sound = await _library.pictures.sound(hash);
      if (turn == _turn) await _ears.music(sound);
    } on Exception {
      // The story goes on without it.
    }
  }

  Future<void> pause() async {
    _turn++;
    if (!state.playing) return;
    emit(state.copy(playing: false));
    await _teller.pause();
    await _ears.stopMusic();
    await _ears.end();
  }

  /// To this page, counted from 0.
  Future<void> go(int page) async {
    final book = state.book;
    if (book == null || page < 0 || page >= book.pages.length) return;
    await _again(() => emit(state.copy(page: page, ended: false)));
    await _shelf.turned(book, page + 1);
  }

  Future<void> choose(Voice? voice) async {
    await _again(() => emit(state.copy(voice: () => voice)));
    await _remember();
  }

  Future<void> setSpeed(double speed) async {
    emit(state.copy(speed: speed));
    await _sound();
    await _remember();
  }

  Future<void> setVolumes({double? voice, double? music}) async {
    emit(state.copy(voiceVolume: voice, musicVolume: music));
    await _sound();
    await _remember();
  }

  /// Something else is to be heard, from the start of its page.
  Future<void> _again(VoidCallback change) async {
    final turn = ++_turn;
    final playing = state.playing;
    await _teller.pause();
    _teller.forget();
    if (turn != _turn) return;
    change();
    if (!playing) return;
    await _sound();
    unawaited(_run(turn));
  }

  /// Everything grows quiet and stops after this time. Null: only at the end of the story.
  void sleepIn(Duration? time) {
    _sleepOff();
    if (time == null) return;
    emit(state.copy(sleepAt: () => DateTime.now().add(time)));
    _clock = Timer.periodic(const Duration(seconds: 1), (_) => _tick());
  }

  Future<void> _tick() async {
    final left = state.sleepAt?.difference(DateTime.now()).inSeconds;
    if (left == null) return;
    if (left <= 0) {
      _sleepOff();
      return pause();
    }
    if (left < fading && state.playing) await _sound(left / fading);
  }

  void _sleepOff() {
    _clock?.cancel();
    _clock = null;
    if (state.sleepAt != null) emit(state.copy(sleepAt: () => null));
  }

  Future<void> _sound([double share = 1]) async {
    await _teller.speed(state.speed);
    await _teller.volume(state.voiceVolume * share);
    await _ears.musicVolume(state.musicVolume * share);
  }

  Future<void> _remember() => _database.write(
    _key,
    jsonEncode({
      'speed': state.speed,
      'voiceVolume': state.voiceVolume,
      'musicVolume': state.musicVolume,
      'voice': state.voice?.id,
    }),
  );

  /// Nothing is heard any more, and the lock screen is empty.
  /// With [id], only when it is this book that is heard.
  Future<void> leave([String? id]) async {
    if (state.book == null || (id != null && state.book!.id != id)) return;
    _sleepOff();
    await pause();
    _teller.forget();
    emit(const Listening());
  }
}
