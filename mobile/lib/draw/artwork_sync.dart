import 'dart:convert';

import 'package:crypto/crypto.dart';
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';

import '../data/database.dart';
import '../data/library.dart';
import '../data/pictures.dart';
import '../data/session.dart';
import 'artworks.dart';

/// Keeps the pictures of this phone and of the account the same. Nothing a child drew is ever lost by it: when two phones
/// changed one picture, both stay.
class ArtworkSync {
  ArtworkSync(this._works, this._box);

  final Artworks _works;
  final PictureBox _box;

  /// Puts this in front of the name of a picture that two phones changed.
  static const copy = 'copy:';

  /// Throws when there is no network; what was done until then stays done.
  Future<void> run(SessionCubit session) async {
    final answer = await session.call<Json>('GET', '/artworks');
    final there = {
      for (final line in answer.data!['artworks'] as List)
        (line as Json)['id'] as String: _theirs(line),
    };
    var full = false;
    for (final (mine, touched) in await _works.all()) {
      final theirs = there.remove(mine.id);
      if (_works.held.contains(mine.id)) continue;
      if (mine.sent && mine.deletedAt != null && theirs == null) continue;
      if (mine.sent && theirs != null) {
        if (theirs.version != mine.version) {
          await _take(session, theirs, touched, mine);
        }
      } else if (mine.deletedAt != null) {
        if (theirs == null || theirs.deletedAt != null) {
          await _works.sent(mine, touched, theirs?.version ?? mine.version);
        } else if (theirs.version == mine.version) {
          await _throwAway(session, mine, touched);
        } else {
          // Another phone went on with it, so it comes back.
          await _take(session, theirs, touched, mine);
        }
      } else if (theirs == null ||
          theirs.deletedAt != null ||
          theirs.version == mine.version) {
        full =
            full || !await _send(session, mine, touched, theirs?.version ?? 0);
      } else {
        await _both(session, mine, theirs, touched);
      }
    }
    for (final theirs in there.values) {
      if (theirs.deletedAt == null) await _take(session, theirs, 0, null);
    }
  }

  static Artwork _theirs(Json line) => Artwork(
    id: line['id'] as String,
    book: line['book'] as String?,
    page: line['page'] as int?,
    name: line['name'] as String,
    finished: line['finished'] as bool,
    heart: line['favourite'] as bool,
    changedAt: DateTime.parse(line['changedAt'] as String).toLocal(),
    deletedAt: switch (line['deletedAt']) {
      final String at => DateTime.parse(at).toLocal(),
      _ => null,
    },
    version: line['version'] as int,
    sent: true,
  );

  /// False: the account has no room left.
  Future<bool> _send(
    SessionCubit session,
    Artwork mine,
    int touched,
    int basedOn,
  ) async {
    final files = await _works.files(mine.id);
    if (files == null) return true;
    try {
      final answer = await session.call<Json>(
        'PUT',
        '/artworks/${mine.id}',
        data: {
          'basedOn': basedOn,
          'book': mine.book,
          'page': mine.page,
          'name': mine.name.length > 80
              ? mine.name.substring(0, 80)
              : mine.name,
          'finished': mine.finished,
          'favourite': mine.heart,
          'steps': base64Encode(files.$1),
          'thumb': base64Encode(files.$2),
        },
      );
      await _works.sent(mine, touched, answer.data!['version'] as int);
    } on DioException catch (problem) {
      switch (problem.response?.statusCode) {
        case 413:
          return false;
        case 400 || 409:
          // Another phone was quicker: the next time both are kept. Or a picture the server can't read: it stays here.
          break;
        default:
          rethrow;
      }
    }
    return true;
  }

  Future<void> _throwAway(
    SessionCubit session,
    Artwork mine,
    int touched,
  ) async {
    try {
      final answer = await session.call<Json>(
        'DELETE',
        '/artworks/${mine.id}?basedOn=${mine.version}',
      );
      await _works.sent(mine, touched, answer.data!['version'] as int);
    } on DioException catch (problem) {
      // Another phone was quicker. The next time tells.
      if (problem.response?.statusCode case 404 || 409) return;
      rethrow;
    }
  }

  Future<(Uint8List, Uint8List)> _files(SessionCubit session, String id) async {
    Future<Uint8List> file(String what) async => Uint8List.fromList(
      (await session.call<List<int>>(
        'GET',
        '/artworks/$id/$what',
        type: ResponseType.bytes,
      )).data!,
    );
    return (await file('steps'), await file('thumb'));
  }

  Future<void> _take(
    SessionCubit session,
    Artwork theirs,
    int touched,
    Artwork? mine,
  ) async {
    if (theirs.deletedAt != null) {
      await _works.takeIn(theirs, null, touched);
      return;
    }
    try {
      await _put(theirs, await _files(session, theirs.id), touched);
    } on DioException catch (problem) {
      // Thrown away in this very moment.
      if (problem.response?.statusCode != 404) rethrow;
    }
  }

  Future<void> _put(
    Artwork theirs,
    (Uint8List, Uint8List) files,
    int touched,
  ) async {
    final KeptPicture picture;
    try {
      picture = KeptPicture.fromBytes(files.$1);
    } on Object {
      return; // Nothing whole is ever replaced by something damaged.
    }
    await _works.takeIn(theirs, files, touched);
    try {
      // The drawing below the colours, so that it opens in a tunnel too.
      await _box.keep([?picture.sheet.lines, ?picture.sheet.map]);
    } on Exception {
      // It comes when the picture is opened.
    }
  }

  /// This phone and another one both went on from the same picture.
  Future<void> _both(
    SessionCubit session,
    Artwork mine,
    Artwork theirs,
    int touched,
  ) async {
    final own = await _works.files(mine.id);
    final files = await _files(session, theirs.id);
    if (own == null) return _put(theirs, files, touched);
    if (listEquals(own.$1, files.$1)) {
      // The same picture: only the answer got lost the last time, or its name or heart is new.
      await _send(session, mine, touched, theirs.version);
      return;
    }
    // Named by what is in it, so that an interrupted try doesn't make a second copy.
    final id = _idOf('${mine.id}${sha256.convert(own.$1)}');
    final second = mine.copyWith(
      id: id,
      name: mine.name.startsWith(copy) ? mine.name : '$copy${mine.name}',
      version: 0,
      sent: false,
    );
    if (!await _works.takeIn(second, own, _works.touched(id))) return;
    await _put(theirs, files, touched);
    await _send(session, second, _works.touched(id), 0);
  }

  static String _idOf(String text) {
    final t = '${sha256.convert(utf8.encode(text))}';
    return '${t.substring(0, 8)}-${t.substring(8, 12)}-4${t.substring(13, 16)}-8${t.substring(17, 20)}-${t.substring(20, 32)}';
  }
}
