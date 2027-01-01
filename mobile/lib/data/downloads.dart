import 'dart:async';
import 'dart:io';
import 'dart:math';

import 'package:drift/drift.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_bloc/flutter_bloc.dart';

import 'database.dart';
import 'library.dart';
import 'network.dart';
import 'space.dart';

enum Progress { waiting, waitsForWifi, running, ready, tooLarge, phoneFull }

/// A book that somebody wants on the phone.
class Download {
  const Download(this.card, this.bytes, this.progress, [this.share = 0]);

  final BookCard card;
  final int bytes;
  final Progress progress;

  /// How much of it is here, 0 to 1.
  final double share;
}

typedef _Wanted = ({String hash, bool sound});

/// Books with all their pictures, voices, drawings and games on this phone. What was asked for is kept in the database, and
/// each file is whole or not there, so a download goes on after anything: no network, a restart, a phone switched off.
class Downloads extends Cubit<List<Download>> {
  Downloads(this._database, this._library, this._network, this._space)
    : super(const []);

  final KidsDatabase _database;
  final Library _library;
  final Network _network;
  final Space _space;

  static const _limit = 'download-limit', _wifi = 'download-wifi';
  static const _atOnce = 3, mega = 1024 * 1024;

  /// What a grown-up can choose, in MB.
  static const limits = [500, 1000, 2000, 4000];

  /// In MB.
  final limit = ValueNotifier(1000);
  final wifiOnly = ValueNotifier(true);

  /// What all books take now, in bytes.
  final used = ValueNotifier(0);

  final _running = <String, double>{};
  final _trouble = <String, Progress>{};
  Future<bool>? _work;
  DateTime? _tidied;

  Future<void> start() async {
    limit.value = int.tryParse(await _database.read(_limit) ?? '') ?? 1000;
    wifiOnly.value = await _database.read(_wifi) != 'no';
    await _show();
  }

  @override
  Future<void> close() {
    limit.dispose();
    wifiOnly.dispose();
    used.dispose();
    return super.close();
  }

  Download? find(String id) => state.where((d) => d.card.id == id).firstOrNull;

  Future<void> add(Book book) async {
    _trouble.remove(book.id);
    final card = BookCard.of(book);
    await _database
        .into(_database.downloadTable)
        .insertOnConflictUpdate(
          DownloadTableCompanion.insert(
            id: card.id,
            kind: card.kind.name,
            name: card.name,
            cover: card.cover,
            bytes: book.bytes,
            askedAt: DateTime.now(),
          ),
        );
    await _show();
    unawaited(go());
  }

  /// Off the phone. What the child coloured in it stays, with the drawing below.
  Future<void> remove(String id) async {
    await _forget(id);
    await _space.drop({
      '/books/$id',
      for (final game in _library.games.state.what ?? const [])
        if (game.books.contains(id)) '/activities/${game.id}',
    });
    await measure();
  }

  Future<void> removeAll() async {
    await _database.delete(_database.downloadTable).go();
    await _show();
    await _space.dropAll();
    await measure();
  }

  Future<void> setLimit(int mega) async {
    limit.value = mega;
    await _database.write(_limit, '$mega');
    _trouble.clear();
    await _tidy();
    await _show();
    unawaited(go());
  }

  Future<void> setWifiOnly(bool on) async {
    wifiOnly.value = on;
    await _database.write(_wifi, on ? 'yes' : 'no');
    await _show();
    unawaited(go());
  }

  Future<void> measure() async {
    final bytes = await _space.used();
    if (!isClosed) used.value = bytes;
  }

  /// Goes on with what is missing, one book after another. False: something is left that needs another try.
  Future<bool> go() => _work ??= _go().whenComplete(() => _work = null);

  Future<bool> _go() async {
    _trouble.clear(); // There may be room by now.
    final tidied = _tidied;
    if (tidied == null ||
        DateTime.now().difference(tidied) > const Duration(hours: 1)) {
      await _tidy();
    }
    final done = <String>{};
    while (!isClosed) {
      final day = DateTime.now().subtract(const Duration(days: 1));
      final next =
          (await (_database.select(_database.downloadTable)
                    ..where(
                      (d) =>
                          d.readyAt.isNull() |
                          d.readyAt.isSmallerThanValue(day),
                    )
                    ..orderBy([
                      (d) => OrderingTerm.asc(d.readyAt),
                      (d) => OrderingTerm.asc(d.askedAt),
                    ]))
                  .get())
              .where((d) => !done.contains(d.id) && !_trouble.containsKey(d.id))
              .firstOrNull;
      if (next == null) return true;
      if (!await _may()) {
        await _show();
        return true; // The network tells when it is back.
      }
      done.add(next.id);
      try {
        await _load(next);
      } on FileSystemException {
        _trouble[next.id] = Progress.phoneFull;
      } on _Stopped {
        done.remove(next.id);
      } on Exception {
        // No network or a damaged answer. What arrived stays.
        _running.clear();
        await _show();
        return false;
      }
      _running.remove(next.id);
      await _show();
    }
    return true;
  }

  Future<bool> _may() async => switch (await _network.now()) {
    Way.wifi => true,
    Way.mobile => !wifiOnly.value,
    Way.none => false,
  };

  Future<void> _load(DownloadRow row) async {
    // One that is here is only looked at once a day, for a newer copy.
    final again = row.readyAt != null;
    if (!again) await _tell(row.id, 0);
    final one = _library.book(row.id, looks: false);
    final Book book;
    try {
      await one.refresh(now: true);
      if (one.state.gone) {
        await remove(row.id);
        return;
      }
      if (one.state.offline || one.state.what == null) {
        throw const _NotHere();
      }
      book = one.state.what!;
    } finally {
      await one.close();
    }
    if (book.bytes > limit.value * mega) {
      _trouble[row.id] = Progress.tooLarge;
      return;
    }

    final wanted = <_Wanted>{
      (hash: book.cover.small, sound: false),
      for (final hash in book.pictures) (hash: hash, sound: false),
      for (final hash in book.sounds) (hash: hash, sound: true),
    };
    await _library.games.refresh();
    for (final card in _library.games.state.what ?? const []) {
      if (!card.books.contains(book.id)) continue;
      final game = _library.game(card.id, looks: false);
      await game.refresh(now: true);
      wanted.addAll([
        for (final hash in game.state.what?.pictures ?? const <String>[])
          (hash: hash, sound: false),
      ]);
      await game.close();
    }

    final files = [...wanted];
    var (next, here, bytes) = (0, 0, 0);
    Future<void> hand() async {
      while (next < files.length) {
        final file = files[next++];
        if (isClosed || !await _asked(row.id) || !await _may()) {
          throw const _Stopped();
        }
        final size = await _library.pictures.sure(file.hash, sound: file.sound);
        bytes += size; // Not in one line: three of them add at the same time.
        here++;
        if (!again) await _tell(row.id, here / files.length);
      }
    }

    await Future.wait([for (var i = 0; i < _atOnce; i++) hand()]);
    await (_database.update(
      _database.downloadTable,
    )..where((d) => d.id.equals(row.id))).write(
      DownloadTableCompanion(
        name: Value(book.name),
        cover: Value(book.cover.small),
        bytes: Value(bytes),
        readyAt: Value(DateTime.now()),
      ),
    );
    await _tidy(keep: '/books/${row.id}');
  }

  Future<bool> _asked(String id) async =>
      await (_database.select(
        _database.downloadTable,
      )..where((d) => d.id.equals(id))).getSingleOrNull() !=
      null;

  Future<void> _forget(String id) async {
    await (_database.delete(
      _database.downloadTable,
    )..where((d) => d.id.equals(id))).go();
    _trouble.remove(id);
    await _show();
  }

  Future<void> _tidy({String? keep}) async {
    _tidied = DateTime.now();
    final gone = await _space.tidy(limit.value * mega, keep: keep);
    for (final path in gone) {
      if (path.startsWith('/books/')) {
        await _forget(path.substring('/books/'.length));
      }
    }
    await measure();
  }

  Future<void> _tell(String id, double share) {
    _running[id] = share;
    return _show();
  }

  Future<void> _show() async {
    final rows = await (_database.select(
      _database.downloadTable,
    )..orderBy([(d) => OrderingTerm.desc(d.askedAt)])).get();
    final wifi =
        wifiOnly.value &&
        _running.isEmpty &&
        await _network.now() == Way.mobile;
    if (isClosed) return;
    emit([
      for (final d in rows)
        if (BookKind.of(d.kind) case final kind?)
          Download(
            BookCard(d.id, kind, d.name, d.cover),
            d.bytes,
            d.readyAt != null
                ? Progress.ready
                : _trouble[d.id] ??
                      (_running.containsKey(d.id)
                          ? Progress.running
                          : wifi
                          ? Progress.waitsForWifi
                          : Progress.waiting),
            d.readyAt != null ? 1 : min(1, _running[d.id] ?? 0),
          ),
    ]);
  }
}

/// The book or its games couldn't be asked for.
class _NotHere implements Exception {
  const _NotHere();
}

/// Nobody wants it any more, or the Wi-Fi is gone.
class _Stopped implements Exception {
  const _Stopped();
}

/// A size for people.
String megabytes(int bytes) {
  final mega = bytes / Downloads.mega;
  return mega >= 1000
      ? '${(mega / 1000).toStringAsFixed(1)} GB'
      : '${max(1, mega.round())} MB';
}
