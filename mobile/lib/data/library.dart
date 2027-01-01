import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_bloc/flutter_bloc.dart';

import 'database.dart';
import 'pictures.dart';
import '../play/game.dart';

typedef Json = Map<String, dynamic>;

enum BookKind {
  story,
  colouring,
  comic;

  /// Null: a kind this app is too old for. Such a book isn't shown.
  static BookKind? of(Object? word) => values.asNameMap()[word];
}

/// What a list shows of a book.
class BookCard {
  const BookCard(this.id, this.kind, this.name, this.cover);

  BookCard.of(Book book)
    : this(book.id, book.kind, book.name, book.cover.small);

  final String id, name, cover;
  final BookKind kind;

  static List<BookCard> list(Object? books) => [
    for (final book in books as List)
      if (book case {
        'id': final String id,
        'kind': final Object kind,
        'name': final String name,
        'cover': final String cover,
      })
        if (BookKind.of(kind) case final known?)
          BookCard(id, known, name, cover),
  ];
}

class BookRow {
  const BookRow(this.key, this.books);

  final String key;
  final List<BookCard> books;

  static List<BookRow> list(Json json) => [
    for (final row in json['rows'] as List)
      if (row case {'key': final String key, 'books': final Object books})
        BookRow(key, BookCard.list(books)),
  ];
}

class BookList {
  const BookList(this.books, {required this.more, this.pages = 1});

  factory BookList.fromJson(Json json) =>
      BookList(BookCard.list(json['books']), more: json['more'] == true);

  final List<BookCard> books;
  final bool more;
  final int pages;
}

class PagePicture {
  const PagePicture(this.small, this.large, this.shape);

  PagePicture.fromJson(Json json)
    : small = json['small'] as String,
      large = json['large'] as String,
      shape = (json['width'] as num) / (json['height'] as num);

  final String small, large;

  /// Width by height.
  final double shape;
}

enum SpotKind { speak, move, find, go }

/// A place on a picture that answers a touch. Places and sizes are shares of the picture.
class Spot {
  const Spot(
    this.x,
    this.y,
    this.r,
    this.kind,
    this.label,
    this.say,
    this.page,
  );

  /// Null: a kind this app is too old for.
  static Spot? of(Json json) =>
      switch (SpotKind.values.asNameMap()[json['kind']]) {
        final kind? => Spot(
          (json['x'] as num).toDouble(),
          (json['y'] as num).toDouble(),
          (json['r'] as num).toDouble(),
          kind,
          json['label'] as String,
          json['say'] as String?,
          json['page'] as int?,
        ),
        null => null,
      };

  final double x, y, r;
  final SpotKind kind;
  final String label;
  final String? say;
  final int? page;
}

/// What it takes to colour a page: its lines, and the map of its areas.
class Drawing {
  Drawing.fromJson(Json json)
    : lines = json['lines'] as String,
      map = json['map'] as String,
      width = json['width'] as int,
      height = json['height'] as int;

  final String lines, map;
  final int width, height;
}

class BookPage {
  BookPage.fromJson(Json json)
    : number = json['number'] as int,
      heading = json['heading'] as String?,
      text = json['text'] as String,
      pictureOnly = json['layout'] == 'pictureonly',
      motion = json['motion'] as String?,
      spots = [
        for (final spot in json['spots'] as List? ?? const [])
          ?Spot.of(spot as Json),
      ],
      drawing = switch (json['drawing']) {
        final Json drawing => Drawing.fromJson(drawing),
        _ => null,
      },
      picture = PagePicture.fromJson(json['picture'] as Json);

  /// What is read aloud, the same as in the studio.
  late final words = '${heading ?? ''}\n$text'.trim();

  final int number;
  final String? heading;
  final String text;
  final bool pictureOnly;

  /// How the picture moves when the page opens. A movement this app doesn't know is none.
  final String? motion;
  final List<Spot> spots;

  /// Only on a page to colour.
  final Drawing? drawing;
  final PagePicture picture;
}

/// Somebody who reads a book aloud: a sound for each page with words.
class Voice {
  Voice.fromJson(Json json)
    : id = json['id'] as String,
      name = json['name'] as String,
      ai = json['ai'] == true,
      clips = {
        for (final clip in json['clips'] as List)
          if (clip case {'page': final int page, 'file': final String file})
            page: file,
      };

  final String id, name;
  final bool ai;
  final Map<int, String> clips;
}

/// One fixed copy of a book, as the owner published it.
class Book {
  Book.fromJson(Json json)
    : id = json['id'] as String,
      release = json['release'] as int,
      kind = BookKind.of(json['kind'])!,
      name = json['name'] as String,
      blurb = json['blurb'] as String,
      language = json['language'] as String,
      ageFrom = json['ageFrom'] as int,
      ageTo = json['ageTo'] as int,
      ai = json['ai'] as String,
      languages = {
        for (final other in json['languages'] as List)
          if (other case {
            'language': final String language,
            'id': final String id,
          })
            language: id,
      },
      cover = PagePicture.fromJson(json['cover'] as Json),
      voices = [
        for (final voice in json['voices'] as List? ?? const [])
          Voice.fromJson(voice as Json),
      ],
      music = json['music'] as String?,
      bytes = json['bytes'] as int? ?? 0,
      pages = [
        for (final page in json['pages'] as List)
          BookPage.fromJson(page as Json),
      ];

  final String id, name, blurb, language, ai;
  final int release, ageFrom, ageTo;

  /// Of all its files, as the server counts them.
  final int bytes;
  final BookKind kind;
  final PagePicture cover;
  final List<BookPage> pages;
  final List<Voice> voices;

  /// A sound that plays quietly below the voice.
  final String? music;

  bool get hasWords =>
      kind != BookKind.colouring && pages.any((p) => p.words.isNotEmpty);

  Iterable<String> get sounds => [
    for (final voice in voices) ...voice.clips.values,
    ?music,
  ];

  /// The same book in other languages.
  final Map<String, String> languages;

  bool get canColour => pages.any((p) => p.drawing != null);

  /// Everything the reader or the canvas shows.
  Iterable<String> get pictures sync* {
    yield cover.large;
    for (final page in pages) {
      if (page.drawing case final drawing?) {
        yield page.picture.small;
        yield drawing.lines;
        yield drawing.map;
      } else {
        yield page.picture.large;
      }
    }
  }
}

/// What a screen knows: [what] may be from an earlier day while the server is asked.
class Shown<T> {
  const Shown({this.what, this.offline = false, this.gone = false});

  final T? what;

  /// The server couldn't be asked.
  final bool offline;

  /// The owner took it out of the app.
  final bool gone;
}

/// An answer of the server that is kept on the phone: the kept one shows at once, a newer one takes its place.
class Kept<T> extends Cubit<Shown<T>> {
  Kept(this._library, this._path, this._read, {this.looks = true})
    : super(Shown<T>());

  final Library _library;
  final String _path;
  final T Function(Json) _read;

  /// Somebody looks at it. What nobody looked at for the longest time leaves the phone first.
  final bool looks;
  String? _tag;
  DateTime? _askedAt;
  Future<void>? _asking;

  /// Asks again, unless that was less than five minutes ago: a book the owner takes out is gone by then.
  Future<void> refresh({bool now = false}) {
    final last = _askedAt;
    if (!now && last != null && DateTime.now().difference(last).inMinutes < 5) {
      return Future.value();
    }
    return _asking ??= _ask().whenComplete(() {
      _asking = null;
    });
  }

  Future<void> _ask() async {
    if (state.what == null) {
      if (await _library._database.read(_path) case final kept?) {
        final Json all = jsonDecode(kept) as Json;
        if (_try(all['body'] as String) case final what?) {
          _tag = all['tag'] as String?;
          if (looks) await _library._database.touch(_path);
          _show(Shown(what: what));
        }
      }
    }
    try {
      final answer = await _library._server.get<String>(
        _path,
        options: Options(
          responseType: ResponseType.plain,
          headers: {'If-None-Match': ?_tag},
          validateStatus: (status) => status == 200 || status == 304,
        ),
      );
      if (answer.statusCode == 200) {
        final body = answer.data ?? '';
        final what = _try(body);
        // Some networks answer with their own sign-in page.
        if (what == null) return _show(Shown(what: state.what, offline: true));
        // A picture that can't be had leaves the old copy, and doesn't mean that the book is gone.
        if (!await arrived(state.what, what)) {
          return _show(Shown(what: state.what));
        }
        _tag = answer.headers.value('etag');
        if (keeps) {
          await _library._database.write(
            _path,
            jsonEncode({'tag': _tag, 'body': body}),
          );
        }
        _show(Shown(what: what));
      } else {
        _show(Shown(what: state.what));
      }
      _askedAt = DateTime.now();
    } on DioException catch (problem) {
      if (problem.response?.statusCode == 404) {
        await _library._database.forget(_path);
        _show(Shown(gone: true));
      } else {
        _show(Shown(what: state.what, offline: true));
      }
    } on Exception {
      // No space left on the phone, for example. What is there stays.
      _show(Shown(what: state.what, offline: true));
    }
  }

  /// Whether the answer stays on the phone.
  bool get keeps => true;

  /// Before something new takes the place of the old. False: the old one stays for now.
  Future<bool> arrived(T? old, T fresh) async => true;

  void _show(Shown<T> shown) {
    if (!isClosed) emit(shown);
  }

  T? _try(String body) {
    try {
      return _read(jsonDecode(body) as Json);
    } on FormatException {
      return null;
    } on TypeError {
      return null; // An answer of another shape.
    }
  }
}

/// One kind of books, page after page. Only the first page is kept for a day without a network.
class BooksOfAKind extends Kept<BookList> {
  BooksOfAKind(
    Library library,
    String kind, {
    int? age,
    String words = '',
    bool voice = false,
  }) : _searches = words.isNotEmpty,
       super(
         library,
         Uri(
           path: '/books',
           queryParameters: {
             'kind': kind,
             if (voice) 'voice': 'true',
             if (age != null) 'age': '$age',
             if (words.isNotEmpty) 'q': words,
           },
         ).toString(),
         BookList.fromJson,
       );

  final bool _searches;

  @override
  bool get keeps => !_searches;
  bool _busy = false;

  Future<void> more() async {
    final now = state.what;
    if (_busy || now == null || !now.more) return;
    _busy = true;
    try {
      final answer = await _library._server.get<String>(
        '$_path&page=${now.pages + 1}',
        options: Options(responseType: ResponseType.plain),
      );
      final next = _try(answer.data ?? '');
      // The first page may have come anew meanwhile; then the child scrolls on from there.
      if (next == null || state.what != now) return;
      final here = {for (final book in now.books) book.id};
      _show(
        Shown(
          what: BookList(
            [...now.books, ...next.books.where((b) => !here.contains(b.id))],
            more: next.more,
            pages: now.pages + 1,
          ),
        ),
      );
    } on DioException {
      _show(Shown(what: now, offline: true));
    } finally {
      _busy = false;
    }
  }
}

class OneBook extends Kept<Book> {
  OneBook(Library library, String id, {super.looks})
    : super(library, '/books/$id', Book.fromJson);

  /// A book that is wholly on the phone is only replaced by one that is too. Until then the old one stays readable.
  @override
  Future<bool> arrived(Book? old, Book fresh) async {
    if (old == null || old.release == fresh.release) return true;
    final pictures = _library.pictures;
    for (final hash in old.pictures) {
      if (!await pictures.has(hash)) return true;
    }
    try {
      await pictures.keep(fresh.pictures);
      return true;
    } on Exception {
      return false;
    }
  }
}

/// The books of the app.
class Library {
  Library(this._database, this._server, this.pictures);

  final KidsDatabase _database;
  final Dio _server;
  final PictureBox pictures;

  late final home = Kept(this, '/home', BookRow.list);
  late final stories = BooksOfAKind(this, 'story');
  late final recorded = BooksOfAKind(this, 'story', voice: true);
  late final colouring = BooksOfAKind(this, 'colouring');

  /// Books for an age, or with these words in their name.
  BooksOfAKind some(
    String kind, {
    int? age,
    String words = '',
    bool voice = false,
  }) => BooksOfAKind(this, kind, age: age, words: words, voice: voice);

  late final games = Kept(
    this,
    '/activities',
    (Json json) => GameCard.list(json['games']),
  );
  Kept<Game> game(String id, {bool looks = true}) =>
      Kept(this, '/activities/$id', Game.fromJson, looks: looks);

  OneBook book(String id, {bool looks = true}) =>
      OneBook(this, id, looks: looks);
}
