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

class $MyBooksTable extends MyBooks with TableInfo<$MyBooksTable, MyBook> {
  @override
  final GeneratedDatabase attachedDatabase;
  final String? _alias;
  $MyBooksTable(this.attachedDatabase, [this._alias]);
  static const VerificationMeta _idMeta = const VerificationMeta('id');
  @override
  late final GeneratedColumn<String> id = GeneratedColumn<String>(
    'id',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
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
  static const VerificationMeta _nameMeta = const VerificationMeta('name');
  @override
  late final GeneratedColumn<String> name = GeneratedColumn<String>(
    'name',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _coverMeta = const VerificationMeta('cover');
  @override
  late final GeneratedColumn<String> cover = GeneratedColumn<String>(
    'cover',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _pageMeta = const VerificationMeta('page');
  @override
  late final GeneratedColumn<int> page = GeneratedColumn<int>(
    'page',
    aliasedName,
    false,
    type: DriftSqlType.int,
    requiredDuringInsert: false,
    defaultValue: const Constant(0),
  );
  static const VerificationMeta _furthestMeta = const VerificationMeta(
    'furthest',
  );
  @override
  late final GeneratedColumn<int> furthest = GeneratedColumn<int>(
    'furthest',
    aliasedName,
    false,
    type: DriftSqlType.int,
    requiredDuringInsert: false,
    defaultValue: const Constant(0),
  );
  static const VerificationMeta _finishedAtMeta = const VerificationMeta(
    'finishedAt',
  );
  @override
  late final GeneratedColumn<DateTime> finishedAt = GeneratedColumn<DateTime>(
    'finished_at',
    aliasedName,
    true,
    type: DriftSqlType.dateTime,
    requiredDuringInsert: false,
  );
  static const VerificationMeta _readAtMeta = const VerificationMeta('readAt');
  @override
  late final GeneratedColumn<DateTime> readAt = GeneratedColumn<DateTime>(
    'read_at',
    aliasedName,
    true,
    type: DriftSqlType.dateTime,
    requiredDuringInsert: false,
  );
  static const VerificationMeta _heartMeta = const VerificationMeta('heart');
  @override
  late final GeneratedColumn<bool> heart = GeneratedColumn<bool>(
    'heart',
    aliasedName,
    false,
    type: DriftSqlType.bool,
    requiredDuringInsert: false,
    defaultConstraints: GeneratedColumn.constraintIsAlways(
      'CHECK ("heart" IN (0, 1))',
    ),
    defaultValue: const Constant(false),
  );
  static const VerificationMeta _heartAtMeta = const VerificationMeta(
    'heartAt',
  );
  @override
  late final GeneratedColumn<DateTime> heartAt = GeneratedColumn<DateTime>(
    'heart_at',
    aliasedName,
    true,
    type: DriftSqlType.dateTime,
    requiredDuringInsert: false,
  );
  @override
  List<GeneratedColumn> get $columns => [
    id,
    kind,
    name,
    cover,
    page,
    furthest,
    finishedAt,
    readAt,
    heart,
    heartAt,
  ];
  @override
  String get aliasedName => _alias ?? actualTableName;
  @override
  String get actualTableName => $name;
  static const String $name = 'my_books';
  @override
  VerificationContext validateIntegrity(
    Insertable<MyBook> instance, {
    bool isInserting = false,
  }) {
    final context = VerificationContext();
    final data = instance.toColumns(true);
    if (data.containsKey('id')) {
      context.handle(_idMeta, id.isAcceptableOrUnknown(data['id']!, _idMeta));
    } else if (isInserting) {
      context.missing(_idMeta);
    }
    if (data.containsKey('kind')) {
      context.handle(
        _kindMeta,
        kind.isAcceptableOrUnknown(data['kind']!, _kindMeta),
      );
    } else if (isInserting) {
      context.missing(_kindMeta);
    }
    if (data.containsKey('name')) {
      context.handle(
        _nameMeta,
        name.isAcceptableOrUnknown(data['name']!, _nameMeta),
      );
    } else if (isInserting) {
      context.missing(_nameMeta);
    }
    if (data.containsKey('cover')) {
      context.handle(
        _coverMeta,
        cover.isAcceptableOrUnknown(data['cover']!, _coverMeta),
      );
    } else if (isInserting) {
      context.missing(_coverMeta);
    }
    if (data.containsKey('page')) {
      context.handle(
        _pageMeta,
        page.isAcceptableOrUnknown(data['page']!, _pageMeta),
      );
    }
    if (data.containsKey('furthest')) {
      context.handle(
        _furthestMeta,
        furthest.isAcceptableOrUnknown(data['furthest']!, _furthestMeta),
      );
    }
    if (data.containsKey('finished_at')) {
      context.handle(
        _finishedAtMeta,
        finishedAt.isAcceptableOrUnknown(data['finished_at']!, _finishedAtMeta),
      );
    }
    if (data.containsKey('read_at')) {
      context.handle(
        _readAtMeta,
        readAt.isAcceptableOrUnknown(data['read_at']!, _readAtMeta),
      );
    }
    if (data.containsKey('heart')) {
      context.handle(
        _heartMeta,
        heart.isAcceptableOrUnknown(data['heart']!, _heartMeta),
      );
    }
    if (data.containsKey('heart_at')) {
      context.handle(
        _heartAtMeta,
        heartAt.isAcceptableOrUnknown(data['heart_at']!, _heartAtMeta),
      );
    }
    return context;
  }

  @override
  Set<GeneratedColumn> get $primaryKey => {id};
  @override
  MyBook map(Map<String, dynamic> data, {String? tablePrefix}) {
    final effectivePrefix = tablePrefix != null ? '$tablePrefix.' : '';
    return MyBook(
      id: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}id'],
      )!,
      kind: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}kind'],
      )!,
      name: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}name'],
      )!,
      cover: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}cover'],
      )!,
      page: attachedDatabase.typeMapping.read(
        DriftSqlType.int,
        data['${effectivePrefix}page'],
      )!,
      furthest: attachedDatabase.typeMapping.read(
        DriftSqlType.int,
        data['${effectivePrefix}furthest'],
      )!,
      finishedAt: attachedDatabase.typeMapping.read(
        DriftSqlType.dateTime,
        data['${effectivePrefix}finished_at'],
      ),
      readAt: attachedDatabase.typeMapping.read(
        DriftSqlType.dateTime,
        data['${effectivePrefix}read_at'],
      ),
      heart: attachedDatabase.typeMapping.read(
        DriftSqlType.bool,
        data['${effectivePrefix}heart'],
      )!,
      heartAt: attachedDatabase.typeMapping.read(
        DriftSqlType.dateTime,
        data['${effectivePrefix}heart_at'],
      ),
    );
  }

  @override
  $MyBooksTable createAlias(String alias) {
    return $MyBooksTable(attachedDatabase, alias);
  }
}

class MyBook extends DataClass implements Insertable<MyBook> {
  final String id;
  final String kind;
  final String name;
  final String cover;

  /// The page to go on with. 0 after the end, and before the start.
  final int page;
  final int furthest;
  final DateTime? finishedAt;
  final DateTime? readAt;
  final bool heart;
  final DateTime? heartAt;
  const MyBook({
    required this.id,
    required this.kind,
    required this.name,
    required this.cover,
    required this.page,
    required this.furthest,
    this.finishedAt,
    this.readAt,
    required this.heart,
    this.heartAt,
  });
  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    map['id'] = Variable<String>(id);
    map['kind'] = Variable<String>(kind);
    map['name'] = Variable<String>(name);
    map['cover'] = Variable<String>(cover);
    map['page'] = Variable<int>(page);
    map['furthest'] = Variable<int>(furthest);
    if (!nullToAbsent || finishedAt != null) {
      map['finished_at'] = Variable<DateTime>(finishedAt);
    }
    if (!nullToAbsent || readAt != null) {
      map['read_at'] = Variable<DateTime>(readAt);
    }
    map['heart'] = Variable<bool>(heart);
    if (!nullToAbsent || heartAt != null) {
      map['heart_at'] = Variable<DateTime>(heartAt);
    }
    return map;
  }

  MyBooksCompanion toCompanion(bool nullToAbsent) {
    return MyBooksCompanion(
      id: Value(id),
      kind: Value(kind),
      name: Value(name),
      cover: Value(cover),
      page: Value(page),
      furthest: Value(furthest),
      finishedAt: finishedAt == null && nullToAbsent
          ? const Value.absent()
          : Value(finishedAt),
      readAt: readAt == null && nullToAbsent
          ? const Value.absent()
          : Value(readAt),
      heart: Value(heart),
      heartAt: heartAt == null && nullToAbsent
          ? const Value.absent()
          : Value(heartAt),
    );
  }

  factory MyBook.fromJson(
    Map<String, dynamic> json, {
    ValueSerializer? serializer,
  }) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return MyBook(
      id: serializer.fromJson<String>(json['id']),
      kind: serializer.fromJson<String>(json['kind']),
      name: serializer.fromJson<String>(json['name']),
      cover: serializer.fromJson<String>(json['cover']),
      page: serializer.fromJson<int>(json['page']),
      furthest: serializer.fromJson<int>(json['furthest']),
      finishedAt: serializer.fromJson<DateTime?>(json['finishedAt']),
      readAt: serializer.fromJson<DateTime?>(json['readAt']),
      heart: serializer.fromJson<bool>(json['heart']),
      heartAt: serializer.fromJson<DateTime?>(json['heartAt']),
    );
  }
  @override
  Map<String, dynamic> toJson({ValueSerializer? serializer}) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return <String, dynamic>{
      'id': serializer.toJson<String>(id),
      'kind': serializer.toJson<String>(kind),
      'name': serializer.toJson<String>(name),
      'cover': serializer.toJson<String>(cover),
      'page': serializer.toJson<int>(page),
      'furthest': serializer.toJson<int>(furthest),
      'finishedAt': serializer.toJson<DateTime?>(finishedAt),
      'readAt': serializer.toJson<DateTime?>(readAt),
      'heart': serializer.toJson<bool>(heart),
      'heartAt': serializer.toJson<DateTime?>(heartAt),
    };
  }

  MyBook copyWith({
    String? id,
    String? kind,
    String? name,
    String? cover,
    int? page,
    int? furthest,
    Value<DateTime?> finishedAt = const Value.absent(),
    Value<DateTime?> readAt = const Value.absent(),
    bool? heart,
    Value<DateTime?> heartAt = const Value.absent(),
  }) => MyBook(
    id: id ?? this.id,
    kind: kind ?? this.kind,
    name: name ?? this.name,
    cover: cover ?? this.cover,
    page: page ?? this.page,
    furthest: furthest ?? this.furthest,
    finishedAt: finishedAt.present ? finishedAt.value : this.finishedAt,
    readAt: readAt.present ? readAt.value : this.readAt,
    heart: heart ?? this.heart,
    heartAt: heartAt.present ? heartAt.value : this.heartAt,
  );
  MyBook copyWithCompanion(MyBooksCompanion data) {
    return MyBook(
      id: data.id.present ? data.id.value : this.id,
      kind: data.kind.present ? data.kind.value : this.kind,
      name: data.name.present ? data.name.value : this.name,
      cover: data.cover.present ? data.cover.value : this.cover,
      page: data.page.present ? data.page.value : this.page,
      furthest: data.furthest.present ? data.furthest.value : this.furthest,
      finishedAt: data.finishedAt.present
          ? data.finishedAt.value
          : this.finishedAt,
      readAt: data.readAt.present ? data.readAt.value : this.readAt,
      heart: data.heart.present ? data.heart.value : this.heart,
      heartAt: data.heartAt.present ? data.heartAt.value : this.heartAt,
    );
  }

  @override
  String toString() {
    return (StringBuffer('MyBook(')
          ..write('id: $id, ')
          ..write('kind: $kind, ')
          ..write('name: $name, ')
          ..write('cover: $cover, ')
          ..write('page: $page, ')
          ..write('furthest: $furthest, ')
          ..write('finishedAt: $finishedAt, ')
          ..write('readAt: $readAt, ')
          ..write('heart: $heart, ')
          ..write('heartAt: $heartAt')
          ..write(')'))
        .toString();
  }

  @override
  int get hashCode => Object.hash(
    id,
    kind,
    name,
    cover,
    page,
    furthest,
    finishedAt,
    readAt,
    heart,
    heartAt,
  );
  @override
  bool operator ==(Object other) =>
      identical(this, other) ||
      (other is MyBook &&
          other.id == this.id &&
          other.kind == this.kind &&
          other.name == this.name &&
          other.cover == this.cover &&
          other.page == this.page &&
          other.furthest == this.furthest &&
          other.finishedAt == this.finishedAt &&
          other.readAt == this.readAt &&
          other.heart == this.heart &&
          other.heartAt == this.heartAt);
}

class MyBooksCompanion extends UpdateCompanion<MyBook> {
  final Value<String> id;
  final Value<String> kind;
  final Value<String> name;
  final Value<String> cover;
  final Value<int> page;
  final Value<int> furthest;
  final Value<DateTime?> finishedAt;
  final Value<DateTime?> readAt;
  final Value<bool> heart;
  final Value<DateTime?> heartAt;
  final Value<int> rowid;
  const MyBooksCompanion({
    this.id = const Value.absent(),
    this.kind = const Value.absent(),
    this.name = const Value.absent(),
    this.cover = const Value.absent(),
    this.page = const Value.absent(),
    this.furthest = const Value.absent(),
    this.finishedAt = const Value.absent(),
    this.readAt = const Value.absent(),
    this.heart = const Value.absent(),
    this.heartAt = const Value.absent(),
    this.rowid = const Value.absent(),
  });
  MyBooksCompanion.insert({
    required String id,
    required String kind,
    required String name,
    required String cover,
    this.page = const Value.absent(),
    this.furthest = const Value.absent(),
    this.finishedAt = const Value.absent(),
    this.readAt = const Value.absent(),
    this.heart = const Value.absent(),
    this.heartAt = const Value.absent(),
    this.rowid = const Value.absent(),
  }) : id = Value(id),
       kind = Value(kind),
       name = Value(name),
       cover = Value(cover);
  static Insertable<MyBook> custom({
    Expression<String>? id,
    Expression<String>? kind,
    Expression<String>? name,
    Expression<String>? cover,
    Expression<int>? page,
    Expression<int>? furthest,
    Expression<DateTime>? finishedAt,
    Expression<DateTime>? readAt,
    Expression<bool>? heart,
    Expression<DateTime>? heartAt,
    Expression<int>? rowid,
  }) {
    return RawValuesInsertable({
      if (id != null) 'id': id,
      if (kind != null) 'kind': kind,
      if (name != null) 'name': name,
      if (cover != null) 'cover': cover,
      if (page != null) 'page': page,
      if (furthest != null) 'furthest': furthest,
      if (finishedAt != null) 'finished_at': finishedAt,
      if (readAt != null) 'read_at': readAt,
      if (heart != null) 'heart': heart,
      if (heartAt != null) 'heart_at': heartAt,
      if (rowid != null) 'rowid': rowid,
    });
  }

  MyBooksCompanion copyWith({
    Value<String>? id,
    Value<String>? kind,
    Value<String>? name,
    Value<String>? cover,
    Value<int>? page,
    Value<int>? furthest,
    Value<DateTime?>? finishedAt,
    Value<DateTime?>? readAt,
    Value<bool>? heart,
    Value<DateTime?>? heartAt,
    Value<int>? rowid,
  }) {
    return MyBooksCompanion(
      id: id ?? this.id,
      kind: kind ?? this.kind,
      name: name ?? this.name,
      cover: cover ?? this.cover,
      page: page ?? this.page,
      furthest: furthest ?? this.furthest,
      finishedAt: finishedAt ?? this.finishedAt,
      readAt: readAt ?? this.readAt,
      heart: heart ?? this.heart,
      heartAt: heartAt ?? this.heartAt,
      rowid: rowid ?? this.rowid,
    );
  }

  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    if (id.present) {
      map['id'] = Variable<String>(id.value);
    }
    if (kind.present) {
      map['kind'] = Variable<String>(kind.value);
    }
    if (name.present) {
      map['name'] = Variable<String>(name.value);
    }
    if (cover.present) {
      map['cover'] = Variable<String>(cover.value);
    }
    if (page.present) {
      map['page'] = Variable<int>(page.value);
    }
    if (furthest.present) {
      map['furthest'] = Variable<int>(furthest.value);
    }
    if (finishedAt.present) {
      map['finished_at'] = Variable<DateTime>(finishedAt.value);
    }
    if (readAt.present) {
      map['read_at'] = Variable<DateTime>(readAt.value);
    }
    if (heart.present) {
      map['heart'] = Variable<bool>(heart.value);
    }
    if (heartAt.present) {
      map['heart_at'] = Variable<DateTime>(heartAt.value);
    }
    if (rowid.present) {
      map['rowid'] = Variable<int>(rowid.value);
    }
    return map;
  }

  @override
  String toString() {
    return (StringBuffer('MyBooksCompanion(')
          ..write('id: $id, ')
          ..write('kind: $kind, ')
          ..write('name: $name, ')
          ..write('cover: $cover, ')
          ..write('page: $page, ')
          ..write('furthest: $furthest, ')
          ..write('finishedAt: $finishedAt, ')
          ..write('readAt: $readAt, ')
          ..write('heart: $heart, ')
          ..write('heartAt: $heartAt, ')
          ..write('rowid: $rowid')
          ..write(')'))
        .toString();
  }
}

class $SumsTable extends Sums with TableInfo<$SumsTable, Sum> {
  @override
  final GeneratedDatabase attachedDatabase;
  final String? _alias;
  $SumsTable(this.attachedDatabase, [this._alias]);
  static const VerificationMeta _measureMeta = const VerificationMeta(
    'measure',
  );
  @override
  late final GeneratedColumn<String> measure = GeneratedColumn<String>(
    'measure',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _bookMeta = const VerificationMeta('book');
  @override
  late final GeneratedColumn<String> book = GeneratedColumn<String>(
    'book',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _countMeta = const VerificationMeta('count');
  @override
  late final GeneratedColumn<int> count = GeneratedColumn<int>(
    'count',
    aliasedName,
    false,
    type: DriftSqlType.int,
    requiredDuringInsert: true,
  );
  @override
  List<GeneratedColumn> get $columns => [measure, book, count];
  @override
  String get aliasedName => _alias ?? actualTableName;
  @override
  String get actualTableName => $name;
  static const String $name = 'sums';
  @override
  VerificationContext validateIntegrity(
    Insertable<Sum> instance, {
    bool isInserting = false,
  }) {
    final context = VerificationContext();
    final data = instance.toColumns(true);
    if (data.containsKey('measure')) {
      context.handle(
        _measureMeta,
        measure.isAcceptableOrUnknown(data['measure']!, _measureMeta),
      );
    } else if (isInserting) {
      context.missing(_measureMeta);
    }
    if (data.containsKey('book')) {
      context.handle(
        _bookMeta,
        book.isAcceptableOrUnknown(data['book']!, _bookMeta),
      );
    } else if (isInserting) {
      context.missing(_bookMeta);
    }
    if (data.containsKey('count')) {
      context.handle(
        _countMeta,
        count.isAcceptableOrUnknown(data['count']!, _countMeta),
      );
    } else if (isInserting) {
      context.missing(_countMeta);
    }
    return context;
  }

  @override
  Set<GeneratedColumn> get $primaryKey => {measure, book};
  @override
  Sum map(Map<String, dynamic> data, {String? tablePrefix}) {
    final effectivePrefix = tablePrefix != null ? '$tablePrefix.' : '';
    return Sum(
      measure: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}measure'],
      )!,
      book: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}book'],
      )!,
      count: attachedDatabase.typeMapping.read(
        DriftSqlType.int,
        data['${effectivePrefix}count'],
      )!,
    );
  }

  @override
  $SumsTable createAlias(String alias) {
    return $SumsTable(attachedDatabase, alias);
  }
}

class Sum extends DataClass implements Insertable<Sum> {
  final String measure;
  final String book;
  final int count;
  const Sum({required this.measure, required this.book, required this.count});
  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    map['measure'] = Variable<String>(measure);
    map['book'] = Variable<String>(book);
    map['count'] = Variable<int>(count);
    return map;
  }

  SumsCompanion toCompanion(bool nullToAbsent) {
    return SumsCompanion(
      measure: Value(measure),
      book: Value(book),
      count: Value(count),
    );
  }

  factory Sum.fromJson(
    Map<String, dynamic> json, {
    ValueSerializer? serializer,
  }) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return Sum(
      measure: serializer.fromJson<String>(json['measure']),
      book: serializer.fromJson<String>(json['book']),
      count: serializer.fromJson<int>(json['count']),
    );
  }
  @override
  Map<String, dynamic> toJson({ValueSerializer? serializer}) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return <String, dynamic>{
      'measure': serializer.toJson<String>(measure),
      'book': serializer.toJson<String>(book),
      'count': serializer.toJson<int>(count),
    };
  }

  Sum copyWith({String? measure, String? book, int? count}) => Sum(
    measure: measure ?? this.measure,
    book: book ?? this.book,
    count: count ?? this.count,
  );
  Sum copyWithCompanion(SumsCompanion data) {
    return Sum(
      measure: data.measure.present ? data.measure.value : this.measure,
      book: data.book.present ? data.book.value : this.book,
      count: data.count.present ? data.count.value : this.count,
    );
  }

  @override
  String toString() {
    return (StringBuffer('Sum(')
          ..write('measure: $measure, ')
          ..write('book: $book, ')
          ..write('count: $count')
          ..write(')'))
        .toString();
  }

  @override
  int get hashCode => Object.hash(measure, book, count);
  @override
  bool operator ==(Object other) =>
      identical(this, other) ||
      (other is Sum &&
          other.measure == this.measure &&
          other.book == this.book &&
          other.count == this.count);
}

class SumsCompanion extends UpdateCompanion<Sum> {
  final Value<String> measure;
  final Value<String> book;
  final Value<int> count;
  final Value<int> rowid;
  const SumsCompanion({
    this.measure = const Value.absent(),
    this.book = const Value.absent(),
    this.count = const Value.absent(),
    this.rowid = const Value.absent(),
  });
  SumsCompanion.insert({
    required String measure,
    required String book,
    required int count,
    this.rowid = const Value.absent(),
  }) : measure = Value(measure),
       book = Value(book),
       count = Value(count);
  static Insertable<Sum> custom({
    Expression<String>? measure,
    Expression<String>? book,
    Expression<int>? count,
    Expression<int>? rowid,
  }) {
    return RawValuesInsertable({
      if (measure != null) 'measure': measure,
      if (book != null) 'book': book,
      if (count != null) 'count': count,
      if (rowid != null) 'rowid': rowid,
    });
  }

  SumsCompanion copyWith({
    Value<String>? measure,
    Value<String>? book,
    Value<int>? count,
    Value<int>? rowid,
  }) {
    return SumsCompanion(
      measure: measure ?? this.measure,
      book: book ?? this.book,
      count: count ?? this.count,
      rowid: rowid ?? this.rowid,
    );
  }

  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    if (measure.present) {
      map['measure'] = Variable<String>(measure.value);
    }
    if (book.present) {
      map['book'] = Variable<String>(book.value);
    }
    if (count.present) {
      map['count'] = Variable<int>(count.value);
    }
    if (rowid.present) {
      map['rowid'] = Variable<int>(rowid.value);
    }
    return map;
  }

  @override
  String toString() {
    return (StringBuffer('SumsCompanion(')
          ..write('measure: $measure, ')
          ..write('book: $book, ')
          ..write('count: $count, ')
          ..write('rowid: $rowid')
          ..write(')'))
        .toString();
  }
}

class $ArtworkTableTable extends ArtworkTable
    with TableInfo<$ArtworkTableTable, Artwork> {
  @override
  final GeneratedDatabase attachedDatabase;
  final String? _alias;
  $ArtworkTableTable(this.attachedDatabase, [this._alias]);
  static const VerificationMeta _idMeta = const VerificationMeta('id');
  @override
  late final GeneratedColumn<String> id = GeneratedColumn<String>(
    'id',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _bookMeta = const VerificationMeta('book');
  @override
  late final GeneratedColumn<String> book = GeneratedColumn<String>(
    'book',
    aliasedName,
    true,
    type: DriftSqlType.string,
    requiredDuringInsert: false,
  );
  static const VerificationMeta _pageMeta = const VerificationMeta('page');
  @override
  late final GeneratedColumn<int> page = GeneratedColumn<int>(
    'page',
    aliasedName,
    true,
    type: DriftSqlType.int,
    requiredDuringInsert: false,
  );
  static const VerificationMeta _nameMeta = const VerificationMeta('name');
  @override
  late final GeneratedColumn<String> name = GeneratedColumn<String>(
    'name',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: false,
    defaultValue: const Constant(''),
  );
  static const VerificationMeta _finishedMeta = const VerificationMeta(
    'finished',
  );
  @override
  late final GeneratedColumn<bool> finished = GeneratedColumn<bool>(
    'finished',
    aliasedName,
    false,
    type: DriftSqlType.bool,
    requiredDuringInsert: false,
    defaultConstraints: GeneratedColumn.constraintIsAlways(
      'CHECK ("finished" IN (0, 1))',
    ),
    defaultValue: const Constant(false),
  );
  static const VerificationMeta _heartMeta = const VerificationMeta('heart');
  @override
  late final GeneratedColumn<bool> heart = GeneratedColumn<bool>(
    'heart',
    aliasedName,
    false,
    type: DriftSqlType.bool,
    requiredDuringInsert: false,
    defaultConstraints: GeneratedColumn.constraintIsAlways(
      'CHECK ("heart" IN (0, 1))',
    ),
    defaultValue: const Constant(false),
  );
  static const VerificationMeta _changedAtMeta = const VerificationMeta(
    'changedAt',
  );
  @override
  late final GeneratedColumn<DateTime> changedAt = GeneratedColumn<DateTime>(
    'changed_at',
    aliasedName,
    false,
    type: DriftSqlType.dateTime,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _deletedAtMeta = const VerificationMeta(
    'deletedAt',
  );
  @override
  late final GeneratedColumn<DateTime> deletedAt = GeneratedColumn<DateTime>(
    'deleted_at',
    aliasedName,
    true,
    type: DriftSqlType.dateTime,
    requiredDuringInsert: false,
  );
  static const VerificationMeta _versionMeta = const VerificationMeta(
    'version',
  );
  @override
  late final GeneratedColumn<int> version = GeneratedColumn<int>(
    'version',
    aliasedName,
    false,
    type: DriftSqlType.int,
    requiredDuringInsert: false,
    defaultValue: const Constant(0),
  );
  static const VerificationMeta _sentMeta = const VerificationMeta('sent');
  @override
  late final GeneratedColumn<bool> sent = GeneratedColumn<bool>(
    'sent',
    aliasedName,
    false,
    type: DriftSqlType.bool,
    requiredDuringInsert: false,
    defaultConstraints: GeneratedColumn.constraintIsAlways(
      'CHECK ("sent" IN (0, 1))',
    ),
    defaultValue: const Constant(false),
  );
  @override
  List<GeneratedColumn> get $columns => [
    id,
    book,
    page,
    name,
    finished,
    heart,
    changedAt,
    deletedAt,
    version,
    sent,
  ];
  @override
  String get aliasedName => _alias ?? actualTableName;
  @override
  String get actualTableName => $name;
  static const String $name = 'artworks';
  @override
  VerificationContext validateIntegrity(
    Insertable<Artwork> instance, {
    bool isInserting = false,
  }) {
    final context = VerificationContext();
    final data = instance.toColumns(true);
    if (data.containsKey('id')) {
      context.handle(_idMeta, id.isAcceptableOrUnknown(data['id']!, _idMeta));
    } else if (isInserting) {
      context.missing(_idMeta);
    }
    if (data.containsKey('book')) {
      context.handle(
        _bookMeta,
        book.isAcceptableOrUnknown(data['book']!, _bookMeta),
      );
    }
    if (data.containsKey('page')) {
      context.handle(
        _pageMeta,
        page.isAcceptableOrUnknown(data['page']!, _pageMeta),
      );
    }
    if (data.containsKey('name')) {
      context.handle(
        _nameMeta,
        name.isAcceptableOrUnknown(data['name']!, _nameMeta),
      );
    }
    if (data.containsKey('finished')) {
      context.handle(
        _finishedMeta,
        finished.isAcceptableOrUnknown(data['finished']!, _finishedMeta),
      );
    }
    if (data.containsKey('heart')) {
      context.handle(
        _heartMeta,
        heart.isAcceptableOrUnknown(data['heart']!, _heartMeta),
      );
    }
    if (data.containsKey('changed_at')) {
      context.handle(
        _changedAtMeta,
        changedAt.isAcceptableOrUnknown(data['changed_at']!, _changedAtMeta),
      );
    } else if (isInserting) {
      context.missing(_changedAtMeta);
    }
    if (data.containsKey('deleted_at')) {
      context.handle(
        _deletedAtMeta,
        deletedAt.isAcceptableOrUnknown(data['deleted_at']!, _deletedAtMeta),
      );
    }
    if (data.containsKey('version')) {
      context.handle(
        _versionMeta,
        version.isAcceptableOrUnknown(data['version']!, _versionMeta),
      );
    }
    if (data.containsKey('sent')) {
      context.handle(
        _sentMeta,
        sent.isAcceptableOrUnknown(data['sent']!, _sentMeta),
      );
    }
    return context;
  }

  @override
  Set<GeneratedColumn> get $primaryKey => {id};
  @override
  Artwork map(Map<String, dynamic> data, {String? tablePrefix}) {
    final effectivePrefix = tablePrefix != null ? '$tablePrefix.' : '';
    return Artwork(
      id: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}id'],
      )!,
      book: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}book'],
      ),
      page: attachedDatabase.typeMapping.read(
        DriftSqlType.int,
        data['${effectivePrefix}page'],
      ),
      name: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}name'],
      )!,
      finished: attachedDatabase.typeMapping.read(
        DriftSqlType.bool,
        data['${effectivePrefix}finished'],
      )!,
      heart: attachedDatabase.typeMapping.read(
        DriftSqlType.bool,
        data['${effectivePrefix}heart'],
      )!,
      changedAt: attachedDatabase.typeMapping.read(
        DriftSqlType.dateTime,
        data['${effectivePrefix}changed_at'],
      )!,
      deletedAt: attachedDatabase.typeMapping.read(
        DriftSqlType.dateTime,
        data['${effectivePrefix}deleted_at'],
      ),
      version: attachedDatabase.typeMapping.read(
        DriftSqlType.int,
        data['${effectivePrefix}version'],
      )!,
      sent: attachedDatabase.typeMapping.read(
        DriftSqlType.bool,
        data['${effectivePrefix}sent'],
      )!,
    );
  }

  @override
  $ArtworkTableTable createAlias(String alias) {
    return $ArtworkTableTable(attachedDatabase, alias);
  }
}

class Artwork extends DataClass implements Insertable<Artwork> {
  final String id;

  /// The page that was coloured. Without a book it is a free drawing.
  final String? book;
  final int? page;
  final String name;
  final bool finished;
  final bool heart;
  final DateTime changedAt;
  final DateTime? deletedAt;

  /// For an account: which version of the server this one goes on from, and whether the server has what is here.
  final int version;
  final bool sent;
  const Artwork({
    required this.id,
    this.book,
    this.page,
    required this.name,
    required this.finished,
    required this.heart,
    required this.changedAt,
    this.deletedAt,
    required this.version,
    required this.sent,
  });
  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    map['id'] = Variable<String>(id);
    if (!nullToAbsent || book != null) {
      map['book'] = Variable<String>(book);
    }
    if (!nullToAbsent || page != null) {
      map['page'] = Variable<int>(page);
    }
    map['name'] = Variable<String>(name);
    map['finished'] = Variable<bool>(finished);
    map['heart'] = Variable<bool>(heart);
    map['changed_at'] = Variable<DateTime>(changedAt);
    if (!nullToAbsent || deletedAt != null) {
      map['deleted_at'] = Variable<DateTime>(deletedAt);
    }
    map['version'] = Variable<int>(version);
    map['sent'] = Variable<bool>(sent);
    return map;
  }

  ArtworkTableCompanion toCompanion(bool nullToAbsent) {
    return ArtworkTableCompanion(
      id: Value(id),
      book: book == null && nullToAbsent ? const Value.absent() : Value(book),
      page: page == null && nullToAbsent ? const Value.absent() : Value(page),
      name: Value(name),
      finished: Value(finished),
      heart: Value(heart),
      changedAt: Value(changedAt),
      deletedAt: deletedAt == null && nullToAbsent
          ? const Value.absent()
          : Value(deletedAt),
      version: Value(version),
      sent: Value(sent),
    );
  }

  factory Artwork.fromJson(
    Map<String, dynamic> json, {
    ValueSerializer? serializer,
  }) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return Artwork(
      id: serializer.fromJson<String>(json['id']),
      book: serializer.fromJson<String?>(json['book']),
      page: serializer.fromJson<int?>(json['page']),
      name: serializer.fromJson<String>(json['name']),
      finished: serializer.fromJson<bool>(json['finished']),
      heart: serializer.fromJson<bool>(json['heart']),
      changedAt: serializer.fromJson<DateTime>(json['changedAt']),
      deletedAt: serializer.fromJson<DateTime?>(json['deletedAt']),
      version: serializer.fromJson<int>(json['version']),
      sent: serializer.fromJson<bool>(json['sent']),
    );
  }
  @override
  Map<String, dynamic> toJson({ValueSerializer? serializer}) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return <String, dynamic>{
      'id': serializer.toJson<String>(id),
      'book': serializer.toJson<String?>(book),
      'page': serializer.toJson<int?>(page),
      'name': serializer.toJson<String>(name),
      'finished': serializer.toJson<bool>(finished),
      'heart': serializer.toJson<bool>(heart),
      'changedAt': serializer.toJson<DateTime>(changedAt),
      'deletedAt': serializer.toJson<DateTime?>(deletedAt),
      'version': serializer.toJson<int>(version),
      'sent': serializer.toJson<bool>(sent),
    };
  }

  Artwork copyWith({
    String? id,
    Value<String?> book = const Value.absent(),
    Value<int?> page = const Value.absent(),
    String? name,
    bool? finished,
    bool? heart,
    DateTime? changedAt,
    Value<DateTime?> deletedAt = const Value.absent(),
    int? version,
    bool? sent,
  }) => Artwork(
    id: id ?? this.id,
    book: book.present ? book.value : this.book,
    page: page.present ? page.value : this.page,
    name: name ?? this.name,
    finished: finished ?? this.finished,
    heart: heart ?? this.heart,
    changedAt: changedAt ?? this.changedAt,
    deletedAt: deletedAt.present ? deletedAt.value : this.deletedAt,
    version: version ?? this.version,
    sent: sent ?? this.sent,
  );
  Artwork copyWithCompanion(ArtworkTableCompanion data) {
    return Artwork(
      id: data.id.present ? data.id.value : this.id,
      book: data.book.present ? data.book.value : this.book,
      page: data.page.present ? data.page.value : this.page,
      name: data.name.present ? data.name.value : this.name,
      finished: data.finished.present ? data.finished.value : this.finished,
      heart: data.heart.present ? data.heart.value : this.heart,
      changedAt: data.changedAt.present ? data.changedAt.value : this.changedAt,
      deletedAt: data.deletedAt.present ? data.deletedAt.value : this.deletedAt,
      version: data.version.present ? data.version.value : this.version,
      sent: data.sent.present ? data.sent.value : this.sent,
    );
  }

  @override
  String toString() {
    return (StringBuffer('Artwork(')
          ..write('id: $id, ')
          ..write('book: $book, ')
          ..write('page: $page, ')
          ..write('name: $name, ')
          ..write('finished: $finished, ')
          ..write('heart: $heart, ')
          ..write('changedAt: $changedAt, ')
          ..write('deletedAt: $deletedAt, ')
          ..write('version: $version, ')
          ..write('sent: $sent')
          ..write(')'))
        .toString();
  }

  @override
  int get hashCode => Object.hash(
    id,
    book,
    page,
    name,
    finished,
    heart,
    changedAt,
    deletedAt,
    version,
    sent,
  );
  @override
  bool operator ==(Object other) =>
      identical(this, other) ||
      (other is Artwork &&
          other.id == this.id &&
          other.book == this.book &&
          other.page == this.page &&
          other.name == this.name &&
          other.finished == this.finished &&
          other.heart == this.heart &&
          other.changedAt == this.changedAt &&
          other.deletedAt == this.deletedAt &&
          other.version == this.version &&
          other.sent == this.sent);
}

class ArtworkTableCompanion extends UpdateCompanion<Artwork> {
  final Value<String> id;
  final Value<String?> book;
  final Value<int?> page;
  final Value<String> name;
  final Value<bool> finished;
  final Value<bool> heart;
  final Value<DateTime> changedAt;
  final Value<DateTime?> deletedAt;
  final Value<int> version;
  final Value<bool> sent;
  final Value<int> rowid;
  const ArtworkTableCompanion({
    this.id = const Value.absent(),
    this.book = const Value.absent(),
    this.page = const Value.absent(),
    this.name = const Value.absent(),
    this.finished = const Value.absent(),
    this.heart = const Value.absent(),
    this.changedAt = const Value.absent(),
    this.deletedAt = const Value.absent(),
    this.version = const Value.absent(),
    this.sent = const Value.absent(),
    this.rowid = const Value.absent(),
  });
  ArtworkTableCompanion.insert({
    required String id,
    this.book = const Value.absent(),
    this.page = const Value.absent(),
    this.name = const Value.absent(),
    this.finished = const Value.absent(),
    this.heart = const Value.absent(),
    required DateTime changedAt,
    this.deletedAt = const Value.absent(),
    this.version = const Value.absent(),
    this.sent = const Value.absent(),
    this.rowid = const Value.absent(),
  }) : id = Value(id),
       changedAt = Value(changedAt);
  static Insertable<Artwork> custom({
    Expression<String>? id,
    Expression<String>? book,
    Expression<int>? page,
    Expression<String>? name,
    Expression<bool>? finished,
    Expression<bool>? heart,
    Expression<DateTime>? changedAt,
    Expression<DateTime>? deletedAt,
    Expression<int>? version,
    Expression<bool>? sent,
    Expression<int>? rowid,
  }) {
    return RawValuesInsertable({
      if (id != null) 'id': id,
      if (book != null) 'book': book,
      if (page != null) 'page': page,
      if (name != null) 'name': name,
      if (finished != null) 'finished': finished,
      if (heart != null) 'heart': heart,
      if (changedAt != null) 'changed_at': changedAt,
      if (deletedAt != null) 'deleted_at': deletedAt,
      if (version != null) 'version': version,
      if (sent != null) 'sent': sent,
      if (rowid != null) 'rowid': rowid,
    });
  }

  ArtworkTableCompanion copyWith({
    Value<String>? id,
    Value<String?>? book,
    Value<int?>? page,
    Value<String>? name,
    Value<bool>? finished,
    Value<bool>? heart,
    Value<DateTime>? changedAt,
    Value<DateTime?>? deletedAt,
    Value<int>? version,
    Value<bool>? sent,
    Value<int>? rowid,
  }) {
    return ArtworkTableCompanion(
      id: id ?? this.id,
      book: book ?? this.book,
      page: page ?? this.page,
      name: name ?? this.name,
      finished: finished ?? this.finished,
      heart: heart ?? this.heart,
      changedAt: changedAt ?? this.changedAt,
      deletedAt: deletedAt ?? this.deletedAt,
      version: version ?? this.version,
      sent: sent ?? this.sent,
      rowid: rowid ?? this.rowid,
    );
  }

  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    if (id.present) {
      map['id'] = Variable<String>(id.value);
    }
    if (book.present) {
      map['book'] = Variable<String>(book.value);
    }
    if (page.present) {
      map['page'] = Variable<int>(page.value);
    }
    if (name.present) {
      map['name'] = Variable<String>(name.value);
    }
    if (finished.present) {
      map['finished'] = Variable<bool>(finished.value);
    }
    if (heart.present) {
      map['heart'] = Variable<bool>(heart.value);
    }
    if (changedAt.present) {
      map['changed_at'] = Variable<DateTime>(changedAt.value);
    }
    if (deletedAt.present) {
      map['deleted_at'] = Variable<DateTime>(deletedAt.value);
    }
    if (version.present) {
      map['version'] = Variable<int>(version.value);
    }
    if (sent.present) {
      map['sent'] = Variable<bool>(sent.value);
    }
    if (rowid.present) {
      map['rowid'] = Variable<int>(rowid.value);
    }
    return map;
  }

  @override
  String toString() {
    return (StringBuffer('ArtworkTableCompanion(')
          ..write('id: $id, ')
          ..write('book: $book, ')
          ..write('page: $page, ')
          ..write('name: $name, ')
          ..write('finished: $finished, ')
          ..write('heart: $heart, ')
          ..write('changedAt: $changedAt, ')
          ..write('deletedAt: $deletedAt, ')
          ..write('version: $version, ')
          ..write('sent: $sent, ')
          ..write('rowid: $rowid')
          ..write(')'))
        .toString();
  }
}

class $GameResultsTable extends GameResults
    with TableInfo<$GameResultsTable, GameResult> {
  @override
  final GeneratedDatabase attachedDatabase;
  final String? _alias;
  $GameResultsTable(this.attachedDatabase, [this._alias]);
  static const VerificationMeta _idMeta = const VerificationMeta('id');
  @override
  late final GeneratedColumn<String> id = GeneratedColumn<String>(
    'id',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _starsMeta = const VerificationMeta('stars');
  @override
  late final GeneratedColumn<int> stars = GeneratedColumn<int>(
    'stars',
    aliasedName,
    false,
    type: DriftSqlType.int,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _firstAtMeta = const VerificationMeta(
    'firstAt',
  );
  @override
  late final GeneratedColumn<DateTime> firstAt = GeneratedColumn<DateTime>(
    'first_at',
    aliasedName,
    false,
    type: DriftSqlType.dateTime,
    requiredDuringInsert: true,
  );
  @override
  List<GeneratedColumn> get $columns => [id, stars, firstAt];
  @override
  String get aliasedName => _alias ?? actualTableName;
  @override
  String get actualTableName => $name;
  static const String $name = 'game_results';
  @override
  VerificationContext validateIntegrity(
    Insertable<GameResult> instance, {
    bool isInserting = false,
  }) {
    final context = VerificationContext();
    final data = instance.toColumns(true);
    if (data.containsKey('id')) {
      context.handle(_idMeta, id.isAcceptableOrUnknown(data['id']!, _idMeta));
    } else if (isInserting) {
      context.missing(_idMeta);
    }
    if (data.containsKey('stars')) {
      context.handle(
        _starsMeta,
        stars.isAcceptableOrUnknown(data['stars']!, _starsMeta),
      );
    } else if (isInserting) {
      context.missing(_starsMeta);
    }
    if (data.containsKey('first_at')) {
      context.handle(
        _firstAtMeta,
        firstAt.isAcceptableOrUnknown(data['first_at']!, _firstAtMeta),
      );
    } else if (isInserting) {
      context.missing(_firstAtMeta);
    }
    return context;
  }

  @override
  Set<GeneratedColumn> get $primaryKey => {id};
  @override
  GameResult map(Map<String, dynamic> data, {String? tablePrefix}) {
    final effectivePrefix = tablePrefix != null ? '$tablePrefix.' : '';
    return GameResult(
      id: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}id'],
      )!,
      stars: attachedDatabase.typeMapping.read(
        DriftSqlType.int,
        data['${effectivePrefix}stars'],
      )!,
      firstAt: attachedDatabase.typeMapping.read(
        DriftSqlType.dateTime,
        data['${effectivePrefix}first_at'],
      )!,
    );
  }

  @override
  $GameResultsTable createAlias(String alias) {
    return $GameResultsTable(attachedDatabase, alias);
  }
}

class GameResult extends DataClass implements Insertable<GameResult> {
  final String id;
  final int stars;
  final DateTime firstAt;
  const GameResult({
    required this.id,
    required this.stars,
    required this.firstAt,
  });
  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    map['id'] = Variable<String>(id);
    map['stars'] = Variable<int>(stars);
    map['first_at'] = Variable<DateTime>(firstAt);
    return map;
  }

  GameResultsCompanion toCompanion(bool nullToAbsent) {
    return GameResultsCompanion(
      id: Value(id),
      stars: Value(stars),
      firstAt: Value(firstAt),
    );
  }

  factory GameResult.fromJson(
    Map<String, dynamic> json, {
    ValueSerializer? serializer,
  }) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return GameResult(
      id: serializer.fromJson<String>(json['id']),
      stars: serializer.fromJson<int>(json['stars']),
      firstAt: serializer.fromJson<DateTime>(json['firstAt']),
    );
  }
  @override
  Map<String, dynamic> toJson({ValueSerializer? serializer}) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return <String, dynamic>{
      'id': serializer.toJson<String>(id),
      'stars': serializer.toJson<int>(stars),
      'firstAt': serializer.toJson<DateTime>(firstAt),
    };
  }

  GameResult copyWith({String? id, int? stars, DateTime? firstAt}) =>
      GameResult(
        id: id ?? this.id,
        stars: stars ?? this.stars,
        firstAt: firstAt ?? this.firstAt,
      );
  GameResult copyWithCompanion(GameResultsCompanion data) {
    return GameResult(
      id: data.id.present ? data.id.value : this.id,
      stars: data.stars.present ? data.stars.value : this.stars,
      firstAt: data.firstAt.present ? data.firstAt.value : this.firstAt,
    );
  }

  @override
  String toString() {
    return (StringBuffer('GameResult(')
          ..write('id: $id, ')
          ..write('stars: $stars, ')
          ..write('firstAt: $firstAt')
          ..write(')'))
        .toString();
  }

  @override
  int get hashCode => Object.hash(id, stars, firstAt);
  @override
  bool operator ==(Object other) =>
      identical(this, other) ||
      (other is GameResult &&
          other.id == this.id &&
          other.stars == this.stars &&
          other.firstAt == this.firstAt);
}

class GameResultsCompanion extends UpdateCompanion<GameResult> {
  final Value<String> id;
  final Value<int> stars;
  final Value<DateTime> firstAt;
  final Value<int> rowid;
  const GameResultsCompanion({
    this.id = const Value.absent(),
    this.stars = const Value.absent(),
    this.firstAt = const Value.absent(),
    this.rowid = const Value.absent(),
  });
  GameResultsCompanion.insert({
    required String id,
    required int stars,
    required DateTime firstAt,
    this.rowid = const Value.absent(),
  }) : id = Value(id),
       stars = Value(stars),
       firstAt = Value(firstAt);
  static Insertable<GameResult> custom({
    Expression<String>? id,
    Expression<int>? stars,
    Expression<DateTime>? firstAt,
    Expression<int>? rowid,
  }) {
    return RawValuesInsertable({
      if (id != null) 'id': id,
      if (stars != null) 'stars': stars,
      if (firstAt != null) 'first_at': firstAt,
      if (rowid != null) 'rowid': rowid,
    });
  }

  GameResultsCompanion copyWith({
    Value<String>? id,
    Value<int>? stars,
    Value<DateTime>? firstAt,
    Value<int>? rowid,
  }) {
    return GameResultsCompanion(
      id: id ?? this.id,
      stars: stars ?? this.stars,
      firstAt: firstAt ?? this.firstAt,
      rowid: rowid ?? this.rowid,
    );
  }

  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    if (id.present) {
      map['id'] = Variable<String>(id.value);
    }
    if (stars.present) {
      map['stars'] = Variable<int>(stars.value);
    }
    if (firstAt.present) {
      map['first_at'] = Variable<DateTime>(firstAt.value);
    }
    if (rowid.present) {
      map['rowid'] = Variable<int>(rowid.value);
    }
    return map;
  }

  @override
  String toString() {
    return (StringBuffer('GameResultsCompanion(')
          ..write('id: $id, ')
          ..write('stars: $stars, ')
          ..write('firstAt: $firstAt, ')
          ..write('rowid: $rowid')
          ..write(')'))
        .toString();
  }
}

class $EarnedBadgesTable extends EarnedBadges
    with TableInfo<$EarnedBadgesTable, EarnedBadge> {
  @override
  final GeneratedDatabase attachedDatabase;
  final String? _alias;
  $EarnedBadgesTable(this.attachedDatabase, [this._alias]);
  static const VerificationMeta _idMeta = const VerificationMeta('id');
  @override
  late final GeneratedColumn<String> id = GeneratedColumn<String>(
    'id',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _atMeta = const VerificationMeta('at');
  @override
  late final GeneratedColumn<DateTime> at = GeneratedColumn<DateTime>(
    'at',
    aliasedName,
    false,
    type: DriftSqlType.dateTime,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _seenMeta = const VerificationMeta('seen');
  @override
  late final GeneratedColumn<bool> seen = GeneratedColumn<bool>(
    'seen',
    aliasedName,
    false,
    type: DriftSqlType.bool,
    requiredDuringInsert: false,
    defaultConstraints: GeneratedColumn.constraintIsAlways(
      'CHECK ("seen" IN (0, 1))',
    ),
    defaultValue: const Constant(false),
  );
  @override
  List<GeneratedColumn> get $columns => [id, at, seen];
  @override
  String get aliasedName => _alias ?? actualTableName;
  @override
  String get actualTableName => $name;
  static const String $name = 'earned_badges';
  @override
  VerificationContext validateIntegrity(
    Insertable<EarnedBadge> instance, {
    bool isInserting = false,
  }) {
    final context = VerificationContext();
    final data = instance.toColumns(true);
    if (data.containsKey('id')) {
      context.handle(_idMeta, id.isAcceptableOrUnknown(data['id']!, _idMeta));
    } else if (isInserting) {
      context.missing(_idMeta);
    }
    if (data.containsKey('at')) {
      context.handle(_atMeta, at.isAcceptableOrUnknown(data['at']!, _atMeta));
    } else if (isInserting) {
      context.missing(_atMeta);
    }
    if (data.containsKey('seen')) {
      context.handle(
        _seenMeta,
        seen.isAcceptableOrUnknown(data['seen']!, _seenMeta),
      );
    }
    return context;
  }

  @override
  Set<GeneratedColumn> get $primaryKey => {id};
  @override
  EarnedBadge map(Map<String, dynamic> data, {String? tablePrefix}) {
    final effectivePrefix = tablePrefix != null ? '$tablePrefix.' : '';
    return EarnedBadge(
      id: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}id'],
      )!,
      at: attachedDatabase.typeMapping.read(
        DriftSqlType.dateTime,
        data['${effectivePrefix}at'],
      )!,
      seen: attachedDatabase.typeMapping.read(
        DriftSqlType.bool,
        data['${effectivePrefix}seen'],
      )!,
    );
  }

  @override
  $EarnedBadgesTable createAlias(String alias) {
    return $EarnedBadgesTable(attachedDatabase, alias);
  }
}

class EarnedBadge extends DataClass implements Insertable<EarnedBadge> {
  final String id;
  final DateTime at;

  /// The child has been on the screen that shows it.
  final bool seen;
  const EarnedBadge({required this.id, required this.at, required this.seen});
  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    map['id'] = Variable<String>(id);
    map['at'] = Variable<DateTime>(at);
    map['seen'] = Variable<bool>(seen);
    return map;
  }

  EarnedBadgesCompanion toCompanion(bool nullToAbsent) {
    return EarnedBadgesCompanion(
      id: Value(id),
      at: Value(at),
      seen: Value(seen),
    );
  }

  factory EarnedBadge.fromJson(
    Map<String, dynamic> json, {
    ValueSerializer? serializer,
  }) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return EarnedBadge(
      id: serializer.fromJson<String>(json['id']),
      at: serializer.fromJson<DateTime>(json['at']),
      seen: serializer.fromJson<bool>(json['seen']),
    );
  }
  @override
  Map<String, dynamic> toJson({ValueSerializer? serializer}) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return <String, dynamic>{
      'id': serializer.toJson<String>(id),
      'at': serializer.toJson<DateTime>(at),
      'seen': serializer.toJson<bool>(seen),
    };
  }

  EarnedBadge copyWith({String? id, DateTime? at, bool? seen}) => EarnedBadge(
    id: id ?? this.id,
    at: at ?? this.at,
    seen: seen ?? this.seen,
  );
  EarnedBadge copyWithCompanion(EarnedBadgesCompanion data) {
    return EarnedBadge(
      id: data.id.present ? data.id.value : this.id,
      at: data.at.present ? data.at.value : this.at,
      seen: data.seen.present ? data.seen.value : this.seen,
    );
  }

  @override
  String toString() {
    return (StringBuffer('EarnedBadge(')
          ..write('id: $id, ')
          ..write('at: $at, ')
          ..write('seen: $seen')
          ..write(')'))
        .toString();
  }

  @override
  int get hashCode => Object.hash(id, at, seen);
  @override
  bool operator ==(Object other) =>
      identical(this, other) ||
      (other is EarnedBadge &&
          other.id == this.id &&
          other.at == this.at &&
          other.seen == this.seen);
}

class EarnedBadgesCompanion extends UpdateCompanion<EarnedBadge> {
  final Value<String> id;
  final Value<DateTime> at;
  final Value<bool> seen;
  final Value<int> rowid;
  const EarnedBadgesCompanion({
    this.id = const Value.absent(),
    this.at = const Value.absent(),
    this.seen = const Value.absent(),
    this.rowid = const Value.absent(),
  });
  EarnedBadgesCompanion.insert({
    required String id,
    required DateTime at,
    this.seen = const Value.absent(),
    this.rowid = const Value.absent(),
  }) : id = Value(id),
       at = Value(at);
  static Insertable<EarnedBadge> custom({
    Expression<String>? id,
    Expression<DateTime>? at,
    Expression<bool>? seen,
    Expression<int>? rowid,
  }) {
    return RawValuesInsertable({
      if (id != null) 'id': id,
      if (at != null) 'at': at,
      if (seen != null) 'seen': seen,
      if (rowid != null) 'rowid': rowid,
    });
  }

  EarnedBadgesCompanion copyWith({
    Value<String>? id,
    Value<DateTime>? at,
    Value<bool>? seen,
    Value<int>? rowid,
  }) {
    return EarnedBadgesCompanion(
      id: id ?? this.id,
      at: at ?? this.at,
      seen: seen ?? this.seen,
      rowid: rowid ?? this.rowid,
    );
  }

  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    if (id.present) {
      map['id'] = Variable<String>(id.value);
    }
    if (at.present) {
      map['at'] = Variable<DateTime>(at.value);
    }
    if (seen.present) {
      map['seen'] = Variable<bool>(seen.value);
    }
    if (rowid.present) {
      map['rowid'] = Variable<int>(rowid.value);
    }
    return map;
  }

  @override
  String toString() {
    return (StringBuffer('EarnedBadgesCompanion(')
          ..write('id: $id, ')
          ..write('at: $at, ')
          ..write('seen: $seen, ')
          ..write('rowid: $rowid')
          ..write(')'))
        .toString();
  }
}

class $DownloadTableTable extends DownloadTable
    with TableInfo<$DownloadTableTable, DownloadRow> {
  @override
  final GeneratedDatabase attachedDatabase;
  final String? _alias;
  $DownloadTableTable(this.attachedDatabase, [this._alias]);
  static const VerificationMeta _idMeta = const VerificationMeta('id');
  @override
  late final GeneratedColumn<String> id = GeneratedColumn<String>(
    'id',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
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
  static const VerificationMeta _nameMeta = const VerificationMeta('name');
  @override
  late final GeneratedColumn<String> name = GeneratedColumn<String>(
    'name',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _coverMeta = const VerificationMeta('cover');
  @override
  late final GeneratedColumn<String> cover = GeneratedColumn<String>(
    'cover',
    aliasedName,
    false,
    type: DriftSqlType.string,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _bytesMeta = const VerificationMeta('bytes');
  @override
  late final GeneratedColumn<int> bytes = GeneratedColumn<int>(
    'bytes',
    aliasedName,
    false,
    type: DriftSqlType.int,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _askedAtMeta = const VerificationMeta(
    'askedAt',
  );
  @override
  late final GeneratedColumn<DateTime> askedAt = GeneratedColumn<DateTime>(
    'asked_at',
    aliasedName,
    false,
    type: DriftSqlType.dateTime,
    requiredDuringInsert: true,
  );
  static const VerificationMeta _readyAtMeta = const VerificationMeta(
    'readyAt',
  );
  @override
  late final GeneratedColumn<DateTime> readyAt = GeneratedColumn<DateTime>(
    'ready_at',
    aliasedName,
    true,
    type: DriftSqlType.dateTime,
    requiredDuringInsert: false,
  );
  @override
  List<GeneratedColumn> get $columns => [
    id,
    kind,
    name,
    cover,
    bytes,
    askedAt,
    readyAt,
  ];
  @override
  String get aliasedName => _alias ?? actualTableName;
  @override
  String get actualTableName => $name;
  static const String $name = 'downloads';
  @override
  VerificationContext validateIntegrity(
    Insertable<DownloadRow> instance, {
    bool isInserting = false,
  }) {
    final context = VerificationContext();
    final data = instance.toColumns(true);
    if (data.containsKey('id')) {
      context.handle(_idMeta, id.isAcceptableOrUnknown(data['id']!, _idMeta));
    } else if (isInserting) {
      context.missing(_idMeta);
    }
    if (data.containsKey('kind')) {
      context.handle(
        _kindMeta,
        kind.isAcceptableOrUnknown(data['kind']!, _kindMeta),
      );
    } else if (isInserting) {
      context.missing(_kindMeta);
    }
    if (data.containsKey('name')) {
      context.handle(
        _nameMeta,
        name.isAcceptableOrUnknown(data['name']!, _nameMeta),
      );
    } else if (isInserting) {
      context.missing(_nameMeta);
    }
    if (data.containsKey('cover')) {
      context.handle(
        _coverMeta,
        cover.isAcceptableOrUnknown(data['cover']!, _coverMeta),
      );
    } else if (isInserting) {
      context.missing(_coverMeta);
    }
    if (data.containsKey('bytes')) {
      context.handle(
        _bytesMeta,
        bytes.isAcceptableOrUnknown(data['bytes']!, _bytesMeta),
      );
    } else if (isInserting) {
      context.missing(_bytesMeta);
    }
    if (data.containsKey('asked_at')) {
      context.handle(
        _askedAtMeta,
        askedAt.isAcceptableOrUnknown(data['asked_at']!, _askedAtMeta),
      );
    } else if (isInserting) {
      context.missing(_askedAtMeta);
    }
    if (data.containsKey('ready_at')) {
      context.handle(
        _readyAtMeta,
        readyAt.isAcceptableOrUnknown(data['ready_at']!, _readyAtMeta),
      );
    }
    return context;
  }

  @override
  Set<GeneratedColumn> get $primaryKey => {id};
  @override
  DownloadRow map(Map<String, dynamic> data, {String? tablePrefix}) {
    final effectivePrefix = tablePrefix != null ? '$tablePrefix.' : '';
    return DownloadRow(
      id: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}id'],
      )!,
      kind: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}kind'],
      )!,
      name: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}name'],
      )!,
      cover: attachedDatabase.typeMapping.read(
        DriftSqlType.string,
        data['${effectivePrefix}cover'],
      )!,
      bytes: attachedDatabase.typeMapping.read(
        DriftSqlType.int,
        data['${effectivePrefix}bytes'],
      )!,
      askedAt: attachedDatabase.typeMapping.read(
        DriftSqlType.dateTime,
        data['${effectivePrefix}asked_at'],
      )!,
      readyAt: attachedDatabase.typeMapping.read(
        DriftSqlType.dateTime,
        data['${effectivePrefix}ready_at'],
      ),
    );
  }

  @override
  $DownloadTableTable createAlias(String alias) {
    return $DownloadTableTable(attachedDatabase, alias);
  }
}

class DownloadRow extends DataClass implements Insertable<DownloadRow> {
  final String id;
  final String kind;
  final String name;
  final String cover;
  final int bytes;
  final DateTime askedAt;

  /// When it was all here the last time it was looked at. Null: something is missing.
  final DateTime? readyAt;
  const DownloadRow({
    required this.id,
    required this.kind,
    required this.name,
    required this.cover,
    required this.bytes,
    required this.askedAt,
    this.readyAt,
  });
  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    map['id'] = Variable<String>(id);
    map['kind'] = Variable<String>(kind);
    map['name'] = Variable<String>(name);
    map['cover'] = Variable<String>(cover);
    map['bytes'] = Variable<int>(bytes);
    map['asked_at'] = Variable<DateTime>(askedAt);
    if (!nullToAbsent || readyAt != null) {
      map['ready_at'] = Variable<DateTime>(readyAt);
    }
    return map;
  }

  DownloadTableCompanion toCompanion(bool nullToAbsent) {
    return DownloadTableCompanion(
      id: Value(id),
      kind: Value(kind),
      name: Value(name),
      cover: Value(cover),
      bytes: Value(bytes),
      askedAt: Value(askedAt),
      readyAt: readyAt == null && nullToAbsent
          ? const Value.absent()
          : Value(readyAt),
    );
  }

  factory DownloadRow.fromJson(
    Map<String, dynamic> json, {
    ValueSerializer? serializer,
  }) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return DownloadRow(
      id: serializer.fromJson<String>(json['id']),
      kind: serializer.fromJson<String>(json['kind']),
      name: serializer.fromJson<String>(json['name']),
      cover: serializer.fromJson<String>(json['cover']),
      bytes: serializer.fromJson<int>(json['bytes']),
      askedAt: serializer.fromJson<DateTime>(json['askedAt']),
      readyAt: serializer.fromJson<DateTime?>(json['readyAt']),
    );
  }
  @override
  Map<String, dynamic> toJson({ValueSerializer? serializer}) {
    serializer ??= driftRuntimeOptions.defaultSerializer;
    return <String, dynamic>{
      'id': serializer.toJson<String>(id),
      'kind': serializer.toJson<String>(kind),
      'name': serializer.toJson<String>(name),
      'cover': serializer.toJson<String>(cover),
      'bytes': serializer.toJson<int>(bytes),
      'askedAt': serializer.toJson<DateTime>(askedAt),
      'readyAt': serializer.toJson<DateTime?>(readyAt),
    };
  }

  DownloadRow copyWith({
    String? id,
    String? kind,
    String? name,
    String? cover,
    int? bytes,
    DateTime? askedAt,
    Value<DateTime?> readyAt = const Value.absent(),
  }) => DownloadRow(
    id: id ?? this.id,
    kind: kind ?? this.kind,
    name: name ?? this.name,
    cover: cover ?? this.cover,
    bytes: bytes ?? this.bytes,
    askedAt: askedAt ?? this.askedAt,
    readyAt: readyAt.present ? readyAt.value : this.readyAt,
  );
  DownloadRow copyWithCompanion(DownloadTableCompanion data) {
    return DownloadRow(
      id: data.id.present ? data.id.value : this.id,
      kind: data.kind.present ? data.kind.value : this.kind,
      name: data.name.present ? data.name.value : this.name,
      cover: data.cover.present ? data.cover.value : this.cover,
      bytes: data.bytes.present ? data.bytes.value : this.bytes,
      askedAt: data.askedAt.present ? data.askedAt.value : this.askedAt,
      readyAt: data.readyAt.present ? data.readyAt.value : this.readyAt,
    );
  }

  @override
  String toString() {
    return (StringBuffer('DownloadRow(')
          ..write('id: $id, ')
          ..write('kind: $kind, ')
          ..write('name: $name, ')
          ..write('cover: $cover, ')
          ..write('bytes: $bytes, ')
          ..write('askedAt: $askedAt, ')
          ..write('readyAt: $readyAt')
          ..write(')'))
        .toString();
  }

  @override
  int get hashCode =>
      Object.hash(id, kind, name, cover, bytes, askedAt, readyAt);
  @override
  bool operator ==(Object other) =>
      identical(this, other) ||
      (other is DownloadRow &&
          other.id == this.id &&
          other.kind == this.kind &&
          other.name == this.name &&
          other.cover == this.cover &&
          other.bytes == this.bytes &&
          other.askedAt == this.askedAt &&
          other.readyAt == this.readyAt);
}

class DownloadTableCompanion extends UpdateCompanion<DownloadRow> {
  final Value<String> id;
  final Value<String> kind;
  final Value<String> name;
  final Value<String> cover;
  final Value<int> bytes;
  final Value<DateTime> askedAt;
  final Value<DateTime?> readyAt;
  final Value<int> rowid;
  const DownloadTableCompanion({
    this.id = const Value.absent(),
    this.kind = const Value.absent(),
    this.name = const Value.absent(),
    this.cover = const Value.absent(),
    this.bytes = const Value.absent(),
    this.askedAt = const Value.absent(),
    this.readyAt = const Value.absent(),
    this.rowid = const Value.absent(),
  });
  DownloadTableCompanion.insert({
    required String id,
    required String kind,
    required String name,
    required String cover,
    required int bytes,
    required DateTime askedAt,
    this.readyAt = const Value.absent(),
    this.rowid = const Value.absent(),
  }) : id = Value(id),
       kind = Value(kind),
       name = Value(name),
       cover = Value(cover),
       bytes = Value(bytes),
       askedAt = Value(askedAt);
  static Insertable<DownloadRow> custom({
    Expression<String>? id,
    Expression<String>? kind,
    Expression<String>? name,
    Expression<String>? cover,
    Expression<int>? bytes,
    Expression<DateTime>? askedAt,
    Expression<DateTime>? readyAt,
    Expression<int>? rowid,
  }) {
    return RawValuesInsertable({
      if (id != null) 'id': id,
      if (kind != null) 'kind': kind,
      if (name != null) 'name': name,
      if (cover != null) 'cover': cover,
      if (bytes != null) 'bytes': bytes,
      if (askedAt != null) 'asked_at': askedAt,
      if (readyAt != null) 'ready_at': readyAt,
      if (rowid != null) 'rowid': rowid,
    });
  }

  DownloadTableCompanion copyWith({
    Value<String>? id,
    Value<String>? kind,
    Value<String>? name,
    Value<String>? cover,
    Value<int>? bytes,
    Value<DateTime>? askedAt,
    Value<DateTime?>? readyAt,
    Value<int>? rowid,
  }) {
    return DownloadTableCompanion(
      id: id ?? this.id,
      kind: kind ?? this.kind,
      name: name ?? this.name,
      cover: cover ?? this.cover,
      bytes: bytes ?? this.bytes,
      askedAt: askedAt ?? this.askedAt,
      readyAt: readyAt ?? this.readyAt,
      rowid: rowid ?? this.rowid,
    );
  }

  @override
  Map<String, Expression> toColumns(bool nullToAbsent) {
    final map = <String, Expression>{};
    if (id.present) {
      map['id'] = Variable<String>(id.value);
    }
    if (kind.present) {
      map['kind'] = Variable<String>(kind.value);
    }
    if (name.present) {
      map['name'] = Variable<String>(name.value);
    }
    if (cover.present) {
      map['cover'] = Variable<String>(cover.value);
    }
    if (bytes.present) {
      map['bytes'] = Variable<int>(bytes.value);
    }
    if (askedAt.present) {
      map['asked_at'] = Variable<DateTime>(askedAt.value);
    }
    if (readyAt.present) {
      map['ready_at'] = Variable<DateTime>(readyAt.value);
    }
    if (rowid.present) {
      map['rowid'] = Variable<int>(rowid.value);
    }
    return map;
  }

  @override
  String toString() {
    return (StringBuffer('DownloadTableCompanion(')
          ..write('id: $id, ')
          ..write('kind: $kind, ')
          ..write('name: $name, ')
          ..write('cover: $cover, ')
          ..write('bytes: $bytes, ')
          ..write('askedAt: $askedAt, ')
          ..write('readyAt: $readyAt, ')
          ..write('rowid: $rowid')
          ..write(')'))
        .toString();
  }
}

abstract class _$KidsDatabase extends GeneratedDatabase {
  _$KidsDatabase(QueryExecutor e) : super(e);
  $KidsDatabaseManager get managers => $KidsDatabaseManager(this);
  late final $SavedTable saved = $SavedTable(this);
  late final $MyBooksTable myBooks = $MyBooksTable(this);
  late final $SumsTable sums = $SumsTable(this);
  late final $ArtworkTableTable artworkTable = $ArtworkTableTable(this);
  late final $GameResultsTable gameResults = $GameResultsTable(this);
  late final $EarnedBadgesTable earnedBadges = $EarnedBadgesTable(this);
  late final $DownloadTableTable downloadTable = $DownloadTableTable(this);
  @override
  Iterable<TableInfo<Table, Object?>> get allTables =>
      allSchemaEntities.whereType<TableInfo<Table, Object?>>();
  @override
  List<DatabaseSchemaEntity> get allSchemaEntities => [
    saved,
    myBooks,
    sums,
    artworkTable,
    gameResults,
    earnedBadges,
    downloadTable,
  ];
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
typedef $$MyBooksTableCreateCompanionBuilder = MyBooksCompanion Function({
  required String id,
  required String kind,
  required String name,
  required String cover,
  Value<int> page,
  Value<int> furthest,
  Value<DateTime?> finishedAt,
  Value<DateTime?> readAt,
  Value<bool> heart,
  Value<DateTime?> heartAt,
  Value<int> rowid,
});
typedef $$MyBooksTableUpdateCompanionBuilder = MyBooksCompanion Function({
  Value<String> id,
  Value<String> kind,
  Value<String> name,
  Value<String> cover,
  Value<int> page,
  Value<int> furthest,
  Value<DateTime?> finishedAt,
  Value<DateTime?> readAt,
  Value<bool> heart,
  Value<DateTime?> heartAt,
  Value<int> rowid,
});

class $$MyBooksTableFilterComposer
    extends Composer<_$KidsDatabase, $MyBooksTable> {
  $$MyBooksTableFilterComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnFilters<String> get id => $composableBuilder(
    column: $table.id,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get kind => $composableBuilder(
    column: $table.kind,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get name => $composableBuilder(
    column: $table.name,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get cover => $composableBuilder(
    column: $table.cover,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<int> get page => $composableBuilder(
    column: $table.page,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<int> get furthest => $composableBuilder(
    column: $table.furthest,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<DateTime> get finishedAt => $composableBuilder(
    column: $table.finishedAt,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<DateTime> get readAt => $composableBuilder(
    column: $table.readAt,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<bool> get heart => $composableBuilder(
    column: $table.heart,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<DateTime> get heartAt => $composableBuilder(
    column: $table.heartAt,
    builder: (column) => ColumnFilters(column),
  );
}

class $$MyBooksTableOrderingComposer
    extends Composer<_$KidsDatabase, $MyBooksTable> {
  $$MyBooksTableOrderingComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnOrderings<String> get id => $composableBuilder(
    column: $table.id,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get kind => $composableBuilder(
    column: $table.kind,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get name => $composableBuilder(
    column: $table.name,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get cover => $composableBuilder(
    column: $table.cover,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<int> get page => $composableBuilder(
    column: $table.page,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<int> get furthest => $composableBuilder(
    column: $table.furthest,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<DateTime> get finishedAt => $composableBuilder(
    column: $table.finishedAt,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<DateTime> get readAt => $composableBuilder(
    column: $table.readAt,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<bool> get heart => $composableBuilder(
    column: $table.heart,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<DateTime> get heartAt => $composableBuilder(
    column: $table.heartAt,
    builder: (column) => ColumnOrderings(column),
  );
}

class $$MyBooksTableAnnotationComposer
    extends Composer<_$KidsDatabase, $MyBooksTable> {
  $$MyBooksTableAnnotationComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  GeneratedColumn<String> get id =>
      $composableBuilder(column: $table.id, builder: (column) => column);

  GeneratedColumn<String> get kind =>
      $composableBuilder(column: $table.kind, builder: (column) => column);

  GeneratedColumn<String> get name =>
      $composableBuilder(column: $table.name, builder: (column) => column);

  GeneratedColumn<String> get cover =>
      $composableBuilder(column: $table.cover, builder: (column) => column);

  GeneratedColumn<int> get page =>
      $composableBuilder(column: $table.page, builder: (column) => column);

  GeneratedColumn<int> get furthest =>
      $composableBuilder(column: $table.furthest, builder: (column) => column);

  GeneratedColumn<DateTime> get finishedAt => $composableBuilder(
    column: $table.finishedAt,
    builder: (column) => column,
  );

  GeneratedColumn<DateTime> get readAt =>
      $composableBuilder(column: $table.readAt, builder: (column) => column);

  GeneratedColumn<bool> get heart =>
      $composableBuilder(column: $table.heart, builder: (column) => column);

  GeneratedColumn<DateTime> get heartAt =>
      $composableBuilder(column: $table.heartAt, builder: (column) => column);
}

class $$MyBooksTableTableManager
    extends
        RootTableManager<
          _$KidsDatabase,
          $MyBooksTable,
          MyBook,
          $$MyBooksTableFilterComposer,
          $$MyBooksTableOrderingComposer,
          $$MyBooksTableAnnotationComposer,
          $$MyBooksTableCreateCompanionBuilder,
          $$MyBooksTableUpdateCompanionBuilder,
          (MyBook, BaseReferences<_$KidsDatabase, $MyBooksTable, MyBook>),
          MyBook,
          PrefetchHooks Function()
        > {
  $$MyBooksTableTableManager(_$KidsDatabase db, $MyBooksTable table)
    : super(
        TableManagerState(
          db: db,
          table: table,
          createFilteringComposer: () =>
              $$MyBooksTableFilterComposer($db: db, $table: table),
          createOrderingComposer: () =>
              $$MyBooksTableOrderingComposer($db: db, $table: table),
          createComputedFieldComposer: () =>
              $$MyBooksTableAnnotationComposer($db: db, $table: table),
          updateCompanionCallback:
              ({
                Value<String> id = const Value.absent(),
                Value<String> kind = const Value.absent(),
                Value<String> name = const Value.absent(),
                Value<String> cover = const Value.absent(),
                Value<int> page = const Value.absent(),
                Value<int> furthest = const Value.absent(),
                Value<DateTime?> finishedAt = const Value.absent(),
                Value<DateTime?> readAt = const Value.absent(),
                Value<bool> heart = const Value.absent(),
                Value<DateTime?> heartAt = const Value.absent(),
                Value<int> rowid = const Value.absent(),
              }) => MyBooksCompanion(
                id: id,
                kind: kind,
                name: name,
                cover: cover,
                page: page,
                furthest: furthest,
                finishedAt: finishedAt,
                readAt: readAt,
                heart: heart,
                heartAt: heartAt,
                rowid: rowid,
              ),
          createCompanionCallback:
              ({
                required String id,
                required String kind,
                required String name,
                required String cover,
                Value<int> page = const Value.absent(),
                Value<int> furthest = const Value.absent(),
                Value<DateTime?> finishedAt = const Value.absent(),
                Value<DateTime?> readAt = const Value.absent(),
                Value<bool> heart = const Value.absent(),
                Value<DateTime?> heartAt = const Value.absent(),
                Value<int> rowid = const Value.absent(),
              }) => MyBooksCompanion.insert(
                id: id,
                kind: kind,
                name: name,
                cover: cover,
                page: page,
                furthest: furthest,
                finishedAt: finishedAt,
                readAt: readAt,
                heart: heart,
                heartAt: heartAt,
                rowid: rowid,
              ),
          withReferenceMapper: (p0) => p0
              .map(
                (e) => (
                  e.readTable<$MyBooksTable, MyBook>(table),
                  BaseReferences<_$KidsDatabase, $MyBooksTable, MyBook>(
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

typedef $$MyBooksTableProcessedTableManager =
    ProcessedTableManager<
      _$KidsDatabase,
      $MyBooksTable,
      MyBook,
      $$MyBooksTableFilterComposer,
      $$MyBooksTableOrderingComposer,
      $$MyBooksTableAnnotationComposer,
      $$MyBooksTableCreateCompanionBuilder,
      $$MyBooksTableUpdateCompanionBuilder,
      (MyBook, BaseReferences<_$KidsDatabase, $MyBooksTable, MyBook>),
      MyBook,
      PrefetchHooks Function()
    >;
typedef $$SumsTableCreateCompanionBuilder = SumsCompanion Function({
  required String measure,
  required String book,
  required int count,
  Value<int> rowid,
});
typedef $$SumsTableUpdateCompanionBuilder = SumsCompanion Function({
  Value<String> measure,
  Value<String> book,
  Value<int> count,
  Value<int> rowid,
});

class $$SumsTableFilterComposer extends Composer<_$KidsDatabase, $SumsTable> {
  $$SumsTableFilterComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnFilters<String> get measure => $composableBuilder(
    column: $table.measure,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get book => $composableBuilder(
    column: $table.book,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<int> get count => $composableBuilder(
    column: $table.count,
    builder: (column) => ColumnFilters(column),
  );
}

class $$SumsTableOrderingComposer extends Composer<_$KidsDatabase, $SumsTable> {
  $$SumsTableOrderingComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnOrderings<String> get measure => $composableBuilder(
    column: $table.measure,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get book => $composableBuilder(
    column: $table.book,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<int> get count => $composableBuilder(
    column: $table.count,
    builder: (column) => ColumnOrderings(column),
  );
}

class $$SumsTableAnnotationComposer
    extends Composer<_$KidsDatabase, $SumsTable> {
  $$SumsTableAnnotationComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  GeneratedColumn<String> get measure =>
      $composableBuilder(column: $table.measure, builder: (column) => column);

  GeneratedColumn<String> get book =>
      $composableBuilder(column: $table.book, builder: (column) => column);

  GeneratedColumn<int> get count =>
      $composableBuilder(column: $table.count, builder: (column) => column);
}

class $$SumsTableTableManager
    extends
        RootTableManager<
          _$KidsDatabase,
          $SumsTable,
          Sum,
          $$SumsTableFilterComposer,
          $$SumsTableOrderingComposer,
          $$SumsTableAnnotationComposer,
          $$SumsTableCreateCompanionBuilder,
          $$SumsTableUpdateCompanionBuilder,
          (Sum, BaseReferences<_$KidsDatabase, $SumsTable, Sum>),
          Sum,
          PrefetchHooks Function()
        > {
  $$SumsTableTableManager(_$KidsDatabase db, $SumsTable table)
    : super(
        TableManagerState(
          db: db,
          table: table,
          createFilteringComposer: () =>
              $$SumsTableFilterComposer($db: db, $table: table),
          createOrderingComposer: () =>
              $$SumsTableOrderingComposer($db: db, $table: table),
          createComputedFieldComposer: () =>
              $$SumsTableAnnotationComposer($db: db, $table: table),
          updateCompanionCallback:
              ({
                Value<String> measure = const Value.absent(),
                Value<String> book = const Value.absent(),
                Value<int> count = const Value.absent(),
                Value<int> rowid = const Value.absent(),
              }) => SumsCompanion(
                measure: measure,
                book: book,
                count: count,
                rowid: rowid,
              ),
          createCompanionCallback:
              ({
                required String measure,
                required String book,
                required int count,
                Value<int> rowid = const Value.absent(),
              }) => SumsCompanion.insert(
                measure: measure,
                book: book,
                count: count,
                rowid: rowid,
              ),
          withReferenceMapper: (p0) => p0
              .map(
                (e) => (
                  e.readTable<$SumsTable, Sum>(table),
                  BaseReferences<_$KidsDatabase, $SumsTable, Sum>(db, table, e),
                ),
              )
              .toList(),
          prefetchHooksCallback: null,
        ),
      );
}

typedef $$SumsTableProcessedTableManager =
    ProcessedTableManager<
      _$KidsDatabase,
      $SumsTable,
      Sum,
      $$SumsTableFilterComposer,
      $$SumsTableOrderingComposer,
      $$SumsTableAnnotationComposer,
      $$SumsTableCreateCompanionBuilder,
      $$SumsTableUpdateCompanionBuilder,
      (Sum, BaseReferences<_$KidsDatabase, $SumsTable, Sum>),
      Sum,
      PrefetchHooks Function()
    >;
typedef $$ArtworkTableTableCreateCompanionBuilder =
    ArtworkTableCompanion Function({
      required String id,
      Value<String?> book,
      Value<int?> page,
      Value<String> name,
      Value<bool> finished,
      Value<bool> heart,
      required DateTime changedAt,
      Value<DateTime?> deletedAt,
      Value<int> version,
      Value<bool> sent,
      Value<int> rowid,
    });
typedef $$ArtworkTableTableUpdateCompanionBuilder =
    ArtworkTableCompanion Function({
      Value<String> id,
      Value<String?> book,
      Value<int?> page,
      Value<String> name,
      Value<bool> finished,
      Value<bool> heart,
      Value<DateTime> changedAt,
      Value<DateTime?> deletedAt,
      Value<int> version,
      Value<bool> sent,
      Value<int> rowid,
    });

class $$ArtworkTableTableFilterComposer
    extends Composer<_$KidsDatabase, $ArtworkTableTable> {
  $$ArtworkTableTableFilterComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnFilters<String> get id => $composableBuilder(
    column: $table.id,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get book => $composableBuilder(
    column: $table.book,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<int> get page => $composableBuilder(
    column: $table.page,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get name => $composableBuilder(
    column: $table.name,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<bool> get finished => $composableBuilder(
    column: $table.finished,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<bool> get heart => $composableBuilder(
    column: $table.heart,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<DateTime> get changedAt => $composableBuilder(
    column: $table.changedAt,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<DateTime> get deletedAt => $composableBuilder(
    column: $table.deletedAt,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<int> get version => $composableBuilder(
    column: $table.version,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<bool> get sent => $composableBuilder(
    column: $table.sent,
    builder: (column) => ColumnFilters(column),
  );
}

class $$ArtworkTableTableOrderingComposer
    extends Composer<_$KidsDatabase, $ArtworkTableTable> {
  $$ArtworkTableTableOrderingComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnOrderings<String> get id => $composableBuilder(
    column: $table.id,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get book => $composableBuilder(
    column: $table.book,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<int> get page => $composableBuilder(
    column: $table.page,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get name => $composableBuilder(
    column: $table.name,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<bool> get finished => $composableBuilder(
    column: $table.finished,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<bool> get heart => $composableBuilder(
    column: $table.heart,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<DateTime> get changedAt => $composableBuilder(
    column: $table.changedAt,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<DateTime> get deletedAt => $composableBuilder(
    column: $table.deletedAt,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<int> get version => $composableBuilder(
    column: $table.version,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<bool> get sent => $composableBuilder(
    column: $table.sent,
    builder: (column) => ColumnOrderings(column),
  );
}

class $$ArtworkTableTableAnnotationComposer
    extends Composer<_$KidsDatabase, $ArtworkTableTable> {
  $$ArtworkTableTableAnnotationComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  GeneratedColumn<String> get id =>
      $composableBuilder(column: $table.id, builder: (column) => column);

  GeneratedColumn<String> get book =>
      $composableBuilder(column: $table.book, builder: (column) => column);

  GeneratedColumn<int> get page =>
      $composableBuilder(column: $table.page, builder: (column) => column);

  GeneratedColumn<String> get name =>
      $composableBuilder(column: $table.name, builder: (column) => column);

  GeneratedColumn<bool> get finished =>
      $composableBuilder(column: $table.finished, builder: (column) => column);

  GeneratedColumn<bool> get heart =>
      $composableBuilder(column: $table.heart, builder: (column) => column);

  GeneratedColumn<DateTime> get changedAt =>
      $composableBuilder(column: $table.changedAt, builder: (column) => column);

  GeneratedColumn<DateTime> get deletedAt =>
      $composableBuilder(column: $table.deletedAt, builder: (column) => column);

  GeneratedColumn<int> get version =>
      $composableBuilder(column: $table.version, builder: (column) => column);

  GeneratedColumn<bool> get sent =>
      $composableBuilder(column: $table.sent, builder: (column) => column);
}

class $$ArtworkTableTableTableManager
    extends
        RootTableManager<
          _$KidsDatabase,
          $ArtworkTableTable,
          Artwork,
          $$ArtworkTableTableFilterComposer,
          $$ArtworkTableTableOrderingComposer,
          $$ArtworkTableTableAnnotationComposer,
          $$ArtworkTableTableCreateCompanionBuilder,
          $$ArtworkTableTableUpdateCompanionBuilder,
          (
            Artwork,
            BaseReferences<_$KidsDatabase, $ArtworkTableTable, Artwork>,
          ),
          Artwork,
          PrefetchHooks Function()
        > {
  $$ArtworkTableTableTableManager(_$KidsDatabase db, $ArtworkTableTable table)
    : super(
        TableManagerState(
          db: db,
          table: table,
          createFilteringComposer: () =>
              $$ArtworkTableTableFilterComposer($db: db, $table: table),
          createOrderingComposer: () =>
              $$ArtworkTableTableOrderingComposer($db: db, $table: table),
          createComputedFieldComposer: () =>
              $$ArtworkTableTableAnnotationComposer($db: db, $table: table),
          updateCompanionCallback:
              ({
                Value<String> id = const Value.absent(),
                Value<String?> book = const Value.absent(),
                Value<int?> page = const Value.absent(),
                Value<String> name = const Value.absent(),
                Value<bool> finished = const Value.absent(),
                Value<bool> heart = const Value.absent(),
                Value<DateTime> changedAt = const Value.absent(),
                Value<DateTime?> deletedAt = const Value.absent(),
                Value<int> version = const Value.absent(),
                Value<bool> sent = const Value.absent(),
                Value<int> rowid = const Value.absent(),
              }) => ArtworkTableCompanion(
                id: id,
                book: book,
                page: page,
                name: name,
                finished: finished,
                heart: heart,
                changedAt: changedAt,
                deletedAt: deletedAt,
                version: version,
                sent: sent,
                rowid: rowid,
              ),
          createCompanionCallback:
              ({
                required String id,
                Value<String?> book = const Value.absent(),
                Value<int?> page = const Value.absent(),
                Value<String> name = const Value.absent(),
                Value<bool> finished = const Value.absent(),
                Value<bool> heart = const Value.absent(),
                required DateTime changedAt,
                Value<DateTime?> deletedAt = const Value.absent(),
                Value<int> version = const Value.absent(),
                Value<bool> sent = const Value.absent(),
                Value<int> rowid = const Value.absent(),
              }) => ArtworkTableCompanion.insert(
                id: id,
                book: book,
                page: page,
                name: name,
                finished: finished,
                heart: heart,
                changedAt: changedAt,
                deletedAt: deletedAt,
                version: version,
                sent: sent,
                rowid: rowid,
              ),
          withReferenceMapper: (p0) => p0
              .map(
                (e) => (
                  e.readTable<$ArtworkTableTable, Artwork>(table),
                  BaseReferences<_$KidsDatabase, $ArtworkTableTable, Artwork>(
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

typedef $$ArtworkTableTableProcessedTableManager =
    ProcessedTableManager<
      _$KidsDatabase,
      $ArtworkTableTable,
      Artwork,
      $$ArtworkTableTableFilterComposer,
      $$ArtworkTableTableOrderingComposer,
      $$ArtworkTableTableAnnotationComposer,
      $$ArtworkTableTableCreateCompanionBuilder,
      $$ArtworkTableTableUpdateCompanionBuilder,
      (Artwork, BaseReferences<_$KidsDatabase, $ArtworkTableTable, Artwork>),
      Artwork,
      PrefetchHooks Function()
    >;
typedef $$GameResultsTableCreateCompanionBuilder =
    GameResultsCompanion Function({
      required String id,
      required int stars,
      required DateTime firstAt,
      Value<int> rowid,
    });
typedef $$GameResultsTableUpdateCompanionBuilder =
    GameResultsCompanion Function({
      Value<String> id,
      Value<int> stars,
      Value<DateTime> firstAt,
      Value<int> rowid,
    });

class $$GameResultsTableFilterComposer
    extends Composer<_$KidsDatabase, $GameResultsTable> {
  $$GameResultsTableFilterComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnFilters<String> get id => $composableBuilder(
    column: $table.id,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<int> get stars => $composableBuilder(
    column: $table.stars,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<DateTime> get firstAt => $composableBuilder(
    column: $table.firstAt,
    builder: (column) => ColumnFilters(column),
  );
}

class $$GameResultsTableOrderingComposer
    extends Composer<_$KidsDatabase, $GameResultsTable> {
  $$GameResultsTableOrderingComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnOrderings<String> get id => $composableBuilder(
    column: $table.id,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<int> get stars => $composableBuilder(
    column: $table.stars,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<DateTime> get firstAt => $composableBuilder(
    column: $table.firstAt,
    builder: (column) => ColumnOrderings(column),
  );
}

class $$GameResultsTableAnnotationComposer
    extends Composer<_$KidsDatabase, $GameResultsTable> {
  $$GameResultsTableAnnotationComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  GeneratedColumn<String> get id =>
      $composableBuilder(column: $table.id, builder: (column) => column);

  GeneratedColumn<int> get stars =>
      $composableBuilder(column: $table.stars, builder: (column) => column);

  GeneratedColumn<DateTime> get firstAt =>
      $composableBuilder(column: $table.firstAt, builder: (column) => column);
}

class $$GameResultsTableTableManager
    extends
        RootTableManager<
          _$KidsDatabase,
          $GameResultsTable,
          GameResult,
          $$GameResultsTableFilterComposer,
          $$GameResultsTableOrderingComposer,
          $$GameResultsTableAnnotationComposer,
          $$GameResultsTableCreateCompanionBuilder,
          $$GameResultsTableUpdateCompanionBuilder,
          (
            GameResult,
            BaseReferences<_$KidsDatabase, $GameResultsTable, GameResult>,
          ),
          GameResult,
          PrefetchHooks Function()
        > {
  $$GameResultsTableTableManager(_$KidsDatabase db, $GameResultsTable table)
    : super(
        TableManagerState(
          db: db,
          table: table,
          createFilteringComposer: () =>
              $$GameResultsTableFilterComposer($db: db, $table: table),
          createOrderingComposer: () =>
              $$GameResultsTableOrderingComposer($db: db, $table: table),
          createComputedFieldComposer: () =>
              $$GameResultsTableAnnotationComposer($db: db, $table: table),
          updateCompanionCallback:
              ({
                Value<String> id = const Value.absent(),
                Value<int> stars = const Value.absent(),
                Value<DateTime> firstAt = const Value.absent(),
                Value<int> rowid = const Value.absent(),
              }) => GameResultsCompanion(
                id: id,
                stars: stars,
                firstAt: firstAt,
                rowid: rowid,
              ),
          createCompanionCallback:
              ({
                required String id,
                required int stars,
                required DateTime firstAt,
                Value<int> rowid = const Value.absent(),
              }) => GameResultsCompanion.insert(
                id: id,
                stars: stars,
                firstAt: firstAt,
                rowid: rowid,
              ),
          withReferenceMapper: (p0) => p0
              .map(
                (e) => (
                  e.readTable<$GameResultsTable, GameResult>(table),
                  BaseReferences<_$KidsDatabase, $GameResultsTable, GameResult>(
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

typedef $$GameResultsTableProcessedTableManager =
    ProcessedTableManager<
      _$KidsDatabase,
      $GameResultsTable,
      GameResult,
      $$GameResultsTableFilterComposer,
      $$GameResultsTableOrderingComposer,
      $$GameResultsTableAnnotationComposer,
      $$GameResultsTableCreateCompanionBuilder,
      $$GameResultsTableUpdateCompanionBuilder,
      (
        GameResult,
        BaseReferences<_$KidsDatabase, $GameResultsTable, GameResult>,
      ),
      GameResult,
      PrefetchHooks Function()
    >;
typedef $$EarnedBadgesTableCreateCompanionBuilder =
    EarnedBadgesCompanion Function({
      required String id,
      required DateTime at,
      Value<bool> seen,
      Value<int> rowid,
    });
typedef $$EarnedBadgesTableUpdateCompanionBuilder =
    EarnedBadgesCompanion Function({
      Value<String> id,
      Value<DateTime> at,
      Value<bool> seen,
      Value<int> rowid,
    });

class $$EarnedBadgesTableFilterComposer
    extends Composer<_$KidsDatabase, $EarnedBadgesTable> {
  $$EarnedBadgesTableFilterComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnFilters<String> get id => $composableBuilder(
    column: $table.id,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<DateTime> get at => $composableBuilder(
    column: $table.at,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<bool> get seen => $composableBuilder(
    column: $table.seen,
    builder: (column) => ColumnFilters(column),
  );
}

class $$EarnedBadgesTableOrderingComposer
    extends Composer<_$KidsDatabase, $EarnedBadgesTable> {
  $$EarnedBadgesTableOrderingComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnOrderings<String> get id => $composableBuilder(
    column: $table.id,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<DateTime> get at => $composableBuilder(
    column: $table.at,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<bool> get seen => $composableBuilder(
    column: $table.seen,
    builder: (column) => ColumnOrderings(column),
  );
}

class $$EarnedBadgesTableAnnotationComposer
    extends Composer<_$KidsDatabase, $EarnedBadgesTable> {
  $$EarnedBadgesTableAnnotationComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  GeneratedColumn<String> get id =>
      $composableBuilder(column: $table.id, builder: (column) => column);

  GeneratedColumn<DateTime> get at =>
      $composableBuilder(column: $table.at, builder: (column) => column);

  GeneratedColumn<bool> get seen =>
      $composableBuilder(column: $table.seen, builder: (column) => column);
}

class $$EarnedBadgesTableTableManager
    extends
        RootTableManager<
          _$KidsDatabase,
          $EarnedBadgesTable,
          EarnedBadge,
          $$EarnedBadgesTableFilterComposer,
          $$EarnedBadgesTableOrderingComposer,
          $$EarnedBadgesTableAnnotationComposer,
          $$EarnedBadgesTableCreateCompanionBuilder,
          $$EarnedBadgesTableUpdateCompanionBuilder,
          (
            EarnedBadge,
            BaseReferences<_$KidsDatabase, $EarnedBadgesTable, EarnedBadge>,
          ),
          EarnedBadge,
          PrefetchHooks Function()
        > {
  $$EarnedBadgesTableTableManager(_$KidsDatabase db, $EarnedBadgesTable table)
    : super(
        TableManagerState(
          db: db,
          table: table,
          createFilteringComposer: () =>
              $$EarnedBadgesTableFilterComposer($db: db, $table: table),
          createOrderingComposer: () =>
              $$EarnedBadgesTableOrderingComposer($db: db, $table: table),
          createComputedFieldComposer: () =>
              $$EarnedBadgesTableAnnotationComposer($db: db, $table: table),
          updateCompanionCallback: ({
            Value<String> id = const Value.absent(),
            Value<DateTime> at = const Value.absent(),
            Value<bool> seen = const Value.absent(),
            Value<int> rowid = const Value.absent(),
          }) => EarnedBadgesCompanion(id: id, at: at, seen: seen, rowid: rowid),
          createCompanionCallback:
              ({
                required String id,
                required DateTime at,
                Value<bool> seen = const Value.absent(),
                Value<int> rowid = const Value.absent(),
              }) => EarnedBadgesCompanion.insert(
                id: id,
                at: at,
                seen: seen,
                rowid: rowid,
              ),
          withReferenceMapper: (p0) => p0
              .map(
                (e) => (
                  e.readTable<$EarnedBadgesTable, EarnedBadge>(table),
                  BaseReferences<
                    _$KidsDatabase,
                    $EarnedBadgesTable,
                    EarnedBadge
                  >(db, table, e),
                ),
              )
              .toList(),
          prefetchHooksCallback: null,
        ),
      );
}

typedef $$EarnedBadgesTableProcessedTableManager =
    ProcessedTableManager<
      _$KidsDatabase,
      $EarnedBadgesTable,
      EarnedBadge,
      $$EarnedBadgesTableFilterComposer,
      $$EarnedBadgesTableOrderingComposer,
      $$EarnedBadgesTableAnnotationComposer,
      $$EarnedBadgesTableCreateCompanionBuilder,
      $$EarnedBadgesTableUpdateCompanionBuilder,
      (
        EarnedBadge,
        BaseReferences<_$KidsDatabase, $EarnedBadgesTable, EarnedBadge>,
      ),
      EarnedBadge,
      PrefetchHooks Function()
    >;
typedef $$DownloadTableTableCreateCompanionBuilder =
    DownloadTableCompanion Function({
      required String id,
      required String kind,
      required String name,
      required String cover,
      required int bytes,
      required DateTime askedAt,
      Value<DateTime?> readyAt,
      Value<int> rowid,
    });
typedef $$DownloadTableTableUpdateCompanionBuilder =
    DownloadTableCompanion Function({
      Value<String> id,
      Value<String> kind,
      Value<String> name,
      Value<String> cover,
      Value<int> bytes,
      Value<DateTime> askedAt,
      Value<DateTime?> readyAt,
      Value<int> rowid,
    });

class $$DownloadTableTableFilterComposer
    extends Composer<_$KidsDatabase, $DownloadTableTable> {
  $$DownloadTableTableFilterComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnFilters<String> get id => $composableBuilder(
    column: $table.id,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get kind => $composableBuilder(
    column: $table.kind,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get name => $composableBuilder(
    column: $table.name,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<String> get cover => $composableBuilder(
    column: $table.cover,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<int> get bytes => $composableBuilder(
    column: $table.bytes,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<DateTime> get askedAt => $composableBuilder(
    column: $table.askedAt,
    builder: (column) => ColumnFilters(column),
  );

  ColumnFilters<DateTime> get readyAt => $composableBuilder(
    column: $table.readyAt,
    builder: (column) => ColumnFilters(column),
  );
}

class $$DownloadTableTableOrderingComposer
    extends Composer<_$KidsDatabase, $DownloadTableTable> {
  $$DownloadTableTableOrderingComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  ColumnOrderings<String> get id => $composableBuilder(
    column: $table.id,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get kind => $composableBuilder(
    column: $table.kind,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get name => $composableBuilder(
    column: $table.name,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<String> get cover => $composableBuilder(
    column: $table.cover,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<int> get bytes => $composableBuilder(
    column: $table.bytes,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<DateTime> get askedAt => $composableBuilder(
    column: $table.askedAt,
    builder: (column) => ColumnOrderings(column),
  );

  ColumnOrderings<DateTime> get readyAt => $composableBuilder(
    column: $table.readyAt,
    builder: (column) => ColumnOrderings(column),
  );
}

class $$DownloadTableTableAnnotationComposer
    extends Composer<_$KidsDatabase, $DownloadTableTable> {
  $$DownloadTableTableAnnotationComposer({
    required super.$db,
    required super.$table,
    super.joinBuilder,
    super.$addJoinBuilderToRootComposer,
    super.$removeJoinBuilderFromRootComposer,
  });
  GeneratedColumn<String> get id =>
      $composableBuilder(column: $table.id, builder: (column) => column);

  GeneratedColumn<String> get kind =>
      $composableBuilder(column: $table.kind, builder: (column) => column);

  GeneratedColumn<String> get name =>
      $composableBuilder(column: $table.name, builder: (column) => column);

  GeneratedColumn<String> get cover =>
      $composableBuilder(column: $table.cover, builder: (column) => column);

  GeneratedColumn<int> get bytes =>
      $composableBuilder(column: $table.bytes, builder: (column) => column);

  GeneratedColumn<DateTime> get askedAt =>
      $composableBuilder(column: $table.askedAt, builder: (column) => column);

  GeneratedColumn<DateTime> get readyAt =>
      $composableBuilder(column: $table.readyAt, builder: (column) => column);
}

class $$DownloadTableTableTableManager
    extends
        RootTableManager<
          _$KidsDatabase,
          $DownloadTableTable,
          DownloadRow,
          $$DownloadTableTableFilterComposer,
          $$DownloadTableTableOrderingComposer,
          $$DownloadTableTableAnnotationComposer,
          $$DownloadTableTableCreateCompanionBuilder,
          $$DownloadTableTableUpdateCompanionBuilder,
          (
            DownloadRow,
            BaseReferences<_$KidsDatabase, $DownloadTableTable, DownloadRow>,
          ),
          DownloadRow,
          PrefetchHooks Function()
        > {
  $$DownloadTableTableTableManager(_$KidsDatabase db, $DownloadTableTable table)
    : super(
        TableManagerState(
          db: db,
          table: table,
          createFilteringComposer: () =>
              $$DownloadTableTableFilterComposer($db: db, $table: table),
          createOrderingComposer: () =>
              $$DownloadTableTableOrderingComposer($db: db, $table: table),
          createComputedFieldComposer: () =>
              $$DownloadTableTableAnnotationComposer($db: db, $table: table),
          updateCompanionCallback:
              ({
                Value<String> id = const Value.absent(),
                Value<String> kind = const Value.absent(),
                Value<String> name = const Value.absent(),
                Value<String> cover = const Value.absent(),
                Value<int> bytes = const Value.absent(),
                Value<DateTime> askedAt = const Value.absent(),
                Value<DateTime?> readyAt = const Value.absent(),
                Value<int> rowid = const Value.absent(),
              }) => DownloadTableCompanion(
                id: id,
                kind: kind,
                name: name,
                cover: cover,
                bytes: bytes,
                askedAt: askedAt,
                readyAt: readyAt,
                rowid: rowid,
              ),
          createCompanionCallback:
              ({
                required String id,
                required String kind,
                required String name,
                required String cover,
                required int bytes,
                required DateTime askedAt,
                Value<DateTime?> readyAt = const Value.absent(),
                Value<int> rowid = const Value.absent(),
              }) => DownloadTableCompanion.insert(
                id: id,
                kind: kind,
                name: name,
                cover: cover,
                bytes: bytes,
                askedAt: askedAt,
                readyAt: readyAt,
                rowid: rowid,
              ),
          withReferenceMapper: (p0) => p0
              .map(
                (e) => (
                  e.readTable<$DownloadTableTable, DownloadRow>(table),
                  BaseReferences<
                    _$KidsDatabase,
                    $DownloadTableTable,
                    DownloadRow
                  >(db, table, e),
                ),
              )
              .toList(),
          prefetchHooksCallback: null,
        ),
      );
}

typedef $$DownloadTableTableProcessedTableManager =
    ProcessedTableManager<
      _$KidsDatabase,
      $DownloadTableTable,
      DownloadRow,
      $$DownloadTableTableFilterComposer,
      $$DownloadTableTableOrderingComposer,
      $$DownloadTableTableAnnotationComposer,
      $$DownloadTableTableCreateCompanionBuilder,
      $$DownloadTableTableUpdateCompanionBuilder,
      (
        DownloadRow,
        BaseReferences<_$KidsDatabase, $DownloadTableTable, DownloadRow>,
      ),
      DownloadRow,
      PrefetchHooks Function()
    >;

class $KidsDatabaseManager {
  final _$KidsDatabase _db;
  $KidsDatabaseManager(this._db);
  $$SavedTableTableManager get saved =>
      $$SavedTableTableManager(_db, _db.saved);
  $$MyBooksTableTableManager get myBooks =>
      $$MyBooksTableTableManager(_db, _db.myBooks);
  $$SumsTableTableManager get sums => $$SumsTableTableManager(_db, _db.sums);
  $$ArtworkTableTableTableManager get artworkTable =>
      $$ArtworkTableTableTableManager(_db, _db.artworkTable);
  $$GameResultsTableTableManager get gameResults =>
      $$GameResultsTableTableManager(_db, _db.gameResults);
  $$EarnedBadgesTableTableManager get earnedBadges =>
      $$EarnedBadgesTableTableManager(_db, _db.earnedBadges);
  $$DownloadTableTableTableManager get downloadTable =>
      $$DownloadTableTableTableManager(_db, _db.downloadTable);
}
