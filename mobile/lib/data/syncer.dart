import 'dart:async';

import 'package:dio/dio.dart';

import '../draw/artwork_sync.dart';
import '../draw/artworks.dart';
import '../play/my_games.dart';
import 'badges.dart';
import 'my_shelf.dart';
import 'session.dart';

/// Keeps this phone and the other phones of the account the same. Nobody ever waits for it, and without an account it rests.
class Syncer {
  Syncer(
    this._session,
    this._shelf,
    this._games,
    this._badges,
    Artworks artworks,
    this._pictures,
  ) {
    _news = [
      _session.stream
          .map((s) => s.signedIn)
          .distinct()
          .where((signedIn) => signedIn)
          .listen((_) => now()),
      artworks.stream.listen((works) {
        if (works.any((a) => !a.sent) || artworks.bin.any((a) => !a.sent)) {
          _soon();
        }
      }),
    ];
  }

  final SessionCubit _session;
  final MyShelf _shelf;
  final MyGames _games;
  final Badges _badges;
  final ArtworkSync _pictures;
  late final List<StreamSubscription<void>> _news;
  Timer? _timer;
  Future<void>? _running;

  void _soon() {
    if (!_session.state.signedIn || _running != null) return;
    _timer?.cancel();
    _timer = Timer(const Duration(seconds: 10), now);
  }

  /// One at a time. Whoever asks while it runs gets the same one.
  Future<void> now() => _running ??= _run().whenComplete(() => _running = null);

  Future<void> _run() async {
    _timer?.cancel();
    if (!_session.state.signedIn) return;
    try {
      await _shelf.sync(_session, _games, _badges);
      await _pictures.run(_session);
    } on DioException {
      // Another time. What is on the phone counts here.
    } on TypeError {
      // An answer of another shape.
    } on FormatException {
      // The same.
    }
  }

  void dispose() {
    _timer?.cancel();
    for (final one in _news) {
      one.cancel();
    }
  }
}
