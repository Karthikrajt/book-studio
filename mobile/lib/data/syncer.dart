import 'dart:async';
import 'dart:math';

import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';

import '../draw/artwork_sync.dart';
import '../draw/artworks.dart';
import '../play/my_games.dart';
import 'badges.dart';
import 'downloads.dart';
import 'my_shelf.dart';
import 'network.dart';
import 'session.dart';

/// Does one thing again and again: after each failure it waits longer, up to an hour, and when all is well it looks now and then.
class Again {
  Again(this._what);

  /// False: it has to be tried again.
  final Future<bool> Function() _what;

  Timer? _timer;
  Future<void>? _running;
  int _failed = 0;
  bool _more = false, _rests = false;

  static Duration waitAfter(int failures) => failures == 0
      ? const Duration(minutes: 30)
      : Duration(minutes: min(60, 1 << min(failures - 1, 6)));

  /// One at a time. Whoever asks while it runs gets the same one.
  Future<void> now() => _running ??= _run().whenComplete(() => _running = null);

  void soon() {
    if (_running != null) {
      _more = true;
    } else {
      _in(const Duration(seconds: 10));
    }
  }

  Future<void> _run() async {
    _timer?.cancel();
    _more = false;
    _failed = await _what() ? 0 : _failed + 1;
    _in(_more ? const Duration(seconds: 10) : waitAfter(_failed));
  }

  void _in(Duration wait) {
    _timer?.cancel();
    if (!_rests) _timer = Timer(wait, now);
  }

  /// Nobody looks at the app. The phone wouldn't keep the time anyway.
  void rest() {
    _rests = true;
    _timer?.cancel();
  }

  Future<void> wake() {
    _rests = false;
    return now();
  }
}

/// Keeps this phone and the other phones of the account the same, and goes on with downloads. Nobody ever waits for it.
class Syncer {
  Syncer(
    this._session,
    this._shelf,
    this._games,
    this._badges,
    this._downloads,
    Network network,
    Artworks artworks,
    this._pictures,
  ) {
    _news = [
      _session.stream
          .map((s) => s.signedIn)
          .distinct()
          .where((signedIn) => signedIn)
          .listen((_) => account.now()),
      artworks.stream.listen((works) {
        if (_session.state.signedIn &&
            (works.any((a) => !a.sent) || artworks.bin.any((a) => !a.sent))) {
          account.soon();
        }
      }),
      network.changes.listen((way) {
        if (way == Way.none) return;
        account.now();
        books.now();
      }),
    ];
  }

  final SessionCubit _session;
  final MyShelf _shelf;
  final MyGames _games;
  final Badges _badges;
  final Downloads _downloads;
  final ArtworkSync _pictures;
  late final List<StreamSubscription<void>> _news;

  @visibleForTesting
  late final account = Again(_account);
  @visibleForTesting
  late final books = Again(_downloads.go);

  Future<void> wake() => Future.wait([account.wake(), books.wake()]);

  void rest() {
    account.rest();
    books.rest();
  }

  Future<bool> _account() async {
    if (!_session.state.signedIn) return true;
    try {
      await _shelf.sync(_session, _games, _badges);
      await _pictures.run(_session);
    } on DioException {
      return false; // Another time. What is on the phone counts here.
    } on TypeError {
      // An answer of another shape.
    } on FormatException {
      // The same.
    }
    return true;
  }

  void dispose() {
    rest();
    for (final one in _news) {
      one.cancel();
    }
  }
}
