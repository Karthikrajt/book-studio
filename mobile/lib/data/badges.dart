import 'dart:async';

import 'package:drift/drift.dart' show Value;
import 'package:flutter_bloc/flutter_bloc.dart';

import '../draw/artworks.dart';
import '../play/my_games.dart';
import 'database.dart';
import 'library.dart';
import 'my_shelf.dart';
import 'remote_settings.dart';

/// What a badge counts. The server may add badges of these kinds without a new app.
enum Deed { stories, pictures, drawings, games, stars }

/// Earned when something was done [at] times.
class Badge {
  const Badge(this.id, this.deed, this.at);

  final String id;
  final Deed deed;
  final int at;

  /// The same list as on the server (BadgeRules), for a phone that never had a network.
  static const first = [
    Badge('stories_1', Deed.stories, 1),
    Badge('stories_5', Deed.stories, 5),
    Badge('stories_15', Deed.stories, 15),
    Badge('stories_40', Deed.stories, 40),
    Badge('pictures_1', Deed.pictures, 1),
    Badge('pictures_5', Deed.pictures, 5),
    Badge('pictures_20', Deed.pictures, 20),
    Badge('drawings_1', Deed.drawings, 1),
    Badge('drawings_5', Deed.drawings, 5),
    Badge('drawings_20', Deed.drawings, 20),
    Badge('games_1', Deed.games, 1),
    Badge('games_10', Deed.games, 10),
    Badge('games_30', Deed.games, 30),
    Badge('stars_25', Deed.stars, 25),
    Badge('stars_100', Deed.stars, 100),
  ];

  /// A kind of badge this app has no words for is left out.
  static List<Badge> list(List<dynamic> badges) => [
    for (final badge in badges)
      if (badge case {
        'key': final String id,
        'count': final String count,
        'at': final int at,
      })
        if (Deed.values.asNameMap()[count] case final deed? when at > 0)
          Badge(id, deed, at),
  ];
}

/// The badges earned, each with its time. They are counted on the phone, so they come without a network too.
class Badges extends Cubit<Map<String, EarnedBadge>> {
  Badges(
    this._database,
    this._settings,
    this._shelf,
    this._artworks,
    this._games,
  ) : super(const {});

  final KidsDatabase _database;
  final SettingsCubit _settings;
  final MyShelf _shelf;
  final Artworks _artworks;
  final MyGames _games;
  late final List<StreamSubscription<void>> _news;
  Future<void> _work = Future.value();

  Future<void> start() async {
    _news = [
      for (final news in <Stream<void>>[
        _settings.stream,
        _shelf.stream,
        _artworks.stream,
        _games.stream,
      ])
        news.listen((_) => _count()),
    ];
    await _show();
    await _count();
  }

  @override
  Future<void> close() async {
    for (final one in _news) {
      await one.cancel();
    }
    return super.close();
  }

  int done(Deed deed) => switch (deed) {
    Deed.stories =>
      _shelf.state
          .where(
            (b) => b.finishedAt != null && b.kind != BookKind.colouring.name,
          )
          .length,
    Deed.pictures =>
      _artworks.state.where((a) => a.finished && a.book != null).length,
    Deed.drawings =>
      _artworks.state.where((a) => a.finished && a.book == null).length,
    Deed.games => _games.state.length,
    Deed.stars => _games.allStars,
  };

  /// One count after another, so that no badge is earned twice.
  Future<void> _count() => _work = _work.then((_) async {
    final won = [
      for (final badge in _settings.state.badges)
        if (!state.containsKey(badge.id) && done(badge.deed) >= badge.at)
          badge.id,
    ];
    if (won.isEmpty || isClosed) return;
    final now = DateTime.now();
    await _merge([for (final id in won) (id, now)], seen: false);
  });

  /// The child saw them: they are no longer new.
  Future<void> seen() async {
    if (state.values.every((b) => b.seen)) return;
    await _database
        .update(_database.earnedBadges)
        .write(const EarnedBadgesCompanion(seen: Value(true)));
    await _show();
  }

  List<Json> lines() => [
    for (final badge in state.values)
      {'badge': badge.id, 'at': badge.at.toUtc().toIso8601String()},
  ];

  Future<void> takeIn(Object? lines) => _merge([
    for (final line in lines as List? ?? const [])
      if (line case {'badge': final String id, 'at': final String at})
        (id, DateTime.parse(at).toLocal()),
  ], seen: true);

  /// The earliest time counts, as on the server.
  Future<void> _merge(
    List<(String, DateTime)> news, {
    required bool seen,
  }) async {
    for (final (id, at) in news) {
      final old = await (_database.select(
        _database.earnedBadges,
      )..where((b) => b.id.equals(id))).getSingleOrNull();
      if (old != null && !at.isBefore(old.at)) continue;
      await _database
          .into(_database.earnedBadges)
          .insertOnConflictUpdate(
            EarnedBadgesCompanion.insert(
              id: id,
              at: at,
              seen: Value(old?.seen ?? seen),
            ),
          );
    }
    await _show();
  }

  Future<void> _show() async {
    final all = await _database.select(_database.earnedBadges).get();
    if (!isClosed) emit({for (final b in all) b.id: b});
  }
}
