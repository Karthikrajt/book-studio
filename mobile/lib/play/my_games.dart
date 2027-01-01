import 'package:flutter_bloc/flutter_bloc.dart';

import '../data/database.dart';
import '../data/library.dart';

/// The stars won in each game, on this phone or on another one of the account.
class MyGames extends Cubit<Map<String, GameResult>> {
  MyGames(this._database) : super(const {});

  final KidsDatabase _database;

  int stars(String game) => state[game]?.stars ?? 0;

  int get allStars => state.values.fold(0, (sum, r) => sum + r.stars);

  Future<void> start() async {
    final all = await _database.select(_database.gameResults).get();
    if (!isClosed) emit({for (final r in all) r.id: r});
  }

  Future<void> won(String game, int stars) =>
      _merge([(game, stars, DateTime.now())]);

  List<Json> lines() => [
    for (final r in state.values)
      {
        'game': r.id,
        'stars': r.stars,
        'at': r.firstAt.toUtc().toIso8601String(),
      },
  ];

  Future<void> takeIn(Object? lines) => _merge([
    for (final line in lines as List? ?? const [])
      if (line case {
        'game': final String game,
        'stars': final int stars,
        'at': final String at,
      })
        (game, stars, DateTime.parse(at).toLocal()),
  ]);

  /// The most stars and the earliest time, in whatever order the news comes: the same rule as on the server.
  Future<void> _merge(List<(String, int, DateTime)> news) async {
    for (final (game, stars, at) in news) {
      final old = state[game];
      await _database
          .into(_database.gameResults)
          .insertOnConflictUpdate(
            GameResultsCompanion.insert(
              id: game,
              stars: old == null || stars > old.stars ? stars : old.stars,
              firstAt: old == null || at.isBefore(old.firstAt)
                  ? at
                  : old.firstAt,
            ),
          );
    }
    await start();
  }
}
