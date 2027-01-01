import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'dart:math';

import 'package:drift/drift.dart';
import 'package:flutter/painting.dart' show FileImage;
import 'package:flutter_bloc/flutter_bloc.dart';

import '../data/database.dart';
import 'steps.dart';

/// What a picture was made on: a page to colour, or an empty sheet.
class Sheet {
  const Sheet({
    required this.width,
    required this.height,
    this.lines,
    this.map,
  });

  final int width, height;

  /// The fingerprints of the drawing and its map. They go with the picture, so it stays as it is when the book gets a new copy.
  final String? lines, map;
}

/// A picture as it is kept: its sheet and its steps.
class KeptPicture {
  const KeptPicture(this.sheet, this.steps);

  final Sheet sheet;
  final List<Step> steps;

  static const _version = 1;

  List<int> toBytes() => gzip.encode(
    utf8.encode(
      jsonEncode({
        'v': _version,
        'width': sheet.width,
        'height': sheet.height,
        'lines': ?sheet.lines,
        'map': ?sheet.map,
        'steps': [for (final step in steps) step.toJson()],
      }),
    ),
  );

  factory KeptPicture.fromBytes(List<int> bytes) {
    final json = jsonDecode(utf8.decode(gzip.decode(bytes)));
    return switch (json) {
      {
        'width': final int width,
        'height': final int height,
        'steps': final List<dynamic> steps,
      } =>
        KeptPicture(
          Sheet(
            width: width,
            height: height,
            lines: json['lines'] as String?,
            map: json['map'] as String?,
          ),
          [for (final step in steps) ?Step.of(step)],
        ),
      _ => throw const FormatException('Not a picture'),
    };
  }
}

/// The child's own pictures on this phone, the last one first.
class Artworks extends Cubit<List<Artwork>> {
  Artworks(this._database, this._folder) : super(const []);

  final KidsDatabase _database;
  final Future<Directory> Function() _folder;

  /// How long a picture lies in the bin.
  static const inBin = Duration(days: 30);

  /// What was thrown away, the last one first.
  List<Artwork> bin = const [];

  /// Pictures that are open right now. Nothing from another phone is put in their place.
  final held = <String>{};

  /// Pictures whose last marks are still being written after their screen was closed.
  final _closing = <String, Future<void>>{};

  /// Lets a picture go once [saving] is through. Opened again before, it waits for it.
  Future<void> letGo(String id, Future<void> saving) async {
    held.remove(id);
    _closing[id] = saving;
    await saving;
    if (_closing[id] == saving) unawaited(_closing.remove(id));
  }

  /// How often each picture was changed since the app started, so that a change during sending isn't taken for sent.
  final _touched = <String, int>{};

  Future<void> start() async {
    final long = DateTime.now().subtract(inBin);
    final old =
        await (_database.select(_database.artworkTable)..where(
              // What the account doesn't know yet has to wait for the network.
              (a) =>
                  a.deletedAt.isSmallerThanValue(long) &
                  (a.sent.equals(true) | a.version.equals(0)),
            ))
            .get();
    for (final a in old) {
      await (_database.delete(
        _database.artworkTable,
      )..where((row) => row.id.equals(a.id))).go();
      for (final ending in const ['steps', 'before', 'png']) {
        final file = await _file(a.id, ending);
        if (await file.exists()) await file.delete();
      }
    }
    await _show();
  }

  Artwork? find(String id) => state.where((a) => a.id == id).firstOrNull;

  /// The last picture of this page that isn't in the bin.
  Artwork? of(String book, int page) =>
      state.where((a) => a.book == book && a.page == page).firstOrNull;

  /// A name for a new picture. It is made here, because there may be no network.
  static String newId([Random? random]) {
    final dice = random ?? Random.secure();
    final bytes = [for (var i = 0; i < 16; i++) dice.nextInt(256)];
    bytes[6] = bytes[6] & 0x0f | 0x40;
    bytes[8] = bytes[8] & 0x3f | 0x80;
    final text = [for (final b in bytes) b.toRadixString(16).padLeft(2, '0')]
        .join();
    return '${text.substring(0, 8)}-${text.substring(8, 12)}-${text.substring(12, 16)}-${text.substring(16, 20)}-${text.substring(20)}';
  }

  Future<File> _file(String id, String ending) async =>
      File('${(await _folder()).path}/artworks/$id.$ending');

  Future<File> thumb(String id) => _file(id, 'png');

  /// The picture as it was saved last. When that file is damaged, the one before.
  Future<KeptPicture?> open(String id) async {
    await _closing[id];
    for (final ending in const ['steps', 'before']) {
      try {
        return KeptPicture.fromBytes(
          await (await _file(id, ending)).readAsBytes(),
        );
      } on Exception {
        // The next one, then.
      } on TypeError {
        // Damaged in a way that still can be read.
      }
    }
    return null;
  }

  /// The drawings below the colours of all pictures, by their fingerprints. They stay on the phone as long as the picture.
  Future<Set<String>> drawings() async => {
    for (final (work, _) in await all())
      if (work.book != null)
        if (await open(work.id) case final picture?) ...[
          ?picture.sheet.lines,
          ?picture.sheet.map,
        ],
  };

  /// The picture as it is sent, and its small picture. Null when a file is missing.
  Future<(Uint8List steps, Uint8List thumb)?> files(String id) async {
    try {
      return (
        await (await _file(id, 'steps')).readAsBytes(),
        await (await thumb(id)).readAsBytes(),
      );
    } on FileSystemException {
      return null;
    }
  }

  /// Everything is written completely before it takes the place of the old. Killed at any moment, one whole picture is there.
  Future<void> save(
    String id,
    KeptPicture picture, {
    required Uint8List thumb,
    String? book,
    int? page,
    required String name,
    bool? finished,
  }) async {
    await _writeFiles(id, picture.toBytes(), thumb);
    await _write(
      id,
      ArtworkTableCompanion(
        book: Value(book),
        page: Value(page),
        name: Value(name),
        finished: finished == null ? const Value.absent() : Value(finished),
        changedAt: Value(DateTime.now()),
        sent: const Value(false),
      ),
    );
  }

  Future<void> _writeFiles(String id, List<int> steps, List<int> thumb) async {
    final file = await _file(id, 'steps');
    await file.parent.create(recursive: true);
    final half = File('${file.path}.part');
    await half.writeAsBytes(steps, flush: true);
    if (await file.exists()) {
      await file.rename((await _file(id, 'before')).path);
    }
    await half.rename(file.path);
    final small = await this.thumb(id);
    final halfSmall = File('${small.path}.part');
    await halfSmall.writeAsBytes(thumb, flush: true);
    await halfSmall.rename(small.path);
    await FileImage(small).evict(); // The screens show the new one.
  }

  Future<void> rename(String id, String name) =>
      _change(id, ArtworkTableCompanion(name: Value(name)));

  Future<void> setHeart(String id, bool on) =>
      _change(id, ArtworkTableCompanion(heart: Value(on)));

  /// Into the bin, or out of it.
  Future<void> throwAway(String id, {bool away = true}) => _change(
    id,
    ArtworkTableCompanion(deletedAt: Value(away ? DateTime.now() : null)),
  );

  Future<void> _change(String id, ArtworkTableCompanion what) => _write(
    id,
    what.copyWith(changedAt: Value(DateTime.now()), sent: const Value(false)),
  );

  /// Everything on this phone, the bin too, and how often each was touched.
  Future<List<(Artwork, int)>> all() async => [
    for (final a in await _database.select(_database.artworkTable).get())
      (a, touched(a.id)),
  ];

  int touched(String id) => _touched[id] ?? 0;

  /// The account has this picture now as [version]. Changed while it was sent: it goes again the next time.
  Future<void> sent(Artwork work, int touched, int version) => _put(
    work.id,
    ArtworkTableCompanion(
      changedAt: Value(find(work.id)?.changedAt ?? work.changedAt),
      version: Value(version),
      sent: Value(this.touched(work.id) == touched),
    ),
  );

  /// A picture, or what became of it, from another phone of the account. False: the child is at it right now.
  Future<bool> takeIn(
    Artwork theirs,
    (List<int> steps, List<int> thumb)? files,
    int touched,
  ) async {
    bool mayNot() =>
        held.contains(theirs.id) ||
        _closing.containsKey(theirs.id) ||
        this.touched(theirs.id) != touched;
    if (mayNot()) return false;
    if (files case final files?) {
      await _writeFiles(theirs.id, files.$1, files.$2);
    }
    await _put(theirs.id, theirs.toCompanion(false));
    return true;
  }

  Future<void> _write(String id, ArtworkTableCompanion what) {
    _touched[id] = touched(id) + 1;
    return _put(id, what);
  }

  Future<void> _put(String id, ArtworkTableCompanion what) async {
    final row = what.copyWith(id: Value(id));
    await _database
        .into(_database.artworkTable)
        .insert(row, onConflict: DoUpdate((_) => row));
    await _show();
  }

  Future<void> _show() async {
    final all = await (_database.select(
      _database.artworkTable,
    )..orderBy([(a) => OrderingTerm.desc(a.changedAt)])).get();
    if (isClosed) return;
    bin = [...all.where((a) => a.deletedAt != null)];
    emit([...all.where((a) => a.deletedAt == null)]);
  }
}
