import 'dart:io';

import 'database.dart';

/// Something on the phone that has files: a book or a game, when it was opened last, and the fingerprints of its files.
typedef _Thing = ({String path, DateTime used, Set<String> files});

/// The room that books take on the phone. What was not opened for the longest time goes first. What a child drew is not counted
/// and never goes, nor do the drawings below it.
class Space {
  Space(this._database, this._folder, this._ofArtwork);

  final KidsDatabase _database;
  final Future<Directory> Function() _folder;

  /// The fingerprints of the drawings below the child's own pictures.
  final Future<Set<String>> Function() _ofArtwork;

  static final _hash = RegExp('[0-9a-f]{64}');
  static const _kinds = ['pictures', 'sounds'];

  /// What was touched a moment ago may still be open.
  static const _fresh = Duration(hours: 1);

  Future<Map<String, (File, FileStat)>> _files() async {
    final root = (await _folder()).path;
    final all = <String, (File, FileStat)>{};
    for (final kind in _kinds) {
      final folder = Directory('$root/$kind');
      if (!await folder.exists()) continue;
      await for (final entry in folder.list(recursive: true)) {
        if (entry is! File) continue;
        final name = entry.uri.pathSegments.last;
        // Half a file of an interrupted download has its own name.
        all[name.endsWith('.part') ? name : name.split('.').first] = (
          entry,
          await entry.stat(),
        );
      }
    }
    return all;
  }

  static int _sum(Iterable<(File, FileStat)> files) =>
      files.fold(0, (sum, f) => sum + f.$2.size);

  Future<int> used() async => _sum((await _files()).values);

  /// Makes the books fit into [limit]. [keep] has just been asked for, so it stays. Returns what went, by its path.
  Future<Set<String>> tidy(int limit, {String? keep}) =>
      _clear(limit: limit, keep: keep);

  /// Takes these off the phone. What another book or a picture of the child needs stays.
  Future<void> drop(Set<String> paths) => _clear(drop: paths);

  /// Everything but what the child drew.
  Future<void> dropAll() => _clear(all: true);

  Future<Set<String>> _clear({
    int? limit,
    String? keep,
    Set<String> drop = const {},
    bool all = false,
  }) async {
    final files = await _files();
    var total = _sum(files.values);
    if (limit != null && total <= limit) return const {};
    final needed = {...await _ofArtwork()};
    final things = <_Thing>[];
    for (final row in await _database.select(_database.saved).get()) {
      final own = {
        for (final found in _hash.allMatches(row.json)) found.group(0)!,
      };
      if (row.key.startsWith('/books/') || row.key.startsWith('/activities/')) {
        things.add((path: row.key, used: row.savedAt, files: own));
      } else {
        needed.addAll(own); // The covers on the shelves.
      }
    }
    for (final book in await _database.select(_database.myBooks).get()) {
      needed.add(book.cover);
    }
    things.sort((a, b) => a.used.compareTo(b.used));
    final young = DateTime.now().subtract(_fresh);

    Future<void> delete(Iterable<String> names) async {
      for (final name in [...names]) {
        final file = files.remove(name);
        if (file == null) continue;
        total -= file.$2.size;
        try {
          await file.$1.delete();
        } on FileSystemException {
          // It went by itself.
        }
      }
    }

    bool over() => limit != null && total > limit;
    if (limit != null) {
      // Files of books that have a newer copy since, and halves.
      final known = {...needed, for (final thing in things) ...thing.files};
      await delete([
        for (final MapEntry(:key, :value) in files.entries)
          if (!known.contains(key) && value.$2.modified.isBefore(young)) key,
      ]);
    }
    final gone = <String>{};
    for (final thing in [...things]) {
      final goes =
          all ||
          drop.contains(thing.path) ||
          (over() && thing.path != keep && thing.used.isBefore(young));
      if (!goes) continue;
      things.remove(thing);
      gone.add(thing.path);
      await _database.forget(thing.path);
      final others = {...needed, for (final other in things) ...other.files};
      await delete(thing.files.difference(others));
    }
    return gone;
  }
}
