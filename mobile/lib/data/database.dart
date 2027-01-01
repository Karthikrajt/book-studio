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

/// Changes that wait for the network. Each has its own id, so the server counts it once however often it is sent.
class Outbox extends Table {
  IntColumn get place => integer().autoIncrement()();
  TextColumn get id => text().unique()();

  /// The account the change belongs to. Null: nobody is signed in, and the change stays on this phone.
  TextColumn get owner => text().nullable()();
  TextColumn get kind => text()();
  TextColumn get json => text()();
  DateTimeColumn get madeAt => dateTime()();
  IntColumn get tries => integer().withDefault(const Constant(0))();
}

/// Everything the app keeps on this phone. It opens without a network; the server only ever has a copy.
@DriftDatabase(tables: [Saved, Outbox])
class KidsDatabase extends _$KidsDatabase {
  KidsDatabase([QueryExecutor? where])
    : super(where ?? driftDatabase(name: 'kids'));

  @override
  int get schemaVersion => 1;

  Future<String?> read(String key) async => (await (select(
    saved,
  )..where((s) => s.key.equals(key))).getSingleOrNull())?.json;

  Future<void> write(String key, String json) => into(saved)
      .insertOnConflictUpdate(
        SavedCompanion.insert(key: key, json: json, savedAt: DateTime.now()),
      );

  Future<void> forget(String key) =>
      (delete(saved)..where((s) => s.key.equals(key))).go();

  /// Puts a change in the list. Call it in the same [transaction] as the change itself, so that neither is ever lost alone.
  Future<void> queue({
    required String id,
    required String kind,
    required String json,
    String? owner,
  }) => into(outbox).insert(
    OutboxCompanion.insert(
      id: id,
      kind: kind,
      json: json,
      madeAt: DateTime.now(),
      owner: Value(owner),
    ),
  );

  /// The oldest changes of this account, in the order they were made.
  Future<List<OutboxData>> waiting(String owner, {int most = 100}) =>
      (select(outbox)
            ..where((o) => o.owner.equals(owner))
            ..orderBy([(o) => OrderingTerm(expression: o.place)])
            ..limit(most))
          .get();

  Future<void> sent(Iterable<String> ids) =>
      (delete(outbox)..where((o) => o.id.isIn(ids))).go();
}
