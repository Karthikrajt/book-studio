import 'package:drift/drift.dart';
import 'package:drift_flutter/drift_flutter.dart';

part 'database.g.dart';

/// Named values: what the server said last, and this phone's own choices.
class Saved extends Table {
  TextColumn get key => text()();
  TextColumn get json => text()();
  DateTimeColumn get savedAt => dateTime()();

  @override
  Set<Column> get primaryKey => {key};
}

/// Books somebody opened or gave a heart on this phone, or on another one of the same account.
class MyBooks extends Table {
  TextColumn get id => text()();
  TextColumn get kind => text()();
  TextColumn get name => text()();
  TextColumn get cover => text()();

  /// The page to go on with. 0 after the end, and before the start.
  IntColumn get page => integer().withDefault(const Constant(0))();
  IntColumn get furthest => integer().withDefault(const Constant(0))();
  DateTimeColumn get finishedAt => dateTime().nullable()();
  DateTimeColumn get readAt => dateTime().nullable()();
  BoolColumn get heart => boolean().withDefault(const Constant(false))();
  DateTimeColumn get heartAt => dateTime().nullable()();

  @override
  Set<Column> get primaryKey => {id};
}

/// How often something happened since the last time the sums were sent. Nothing here says when, or who.
class Sums extends Table {
  TextColumn get measure => text()();
  TextColumn get book => text()();
  IntColumn get count => integer()();

  @override
  Set<Column> get primaryKey => {measure, book};
}

/// The child's own pictures. What they look like is in files; this is the list of them.
@DataClassName('Artwork')
class ArtworkTable extends Table {
  @override
  String get tableName => 'artworks';

  TextColumn get id => text()();

  /// The page that was coloured. Without a book it is a free drawing.
  TextColumn get book => text().nullable()();
  IntColumn get page => integer().nullable()();
  TextColumn get name => text().withDefault(const Constant(''))();
  BoolColumn get finished => boolean().withDefault(const Constant(false))();
  BoolColumn get heart => boolean().withDefault(const Constant(false))();
  DateTimeColumn get changedAt => dateTime()();
  DateTimeColumn get deletedAt => dateTime().nullable()();

  /// For an account: which version of the server this one goes on from, and whether the server has what is here.
  IntColumn get version => integer().withDefault(const Constant(0))();
  BoolColumn get sent => boolean().withDefault(const Constant(false))();

  @override
  Set<Column> get primaryKey => {id};
}

/// The best the child did in a game.
class GameResults extends Table {
  TextColumn get id => text()();
  IntColumn get stars => integer()();
  DateTimeColumn get firstAt => dateTime()();

  @override
  Set<Column> get primaryKey => {id};
}

/// A badge the child earned. It is never taken away.
@DataClassName('EarnedBadge')
class EarnedBadges extends Table {
  TextColumn get id => text()();
  DateTimeColumn get at => dateTime()();

  /// The child has been on the screen that shows it.
  BoolColumn get seen => boolean().withDefault(const Constant(false))();

  @override
  Set<Column> get primaryKey => {id};
}

/// Books somebody wants on this phone with everything in them.
@DataClassName('DownloadRow')
class DownloadTable extends Table {
  @override
  String get tableName => 'downloads';

  TextColumn get id => text()();
  TextColumn get kind => text()();
  TextColumn get name => text()();
  TextColumn get cover => text()();
  IntColumn get bytes => integer()();
  DateTimeColumn get askedAt => dateTime()();

  /// When it was all here the last time it was looked at. Null: something is missing.
  DateTimeColumn get readyAt => dateTime().nullable()();

  @override
  Set<Column> get primaryKey => {id};
}

/// Everything the app keeps on this phone. It opens without a network; the server only ever has a copy.
@DriftDatabase(
  tables: [
    Saved,
    MyBooks,
    Sums,
    ArtworkTable,
    GameResults,
    EarnedBadges,
    DownloadTable,
  ],
)
class KidsDatabase extends _$KidsDatabase {
  KidsDatabase([QueryExecutor? where])
    : super(where ?? driftDatabase(name: 'kids'));

  @override
  int get schemaVersion => 6;

  @override
  MigrationStrategy get migration => MigrationStrategy(
    onUpgrade: (m, from, to) async {
      if (from < 2) {
        await m.createTable(myBooks);
        await m.createTable(sums);
        await customStatement('DROP TABLE IF EXISTS outbox');
      }
      if (from < 3) await m.createTable(artworkTable);
      if (from < 4) await m.createTable(gameResults);
      if (from < 5) await m.createTable(earnedBadges);
      if (from < 6) await m.createTable(downloadTable);
    },
  );

  Future<String?> read(String key) async => (await (select(
    saved,
  )..where((s) => s.key.equals(key))).getSingleOrNull())?.json;

  Future<void> write(String key, String json) => into(saved)
      .insertOnConflictUpdate(
        SavedCompanion.insert(key: key, json: json, savedAt: DateTime.now()),
      );

  /// Somebody opened it just now: [Saved.savedAt] says when something was used last.
  Future<void> touch(String key) =>
      (update(saved)..where((s) => s.key.equals(key))).write(
        SavedCompanion(savedAt: Value(DateTime.now())),
      );

  Future<void> forget(String key) =>
      (delete(saved)..where((s) => s.key.equals(key))).go();

  Future<void> addToSum(String measure, String book) => into(sums).insert(
    SumsCompanion.insert(measure: measure, book: book, count: 1),
    onConflict: DoUpdate(
      (old) => SumsCompanion.custom(count: old.count + const Constant(1)),
    ),
  );
}
