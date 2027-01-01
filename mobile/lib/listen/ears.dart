import 'dart:async';
import 'dart:io';

import 'package:audio_service/audio_service.dart';
import 'package:audio_session/audio_session.dart';
import 'package:flutter/foundation.dart';
import 'package:just_audio/just_audio.dart';

import '../data/library.dart';
import '../data/pictures.dart';
import 'listening.dart';
import 'teller.dart';

/// The app's own little sounds (assets/sounds).
enum Ding { right, no, done }

/// Everything of the phone that makes a sound or is heard by it. Tests have a silent one.
abstract class Ears {
  Teller recorded(Voice voice);
  Teller get phone;
  Future<bool> phoneSpeaks(String language);

  /// Before the first sound: other apps grow quiet, and the lock screen gets its buttons. [hush] is called when a call comes
  /// or the headphones are pulled out. False: another app, such as a call, doesn't let go of the sound.
  Future<bool> begin(ListenPlayer player, {required VoidCallback hush});
  Future<void> end();

  /// Goes round and round until it is stopped.
  Future<void> music(File sound);
  Future<void> musicVolume(double share);
  Future<void> stopMusic();

  /// A question or a word of a game, in the phone's own voice.
  Future<void> say(String text, String language);
  Future<void> hushSaying();
  Future<void> ding(Ding sound);
}

class RealEars implements Ears {
  RealEars(this._box);

  final PictureBox _box;
  late final _recorded = RecordedTeller(_box);
  late final _phone = PhoneTeller();
  late final _music = AudioPlayer(
    handleInterruptions: false,
    handleAudioSessionActivation: false,
  );
  Future<AudioSession>? _session;
  final _hushes = <StreamSubscription<void>>[];
  Future<_LockScreen>? _lockScreen;

  @override
  Teller recorded(Voice voice) => _recorded..voice = voice;

  @override
  Teller get phone => _phone;

  @override
  Future<bool> phoneSpeaks(String language) => _phone.speaks(language);

  @override
  Future<bool> begin(ListenPlayer player, {required VoidCallback hush}) async {
    final session = await (_session ??= AudioSession.instance);
    if (_hushes.isEmpty) {
      await session.configure(const AudioSessionConfiguration.speech());
      _hushes
        ..add(
          session.interruptionEventStream.listen(
            (e) => e.begin ? hush() : null,
          ),
        )
        ..add(session.becomingNoisyEventStream.listen((_) => hush()));
    }
    try {
      (await (_lockScreen ??= AudioService.init(
        builder: () => _LockScreen(player, _box),
        config: const AudioServiceConfig(
          androidNotificationChannelId: 'in.dhiruvs.kids.listen',
          androidNotificationChannelName: 'Listen',
          androidNotificationOngoing: true,
        ),
      ))).show();
    } on Exception {
      _lockScreen =
          null; // The story is heard without buttons on the lock screen.
    }
    return session.setActive(true);
  }

  @override
  Future<void> end() async {
    await (await _session)?.setActive(false);
  }

  @override
  Future<void> music(File sound) async {
    await _music.setFilePath(sound.path);
    await _music.setLoopMode(LoopMode.one);
    unawaited(_music.play());
  }

  @override
  Future<void> musicVolume(double share) => _music.setVolume(share);

  @override
  Future<void> stopMusic() => _music.stop();

  @override
  Future<void> say(String text, String language) => _phone.say(text, language);

  @override
  Future<void> hushSaying() => _phone.hushSaying();

  late final _ding = AudioPlayer(
    handleInterruptions: false,
    handleAudioSessionActivation: false,
  );

  @override
  Future<void> ding(Ding sound) async {
    try {
      await _ding.setAsset('assets/sounds/${sound.name}.wav');
      await _ding.play();
    } on Exception {
      // A game goes on without its sounds.
    }
  }
}

/// The buttons on the lock screen and on headphones.
class _LockScreen extends BaseAudioHandler {
  _LockScreen(this._player, this._box) {
    _player.stream.listen((_) => show());
  }

  final ListenPlayer _player;
  final PictureBox _box;
  String? _shown;

  @override
  Future<void> play() => _player.play();
  @override
  Future<void> pause() => _player.pause();
  @override
  Future<void> stop() => _player.leave();
  @override
  Future<void> skipToNext() => _player.go(_player.state.page + 1);
  @override
  Future<void> skipToPrevious() => _player.go(_player.state.page - 1);

  void show() {
    final now = _player.state;
    final book = now.book;
    if (book == null) {
      _shown = null;
      playbackState.add(PlaybackState());
      return;
    }
    if (_shown != book.id) {
      _shown = book.id;
      unawaited(_name(book));
    }
    playbackState.add(
      PlaybackState(
        controls: [
          MediaControl.skipToPrevious,
          now.playing ? MediaControl.pause : MediaControl.play,
          MediaControl.skipToNext,
        ],
        androidCompactActionIndices: const [0, 1, 2],
        processingState: AudioProcessingState.ready,
        playing: now.playing,
      ),
    );
  }

  Future<void> _name(Book book) async {
    mediaItem.add(MediaItem(id: book.id, title: book.name));
    try {
      final cover = await _box.picture(book.cover.small);
      if (_shown == book.id) {
        mediaItem.add(
          MediaItem(id: book.id, title: book.name, artUri: cover.uri),
        );
      }
    } on Exception {
      // Without its cover, then.
    }
  }
}
