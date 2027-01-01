// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'database.dart';

// ignore_for_file: type=lint
class $SavedTable extends Saved with TableInfo<$SavedTable, SavedData> {
  @override
  final GeneratedDatabase attachedDatabase;
  final String? _alias;
  $SavedTable(this.attachedDatabase, [this._alias]);
  static const VerificationMeta _keyMeta = const VerificationMeta('key');
  @override
  late final GeneratedColumn<String> key = GeneratedColumn<String>(
    'key',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _jsonMeta = const VerificationMeta('json');
  @override
  late final GeneratedColumn<String> json = GeneratedColumn<String>(
    'json',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _savedAtMeta = const VerificationMeta(
    'savedAt',
  );
  @override
  late final GeneratedColumn<DateTime> savedAt = GeneratedColumn<DateTime>(
    'saved_at',
    aliasedName,
    false,
    type: DriftSqlType.dateTime,
    requiredDuringInsert: true,
  );
  @override
  List<GeneratedColumn> get $columns => [key, json, savedAt];
  @override
  String get aliasedName => _alias ?? actualTableName;
  @override
  String get actualTableName => $name;
  static const String $name = 'saved';
  @override
  VerificationContext validateIntegrity(
    Insertable<SavedData> instance, {
    bool isInserting = false,
  }) {
    final context = VerificationContext();
    final data = instance.toColumns(true);
    if (data.containsKey('key')) {
      context.handle(
        _keyMeta,
        key.isAcceptableOrUnknown(data['key']!, _keyMeta),
      );
    } else if (isInserting) {
      context.missing(_keyMeta);
    }
    if (data.containsKey('json')) {
      context.handle(
        _jsonMeta,
        json.isAcceptableOrUnknown(data['json']!, _jsonMeta),
      );
    } else if (isInserting) {
      context.missing(_jsonMeta);
    }
    if (data.containsKey('saved_at')) {
      context.handle(
        _savedAtMeta,
        savedAt.isAcceptableOrUnknown(data['saved_at']!, _savedAtMeta),
      );
    } else if (isInserting) {
      context.missing(_savedAtMeta);
    }
    return context;
  }

  @override
  Set<GeneratedColumn> get $primaryKey => {key};
  @override
  SavedData map(Map<String, dynamic> data, {String? tablePrefix}) {
    final effectivePrefix = tablePrefix != null ? '$tablePrefix.' : '';
    return SavedData(
      key: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}key'],
      )!,
      json: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}json'],
      )!,
      savedAt: attachedDatabase.typeMapping.read(
        DriftSqlType.dateTime,
        data['${effectivePrefix}saved_at'],
      )!,
    );
  }

  @override
  $SavedTable createAlias(String alias) {
    return $SavedTable(attachedDatabase, alias);
  }
}

class SavedData extends DataClass implements Insertable<SavedData> {
  final String key;
  final String json;
  final DateTime savedAt;
  const SavedData({
    required this.key,
    required this.json,
    required this.savedAt,
  });
  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    map['key'] = Variable<String>(key);
    map['json'] = Variable<String>(json);
    map['saved_at'] = Variable<DateTime>(savedAt);
    return map;
  }

  SavedCompanion toCompanion(bool nullToAbsent) {
    return SavedCompanion(
      key: Value(key),
      json: Value(json),
      savedAt: Value(savedAt),
    );
  }

  factory SavedData.fromJson(
    Map<String, dynamic> json, {
    ValueSerializer? serializer,
  }) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return SavedData(
      key: serializer.fromJson<String>(json['key']),
      json: serializer.fromJson<String>(json['json']),
      savedAt: serializer.fromJson<DateTime>(json['savedAt']),
    );
  }
  @override
  Map<String, dynamic> toJson({ValueSerializer? serializer}) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return <String, dynamic>{
      'key': serializer.toJson<String>(key),
      'json': serializer.toJson<String>(json),
      'savedAt': serializer.toJson<DateTime>(savedAt),
    };
  }

  SavedData copyWith({String? key, String? json, DateTime? savedAt}) =>
      SavedData(
        key: key ?? this.key,
        json: json ?? this.json,
        savedAt: savedAt ?? this.savedAt,
      );
  SavedData copyWithCompanion(SavedCompanion data) {
    return SavedData(
      key: data.key.present ? data.key.value : this.key,
      json: data.json.present ? data.json.value : this.json,
      savedAt: data.savedAt.present ? data.savedAt.value : this.savedAt,
    );
  }

  @override
  String toString() {
    return (StringBuffer('SavedData(')
          ..write('key: $key, ')
          ..write('json: $json, ')
          ..write('savedAt: $savedAt')
          ..write(')'))
        .toString();
  }

  @override
  int get hashCode => Object.hash(key, json, savedAt);
  @override
  bool operator ==(Object other) =>
      identical(this, other) ||
      (other is SavedData &&
          other.key == this.key &&
          other.json == this.json &&
          other.savedAt == this.savedAt);
}

class SavedCompanion extends UpdateCompanion<SavedData> {
  final Value<String> key;
  final Value<String> json;
  final Value<DateTime> savedAt;
  final Value<int> rowid;
  const SavedCompanion({
    this.key = const Value.absent(),
    this.json = const Value.absent(),
    this.savedAt = const Value.absent(),
    this.rowid = const Value.absent(),
  });
  SavedCompanion.insert({
    required String key,
    required String json,
    required DateTime savedAt,
    this.rowid = const Value.absent(),
  }) : key = Value(key),
       json = Value(json),
       savedAt = Value(savedAt);
  static Insertable<SavedData> custom({
    Expression<String>? key,
    Expression<String>? json,
    Expression<DateTime>? savedAt,
    Expression<int>? rowid,
  }) {
    return RawValuesInsertable({
      if (key != null) 'key': key,
      if (json != null) 'json': json,
      if (savedAt != null) 'saved_at': savedAt,
      if (rowid != null) 'rowid': rowid,
    });
  }

  SavedCompanion copyWith({
    Value<String>? key,
    Value<String>? json,
    Value<DateTime>? savedAt,
    Value<int>? rowid,
  }) {
    return SavedCompanion(
      key: key ?? this.key,
      json: json ?? this.json,
      savedAt: savedAt ?? this.savedAt,
      rowid: rowid ?? this.rowid,
    );
  }

  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    if (key.present) {
      map['key'] = Variable<String>(key.value);
    }
    if (json.present) {
      map['json'] = Variable<String>(json.value);
    }
    if (savedAt.present) {
      map['saved_at'] = Variable<DateTime>(savedAt.value);
    }
    if (rowid.present) {
      map['rowid'] = Variable<int>(rowid.value);
    }
    return map;
  }

  @override
  String toString() {
    return (StringBuffer('SavedCompanion(')
          ..write('key: $key, ')
          ..write('json: $json, ')
          ..write('savedAt: $savedAt, ')
          ..write('rowid: $rowid')
          ..write(')'))
        .toString();
  }
}

class $OutboxTable extends Outbox with TableInfo<$OutboxTable, OutboxData> {
  @override
  final GeneratedDatabase attachedDatabase;
  final String? _alias;
  $OutboxTable(this.attachedDatabase, [this._alias]);
  static const VerificationMeta _placeMeta = const VerificationMeta('place');
  @override
  late final GeneratedColumn<int> place = GeneratedColumn<int>(
    'place',
    aliasedName,
    false,
    hasAutoIncrement: true,
    type: DriftSqlType.int,
    requiredDuringInsert: false,
    defaultConstraints: GeneratedColumn.constraintIsAlways(
      'PRIMARY KEY AUTOINCREMENT',
    ),
  );
  static const VerificationMeta _idMeta = const VerificationMeta('id');
  @override
  late final GeneratedColumn<String> id = GeneratedColumn<String>(
    'id',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
    defaultConstraints: GeneratedColumn.constraintIsAlways('UNIQUE'),
  );
  static const VerificationMeta _ownerMeta = const VerificationMeta('owner');
  @override
  late final GeneratedColumn<String> owner = GeneratedColumn<String>(
    'owner',
    aliasedName,
    true,
    type: DriftSqlType.string,
    requiredDuringInsert: false,
  );
  static const VerificationMeta _kindMeta = const VerificationMeta('kind');
  @override
  late final GeneratedColumn<String> kind = GeneratedColumn<String>(
    'kind',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _jsonMeta = const VerificationMeta('json');
  @override
  late final GeneratedColumn<String> json = GeneratedColumn<String>(
    'json',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _madeAtMeta = const VerificationMeta('madeAt');
  @override
  late final GeneratedColumn<DateTime> madeAt = GeneratedColumn<DateTime>(
    'made_at',
    aliasedName,
    false,
    type: DriftSqlType.dateTime,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _triesMeta = const VerificationMeta('tries');
  @override
  late final GeneratedColumn<int> tries = GeneratedColumn<int>(
    'tries',
    aliasedName,
    false,
    type: DriftSqlType.int,
    requiredDuringInsert: false,
    defaultValue: const Constant(0),
  );
  @override
  List<GeneratedColumn> get $columns => [
    place,
    id,
    owner,
    kind,
    json,
    madeAt,
    tries,
  ];
  @override
  String get aliasedName => _alias ?? actualTableName;
  @override
  String get actualTableName => $name;
  static const String $name = 'outbox';
  @override
  VerificationContext validateIntegrity(
    Insertable<OutboxData> instance, {
    bool isInserting = false,
  }) {
    final context = VerificationContext();
    final data = instance.toColumns(true);
    if (data.containsKey('place')) {
      context.handle(
        _placeMeta,
        place.isAcceptableOrUnknown(data['place']!, _placeMeta),
      );
    }
    if (data.containsKey('id')) {
      context.handle(_idMeta, id.isAcceptableOrUnknown(data['id']!, _idMeta));
    } else if (isInserting) {
      context.missing(_idMeta);
    }
    if (data.containsKey('owner')) {
      context.handle(
        _ownerMeta,
        owner.isAcceptableOrUnknown(data['owner']!, _ownerMeta),
      );
    }
    if (data.containsKey('kind')) {
      context.handle(
        _kindMeta,
        kind.isAcceptableOrUnknown(data['kind']!, _kindMeta),
      );
    } else if (isInserting) {
      context.missing(_kindMeta);
    }
    if (data.containsKey('json')) {
      context.handle(
        _jsonMeta,
        json.isAcceptableOrUnknown(data['json']!, _jsonMeta),
      );
    } else if (isInserting) {
      context.missing(_jsonMeta);
    }
    if (data.containsKey('made_at')) {
      context.handle(
        _madeAtMeta,
        madeAt.isAcceptableOrUnknown(data['made_at']!, _madeAtMeta),
      );
    } else if (isInserting) {
      context.missing(_madeAtMeta);
    }
    if (data.containsKey('tries')) {
      context.handle(
        _triesMeta,
        tries.isAcceptableOrUnknown(data['tries']!, _triesMeta),
      );
    }
    return context;
  }

  @override
  Set<GeneratedColumn> get $primaryKey => {place};
  @override
  OutboxData map(Map<String, dynamic> data, {String? tablePrefix}) {
    final effectivePrefix = tablePrefix != null ? '$tablePrefix.' : '';
    return OutboxData(
      place: attachedDatabase.typeMapping.read(
        DriftSqlType.int,
        data['${effectivePrefix}place'],
      )!,
      id: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}id'],
      )!,
      owner: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}owner'],
      ),
      kind: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}kind'],
      )!,
      json: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}json'],
      )!,
      madeAt: attachedDatabase.typeMapping.read(
        DriftSqlType.dateTime,
        data['${effectivePrefix}made_at'],
      )!,
      tries: attachedDatabase.typeMapping.read(
        DriftSqlType.int,
        data['${effectivePrefix}tries'],
      )!,
    );
  }

  @override
  $OutboxTable createAlias(String alias) {
    return $OutboxTable(attachedDatabase, alias);
  }
}

class OutboxData extends DataClass implements Insertable<OutboxData> {
  final int place;
  final String id;

  /// The account the change belongs to. Null: nobody is signed in, and the change stays on this phone.
  final String? owner;
  final String kind;
  final String json;
  final DateTime madeAt;
  final int tries;
  const OutboxData({
    required this.place,
    required this.id,
    this.owner,
    required this.kind,
    required this.json,
    required this.madeAt,
    required this.tries,
  });
  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    map['place'] = Variable<int>(place);
    map['id'] = Variable<String>(id);
    if (!nullToAbsent || owner != null) {
      map['owner'] = Variable<String>(owner);
    }
    map['kind'] = Variable<String>(kind);
    map['json'] = Variable<String>(json);
    map['made_at'] = Variable<DateTime>(madeAt);
    map['tries'] = Variable<int>(tries);
    return map;
  }

  OutboxCompanion toCompanion(bool nullToAbsent) {
    return OutboxCompanion(
      place: Value(place),
      id: Value(id),
      owner: owner == null && nullToAbsent
          ? const Value.absent()
          : Value(owner),
      kind: Value(kind),
      json: Value(json),
      madeAt: Value(madeAt),
      tries: Value(tries),
    );
  }

  factory OutboxData.fromJson(
    Map<String, dynamic> json, {
    ValueSerializer? serializer,
  }) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return OutboxData(
      place: serializer.fromJson<int>(json['place']),
      id: serializer.fromJson<String>(json['id']),
      owner: serializer.fromJson<String?>(json['owner']),
      kind: serializer.fromJson<String>(json['kind']),
      json: serializer.fromJson<String>(json['json']),
      madeAt: serializer.fromJson<DateTime>(json['madeAt']),
      tries: serializer.fromJson<int>(json['tries']),
    );
  }
  @override
  Map<String, dynamic> toJson({ValueSerializer? serializer}) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return <String, dynamic>{
      'place': serializer.toJson<int>(place),
      'id': serializer.toJson<String>(id),
      'owner': serializer.toJson<String?>(owner),
      'kind': serializer.toJson<String>(kind),
      'json': serializer.toJson<String>(json),
      'madeAt': serializer.toJson<DateTime>(madeAt),
      'tries': serializer.toJson<int>(tries),
    };
  }

  OutboxData copyWith({
    int? place,
    String? id,
    Value<String?> owner = const Value.absent(),
    String? kind,
    String? json,
    DateTime? madeAt,
    int? tries,
  }) => OutboxData(
    place: place ?? this.place,
    id: id ?? this.id,
    owner: owner.present ? owner.value : this.owner,
    kind: kind ?? this.kind,
    json: json ?? this.json,
    madeAt: madeAt ?? this.madeAt,
    tries: tries ?? this.tries,
  );
  OutboxData copyWithCompanion(OutboxCompanion data) {
    return OutboxData(
      place: data.place.present ? data.place.value : this.place,
      id: data.id.present ? data.id.value : this.id,
      owner: data.owner.present ? data.owner.value : this.owner,
      kind: data.kind.present ? data.kind.value : this.kind,
      json: data.json.present ? data.json.value : this.json,
      madeAt: data.madeAt.present ? data.madeAt.value : this.madeAt,
      tries: data.tries.present ? data.tries.value : this.tries,
    );
  }

  @override
  String toString() {
    return (StringBuffer('OutboxData(')
          ..write('place: $place, ')
          ..write('id: $id, ')
          ..write('owner: $owner, ')
          ..write('kind: $kind, ')
          ..write('json: $json, ')
          ..write('madeAt: $madeAt, ')
          ..write('tries: $tries')
          ..write(')'))
        .toString();
  }

  @override
  int get hashCode => Object.hash(place, id, owner, kind, json, madeAt, tries);
  @override
  bool operator ==(Object other) =>
      identical(this, other) ||
      (other is OutboxData &&
          other.place == this.place &&
          other.id == this.id &&
          other.owner == this.owner &&
          other.kind == this.kind &&
          other.json == this.json &&
          other.madeAt == this.madeAt &&
          other.tries == this.tries);
}

class OutboxCompanion extends UpdateCompanion<OutboxData> {
  final Value<int> place;
  final Value<String> id;
  final Value<String?> owner;
  final Value<String> kind;
  final Value<String> json;
  final Value<DateTime> madeAt;
  final Value<int> tries;
  const OutboxCompanion({
    this.place = const Value.absent(),
    this.id = const Value.absent(),
    this.owner = const Value.absent(),
    this.kind = const Value.absent(),
    this.json = const Value.absent(),
    this.madeAt = const Value.absent(),
    this.tries = const Value.absent(),
  });
  OutboxCompanion.insert({
    this.place = const Value.absent(),
    required String id,
    this.owner = const Value.absent(),
    required String kind,
    required String json,
    required DateTime madeAt,
    this.tries = const Value.absent(),
  }) : id = Value(id),
       kind = Value(kind),
       json = Value(json),
       madeAt = Value(madeAt);
  static Insertable<OutboxData> custom({
    Expression<int>? place,
    Expression<String>? id,
    Expression<String>? owner,
    Expression<String>? kind,
    Expression<String>? json,
    Expression<DateTime>? madeAt,
    Expression<int>? tries,
  }) {
    return RawValuesInsertable({
      if (place != null) 'place': place,
      if (id != null) 'id': id,
      if (owner != null) 'owner': owner,
      if (kind != null) 'kind': kind,
      if (json != null) 'json': json,
      if (madeAt != null) 'made_at': madeAt,
      if (tries != null) 'tries': tries,
    });
  }

  OutboxCompanion copyWith({
    Value<int>? place,
    Value<String>? id,
    Value<String?>? owner,
    Value<String>? kind,
    Value<String>? json,
    Value<DateTime>? madeAt,
    Value<int>? tries,
  }) {
    return OutboxCompanion(
      place: place ?? this.place,
      id: id ?? this.id,
      owner: owner ?? this.owner,
      kind: kind ?? this.kind,
      json: json ?? this.json,
      madeAt: madeAt ?? this.madeAt,
      tries: tries ?? this.tries,
    );
  }

  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    if (place.present) {
      map['place'] = Variable<int>(place.value);
    }
    if (id.present) {
      map['id'] = Variable<String>(id.value);
    }
    if (owner.present) {
      map['owner'] = Variable<String>(owner.value);
    }
    if (kind.present) {
      map['kind'] = Variable<String>(kind.value);
    }
    if (json.present) {
      map['json'] = Variable<String>(json.value);
    }
    if (madeAt.present) {
      map['made_at'] = Variable<DateTime>(madeAt.value);
    }
    if (tries.present) {
      map['tries'] = Variable<int>(tries.value);
    }
    return map;
  }

  @override
  String toString() {
    return (StringBuffer('OutboxCompanion(')
          ..write('place: $place, ')
          ..write('id: $id, ')
          ..write('owner: $owner, ')
          ..write('kind: $kind, ')
          ..write('json: $json, ')
          ..write('madeAt: $madeAt, ')
          ..write('tries: $tries')
          ..write(')'))
        .toString();
  }
}

abstract class _$KidsDatabase extends GeneratedDatabase {
  _$KidsDatabase(QueryExecutor e) : super(e);
  $KidsDatabaseManager get managers => $KidsDatabaseManager(this);
  late final $SavedTable saved = $SavedTable(this);
  late final $OutboxTable outbox = $OutboxTable(this);
  @override
  Iterable<TableInfo<Table, Object?>> get allTables =>
      allSchemaEntities.whereType<TableInfo<Table, Object?>>();
  @override
  List<DatabaseSchemaEntity> get allSchemaEntities => [saved, outbox];
}

typedef $$SavedTableCreateCompanionBuilder = SavedCompanion Function({
  required String key,
  required String json,
  required DateTime savedAt,
  Value<int> rowid,
});
typedef $$SavedTableUpdateCompanionBuilder = SavedCompanion Function({
  Value<String> key,
  Value<String> json,
  Value<DateTime> savedAt,
  Value<int> rowid,
});

class $$SavedTableFilterComposer extends Composer<_$KidsDatabase, $SavedTable> {
  $$SavedTableFilterComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnFilters<String> get key => $composableBuilder(
    column: $table.key,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get json => $composableBuilder(
    column: $table.json,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<DateTime> get savedAt => $composableBuilder(
    column: $table.savedAt,
    builder: (column) => ColumnFilters(column),
  );
}

class $$SavedTableOrderingComposer
    extends Composer<_$KidsDatabase, $SavedTable> {
  $$SavedTableOrderingComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnOrderings<String> get key => $composableBuilder(
    column: $table.key,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get json => $composableBuilder(
    column: $table.json,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<DateTime> get savedAt => $composableBuilder(
    column: $table.savedAt,
    builder: (column) => ColumnOrderings(column),
  );
}

class $$SavedTableAnnotationComposer
    extends Composer<_$KidsDatabase, $SavedTable> {
  $$SavedTableAnnotationComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  GeneratedColumn<String> get key =>
      $composableBuilder(column: $table.key, builder: (column) => column);

  GeneratedColumn<String> get json =>
      $composableBuilder(column: $table.json, builder: (column) => column);

  GeneratedColumn<DateTime> get savedAt =>
      $composableBuilder(column: $table.savedAt, builder: (column) => column);
}

class $$SavedTableTableManager
    extends
        RootTableManager<
          _$KidsDatabase,
          $SavedTable,
          SavedData,
          $$SavedTableFilterComposer,
          $$SavedTableOrderingComposer,
          $$SavedTableAnnotationComposer,
          $$SavedTableCreateCompanionBuilder,
          $$SavedTableUpdateCompanionBuilder,
          (SavedData, BaseReferences<_$KidsDatabase, $SavedTable, SavedData>),
          SavedData,
          PrefetchHooks Function()
        > {
  $$SavedTableTableManager(_$KidsDatabase db, $SavedTable table)
    : super(
        TableManagerState(
          db: db,
          table: table,
          createFilteringComposer: () =>
              $$SavedTableFilterComposer($db: db, $table: table),
          createOrderingComposer: () =>
              $$SavedTableOrderingComposer($db: db, $table: table),
          createComputedFieldComposer: () =>
              $$SavedTableAnnotationComposer($db: db, $table: table),
          updateCompanionCallback:
              ({
                Value<String> key = const Value.absent(),
                Value<String> json = const Value.absent(),
                Value<DateTime> savedAt = const Value.absent(),
                Value<int> rowid = const Value.absent(),
              }) => SavedCompanion(
                key: key,
                json: json,
                savedAt: savedAt,
                rowid: rowid,
              ),
          createCompanionCallback:
              ({
                required String key,
                required String json,
                required DateTime savedAt,
                Value<int> rowid = const Value.absent(),
              }) => SavedCompanion.insert(
                key: key,
                json: json,
                savedAt: savedAt,
                rowid: rowid,
              ),
          withReferenceMapper: (p0) => p0
              .map(
                (e) => (
                  e.readTable<$SavedTable, SavedData>(table),
                  BaseReferences<_$KidsDatabase, $SavedTable, SavedData>(
                    db,
                    table,
                    e,
                  ),
                ),
              )
              .toList(),
          prefetchHooksCallback: null,
        ),
      );
}

typedef $$SavedTableProcessedTableManager =
    ProcessedTableManager<
      _$KidsDatabase,
      $SavedTable,
      SavedData,
      $$SavedTableFilterComposer,
      $$SavedTableOrderingComposer,
      $$SavedTableAnnotationComposer,
      $$SavedTableCreateCompanionBuilder,
      $$SavedTableUpdateCompanionBuilder,
      (SavedData, BaseReferences<_$KidsDatabase, $SavedTable, SavedData>),
      SavedData,
      PrefetchHooks Function()
    >;
typedef $$OutboxTableCreateCompanionBuilder = OutboxCompanion Function({
  Value<int> place,
  required String id,
  Value<String?> owner,
  required String kind,
  required String json,
  required DateTime madeAt,
  Value<int> tries,
});
typedef $$OutboxTableUpdateCompanionBuilder = OutboxCompanion Function({
  Value<int> place,
  Value<String> id,
  Value<String?> owner,
  Value<String> kind,
  Value<String> json,
  Value<DateTime> madeAt,
  Value<int> tries,
});

class $$OutboxTableFilterComposer
    extends Composer<_$KidsDatabase, $OutboxTable> {
  $$OutboxTableFilterComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnFilters<int> get place => $composableBuilder(
    column: $table.place,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get id => $composableBuilder(
    column: $table.id,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get owner => $composableBuilder(
    column: $table.owner,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get kind => $composableBuilder(
    column: $table.kind,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get json => $composableBuilder(
    column: $table.json,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<DateTime> get madeAt => $composableBuilder(
    column: $table.madeAt,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<int> get tries => $composableBuilder(
    column: $table.tries,
    builder: (column) => ColumnFilters(column),
  );
}

class $$OutboxTableOrderingComposer
    extends Composer<_$KidsDatabase, $OutboxTable> {
  $$OutboxTableOrderingComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnOrderings<int> get place => $composableBuilder(
    column: $table.place,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get id => $composableBuilder(
    column: $table.id,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get owner => $composableBuilder(
    column: $table.owner,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get kind => $composableBuilder(
    column: $table.kind,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get json => $composableBuilder(
    column: $table.json,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<DateTime> get madeAt => $composableBuilder(
    column: $table.madeAt,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<int> get tries => $composableBuilder(
    column: $table.tries,
    builder: (column) => ColumnOrderings(column),
  );
}

class $$OutboxTableAnnotationComposer
    extends Composer<_$KidsDatabase, $OutboxTable> {
  $$OutboxTableAnnotationComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  GeneratedColumn<int> get place =>
      $composableBuilder(column: $table.place, builder: (column) => column);

  GeneratedColumn<String> get id =>
      $composableBuilder(column: $table.id, builder: (column) => column);

  GeneratedColumn<String> get owner =>
      $composableBuilder(column: $table.owner, builder: (column) => column);

  GeneratedColumn<String> get kind =>
      $composableBuilder(column: $table.kind, builder: (column) => column);

  GeneratedColumn<String> get json =>
      $composableBuilder(column: $table.json, builder: (column) => column);

  GeneratedColumn<DateTime> get madeAt =>
      $composableBuilder(column: $table.madeAt, builder: (column) => column);

  GeneratedColumn<int> get tries =>
      $composableBuilder(column: $table.tries, builder: (column) => column);
}

class $$OutboxTableTableManager
    extends
        RootTableManager<
          _$KidsDatabase,
          $OutboxTable,
          OutboxData,
          $$OutboxTableFilterComposer,
          $$OutboxTableOrderingComposer,
          $$OutboxTableAnnotationComposer,
          $$OutboxTableCreateCompanionBuilder,
          $$OutboxTableUpdateCompanionBuilder,
          (
            OutboxData,
            BaseReferences<_$KidsDatabase, $OutboxTable, OutboxData>,
          ),
          OutboxData,
          PrefetchHooks Function()
        > {
  $$OutboxTableTableManager(_$KidsDatabase db, $OutboxTable table)
    : super(
        TableManagerState(
          db: db,
          table: table,
          createFilteringComposer: () =>
              $$OutboxTableFilterComposer($db: db, $table: table),
          createOrderingComposer: () =>
              $$OutboxTableOrderingComposer($db: db, $table: table),
          createComputedFieldComposer: () =>
              $$OutboxTableAnnotationComposer($db: db, $table: table),
          updateCompanionCallback:
              ({
                Value<int> place = const Value.absent(),
                Value<String> id = const Value.absent(),
                Value<String?> owner = const Value.absent(),
                Value<String> kind = const Value.absent(),
                Value<String> json = const Value.absent(),
                Value<DateTime> madeAt = const Value.absent(),
                Value<int> tries = const Value.absent(),
              }) => OutboxCompanion(
                place: place,
                id: id,
                owner: owner,
                kind: kind,
                json: json,
                madeAt: madeAt,
                tries: tries,
              ),
          createCompanionCallback:
              ({
                Value<int> place = const Value.absent(),
                required String id,
                Value<String?> owner = const Value.absent(),
                required String kind,
                required String json,
                required DateTime madeAt,
                Value<int> tries = const Value.absent(),
              }) => OutboxCompanion.insert(
                place: place,
                id: id,
                owner: owner,
                kind: kind,
                json: json,
                madeAt: madeAt,
                tries: tries,
              ),
          withReferenceMapper: (p0) => p0
              .map(
                (e) => (
                  e.readTable<$OutboxTable, OutboxData>(table),
                  BaseReferences<_$KidsDatabase, $OutboxTable, OutboxData>(
                    db,
                    table,
                    e,
                  ),
                ),
              )
              .toList(),
          prefetchHooksCallback: null,
        ),
      );
}

typedef $$OutboxTableProcessedTableManager =
    ProcessedTableManager<
      _$KidsDatabase,
      $OutboxTable,
      OutboxData,
      $$OutboxTableFilterComposer,
      $$OutboxTableOrderingComposer,
      $$OutboxTableAnnotationComposer,
      $$OutboxTableCreateCompanionBuilder,
      $$OutboxTableUpdateCompanionBuilder,
      (OutboxData, BaseReferences<_$KidsDatabase, $OutboxTable, OutboxData>),
      OutboxData,
      PrefetchHooks Function()
    >;

class $KidsDatabaseManager {
  final _$KidsDatabase _db;
  $KidsDatabaseManager(this._db);
  $$SavedTableTableManager get saved =>
      $$SavedTableTableManager(_db, _db.saved);
  $$OutboxTableTableManager get outbox =>
      $$OutboxTableTableManager(_db, _db.outbox);
}
