import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter_tts/flutter_tts.dart';
import 'package:just_audio/just_audio.dart';

import '../data/library.dart';
import '../data/pictures.dart';

/// Where the word is that is heard now: from and to, in [BookPage.words].
typedef Span = (int from, int to);

/// Reads one page aloud after another.
abstract class Teller {
  /// The word being read, where the teller knows it.
  ValueListenable<Span?> get word;

  /// Reads the page to its end, or goes on where [pause] stopped it. False: it was stopped. Throws when it can't be read.
  Future<bool> tell(Book book, BookPage page);
  Future<void> pause();

  /// The next [tell] begins at the start of its page.
  void forget();
  Future<void> speed(double times);
  Future<void> volume(double share);
}

/// Plays what somebody recorded in the studio.
class RecordedTeller implements Teller {
  RecordedTeller(this._box);

  final PictureBox _box;

  /// Which of the book's voices reads.
  Voice? voice;
  String? _at;
  late final _player = AudioPlayer(
    handleInterruptions: false,
    handleAudioSessionActivation: false,
  );

  @override
  final ValueNotifier<Span?> word = ValueNotifier(null);

  @override
  Future<bool> tell(Book book, BookPage page) async {
    final hash = voice!.clips[page.number];
    if (hash == null) return true;
    if (_at != hash) {
      _at = null;
      await _player.setFilePath((await _box.sound(hash)).path);
      _at = hash;
    }
    await _player.play();
    final ended = _player.processingState == ProcessingState.completed;
    if (ended) {
      _at = null;
      await _player.pause();
    }
    return ended;
  }

  @override
  Future<void> pause() => _player.pause();

  @override
  void forget() => _at = null;

  @override
  Future<void> speed(double times) => _player.setSpeed(times);

  @override
  Future<void> volume(double share) => _player.setVolume(share);
}

/// The voice that is in the phone. It costs nothing and needs no network; not every phone has one for every language.
class PhoneTeller implements Teller {
  PhoneTeller() {
    _phone.setProgressHandler((text, from, to, _) {
      _from = _began + from;
      word.value = (_from, _began + to);
    });
    _phone.setCompletionHandler(() => _end(true));
    _phone.setErrorHandler((problem) {
      final waiting = _waiting;
      _waiting = null;
      waiting?.completeError(StateError('$problem'));
    });
  }

  final _phone = FlutterTts();
  Completer<bool>? _waiting;
  int _began = 0, _from = 0;
  String? _language;
  double _share = 1;

  @override
  final ValueNotifier<Span?> word = ValueNotifier(null);

  static const _codes = {'Tamil': 'ta-IN', 'Hindi': 'hi-IN'};
  static String _code(String language) => _codes[language] ?? 'en-IN';

  Future<bool> speaks(String language) async {
    try {
      return await _phone.isLanguageAvailable(_code(language)) == true;
    } on Exception {
      return false; // A phone without any voice.
    }
  }

  @override
  Future<bool> tell(Book book, BookPage page) async {
    if (_language != book.language) {
      await _phone.setLanguage(_code(book.language));
      _language = book.language;
    }
    await _phone.setVolume(_share);
    _began = _from;
    final waiting = _waiting = Completer();
    if (await _phone.speak(page.words.substring(_began)) != 1) {
      _waiting = null;
      throw StateError('The phone has no voice ready');
    }
    return waiting.future;
  }

  void _end(bool whole) {
    final waiting = _waiting;
    _waiting = null;
    if (whole) forget();
    waiting?.complete(whole);
  }

  @override
  Future<void> pause() async {
    await _phone.stop();
    _end(false);
  }

  @override
  void forget() {
    _from = 0;
    word.value = null;
  }

  // For this plugin half is the speed of everyday speech.
  @override
  Future<void> speed(double times) => _phone.setSpeechRate(times / 2);

  @override
  Future<void> volume(double share) async => _share = share;
}
