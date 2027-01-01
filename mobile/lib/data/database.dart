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

/// Everything the app keeps on this phone. It opens without a network; the server only ever has a copy.
@DriftDatabase(tables: [Saved, MyBooks, Sums])
class KidsDatabase extends _$KidsDatabase {
  KidsDatabase([QueryExecutor? where])
    : super(where ?? driftDatabase(name: 'kids'));

  @override
  int get schemaVersion => 2;

  @override
  MigrationStrategy get migration => MigrationStrategy(
    onUpgrade: (m, from, to) async {
      if (from < 2) {
        await m.createTable(myBooks);
        await m.createTable(sums);
        await customStatement('DROP TABLE IF EXISTS outbox');
      }
    },
  );

  Future<String?> read(String key) async => (await (select(
    saved,
  )..where((s) => s.key.equals(key))).getSingleOrNull())?.json;

  Future<void> write(String key, String json) => into(saved)
      .insertOnConflictUpdate(
        SavedCompanion.insert(key: key, json: json, savedAt: DateTime.now()),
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
