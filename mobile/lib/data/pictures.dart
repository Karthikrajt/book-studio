import 'dart:async';
import 'dart:io';
import 'dart:ui' as ui;

import 'package:crypto/crypto.dart';
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/painting.dart';

/// The books' pictures and sounds on this phone. Each is named by the fingerprint of what is in it, so it never changes and never needs to be asked for twice.
class PictureBox {
  PictureBox(this._server, this._folder);

  final Dio _server;
  final Future<Directory> Function() _folder;
  final _coming = <String, Future<Uint8List>>{};
  static final _hash = RegExp(r'^[0-9a-f]{64}$');

  /// The picture from the phone, or else from the server, which then stays on the phone.
  Future<Uint8List> read(String hash) =>
      _coming[hash] ??= _read(hash).whenComplete(() {
        _coming.remove(hash);
      });

  Future<bool> has(String hash) async => (await _file(hash)).exists();

  /// Fetches what is missing, one after another. Stops with an error when the network is gone; what arrived stays.
  Future<void> keep(Iterable<String> hashes) async {
    for (final hash in hashes) {
      if (!await has(hash)) await read(hash);
    }
  }

  /// Where the picture is on the phone, for other parts of the phone that show it.
  Future<File> picture(String hash) async {
    await keep([hash]);
    return _file(hash);
  }

  /// Where the sound is on the phone, after fetching it if it must.
  Future<File> sound(String hash) async {
    final file = await _file(hash, 'sounds', '');
    if (!await file.exists()) await _fetchSound(hash, file);
    return file;
  }

  /// The book is being kept while its first page is already asked for: both wait for the same one.
  Future<Uint8List> _fetchSound(String hash, File file) =>
      _coming[file.path] ??= _fetch(hash, file).whenComplete(() {
        _coming.remove(file.path);
      });

  /// Makes sure that the file is here and whole, and says how large it is. A damaged one is fetched again.
  Future<int> sure(String hash, {required bool sound}) async {
    if (!sound) return (await read(hash)).length;
    final file = await _file(hash, 'sounds', '');
    if (await file.exists()) {
      final kept = await file.readAsBytes();
      if (_isIt(kept, hash)) return kept.length;
    }
    return (await _fetchSound(hash, file)).length;
  }

  Future<void> keepSounds(Iterable<String> hashes) async {
    for (final hash in hashes) {
      await sound(hash);
    }
  }

  Future<File> _file(
    String hash, [
    String kind = 'pictures',
    String ending = '.webp',
  ]) async {
    // The name comes from outside, and it becomes a place on this phone.
    if (!_hash.hasMatch(hash)) {
      throw const FormatException('Not a file of a book');
    }
    return File(
      '${(await _folder()).path}/$kind/${hash.substring(0, 2)}/$hash$ending',
    );
  }

  Future<Uint8List> _read(String hash) async {
    final file = await _file(hash);
    if (await file.exists()) {
      final kept = await file.readAsBytes();
      if (_isIt(kept, hash)) {
        return kept;
      }
    }
    return _fetch(hash, file);
  }

  Future<Uint8List> _fetch(String hash, File file) async {
    final answer = await _server.get<List<int>>(
      '/files/$hash',
      options: Options(responseType: ResponseType.bytes),
    );
    final bytes = Uint8List.fromList(answer.data!);
    if (!_isIt(bytes, hash)) throw const FormatException('A damaged file');
    // Written beside it first: a phone that is switched off now never leaves half a picture.
    final half = File('${file.path}.part');
    await half.parent.create(recursive: true);
    await half.writeAsBytes(bytes, flush: true);
    await half.rename(file.path);
    return bytes;
  }

  static bool _isIt(List<int> bytes, String hash) =>
      sha256.convert(bytes).toString() == hash;
}

/// Shows a picture of the [box].
@immutable
class BookPicture extends ImageProvider<BookPicture> {
  const BookPicture(this.box, this.hash);

  final PictureBox box;
  final String hash;

  @override
  Future<BookPicture> obtainKey(ImageConfiguration configuration) =>
      SynchronousFuture(this);

  @override
  ImageStreamCompleter loadImage(
    BookPicture key,
    ImageDecoderCallback decode,
  ) => MultiFrameImageStreamCompleter(codec: _load(decode), scale: 1);

  Future<ui.Codec> _load(ImageDecoderCallback decode) async {
    try {
      return await decode(
        await ui.ImmutableBuffer.fromUint8List(await box.read(hash)),
      );
    } on Object {
      // Forgotten, so that the next look tries again.
      scheduleMicrotask(() => PaintingBinding.instance.imageCache.evict(this));
      rethrow;
    }
  }

  @override
  bool operator ==(Object other) =>
      other is BookPicture && other.hash == hash && other.box == box;

  @override
  int get hashCode => hash.hashCode;
}
