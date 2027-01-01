import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:crypto/crypto.dart';
import 'package:dio/dio.dart';
import 'package:drift/drift.dart' show driftRuntimeOptions;
import 'package:drift/native.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:kids/app.dart';
import 'package:kids/data/database.dart';
import 'package:kids/data/library.dart';
import 'package:kids/data/my_shelf.dart';
import 'package:kids/data/pictures.dart';
import 'package:kids/data/remote_settings.dart';
import 'package:kids/data/session.dart';
import 'package:kids/listen/ears.dart';
import 'package:kids/listen/listening.dart';
import 'package:kids/listen/teller.dart';
import 'package:material_ui/material_ui.dart';

/// Loads the app's real fonts, so that widths and heights in tests are true.
Future<void> loadFonts() async {
  const files = {
    'Fredoka': ['Fredoka-SemiBold'],
    'Nunito': ['Nunito-Regular', 'Nunito-Bold'],
    'NotoSansTamil': ['NotoSansTamil-Regular', 'NotoSansTamil-Bold'],
  };
  for (final MapEntry(:key, :value) in files.entries) {
    final loader = FontLoader(key);
    for (final file in value) {
      final bytes = File('assets/fonts/$file.ttf').readAsBytesSync();
      loader.addFont(Future.value(ByteData.sublistView(bytes)));
    }
    await loader.load();
  }
}

/// Opens the app on a phone or tablet of this size.
Future<void> openApp(
  WidgetTester tester, {
  Size size = const Size(360, 740),
  String language = 'en',
  double textScale = 1,
  bool still = false,
  SettingsCubit? settings,
  SessionCubit? session,
  Library? library,
  MyShelf? shelf,
  Ears? ears,
}) async {
  tester.view
    ..devicePixelRatio = 1
    ..physicalSize = size;
  tester.platformDispatcher
    ..textScaleFactorTestValue = textScale
    ..accessibilityFeaturesTestValue = FakeAccessibilityFeatures(
      disableAnimations: still,
    );
  addTearDown(tester.view.reset);
  addTearDown(tester.platformDispatcher.clearAllTestValues);
  final books = library ?? PretendLibrary().library();
  final mine = shelf ?? MyShelf(memoryDatabase(), PretendServer().dio);
  await tester.pumpWidget(
    KidsApp(
      settings:
          settings ?? SettingsCubit(memoryDatabase(), PretendServer().dio),
      session:
          session ??
          SessionCubit(PretendServer().dio, PretendGoogle(), PretendKeyBox()),
      library: books,
      shelf: mine,
      player: ListenPlayer(
        memoryDatabase(),
        books,
        mine,
        ears ?? PretendEars(),
      ),
      locale: Locale(language),
    ),
  );
  await settle(tester);
}

/// The pretend server, the files and the pictures need real time, not the test's.
Future<void> settle(WidgetTester tester) async {
  for (var i = 0; i < 4; i++) {
    await tester.runAsync(
      () => Future<void>.delayed(const Duration(milliseconds: 15)),
    );
    await tester.pump();
  }
  await tester.pumpAndSettle();
}

KidsDatabase memoryDatabase() {
  driftRuntimeOptions.dontWarnAboutMultipleDatabases = true;
  final database = KidsDatabase(NativeDatabase.memory());
  addTearDown(database.close);
  return database;
}

/// Answers like Book Studio. With no [answer] there is no network.
class PretendServer implements HttpClientAdapter {
  PretendServer([this.answer]) {
    dio.httpClientAdapter = this;
  }

  final dio = Dio(BaseOptions(baseUrl: 'https://server.test/api/mobile/v1'));
  String? answer;

  /// Another way to answer: a status and a body for each request.
  (int, Object?) Function(RequestOptions)? answers;
  int asked = 0;

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    asked++;
    if (answers case final own?) {
      final (status, body) = own(options);
      if (body is Uint8List) return ResponseBody.fromBytes(body, status);
      return ResponseBody.fromString(
        jsonEncode(body),
        status,
        headers: {
          'content-type': ['application/json'],
          'etag': ['"${sha256.convert(utf8.encode(jsonEncode(body)))}"'],
        },
      );
    }
    final text = answer;
    if (text == null) throw const SocketException('No network');
    return ResponseBody.fromString(text, 200);
  }

  @override
  void close({bool force = false}) {}
}

class PretendGoogle implements GoogleDoor {
  Statement? statement = (idToken: 'a.b.c', nonce: 'n');

  @override
  Future<Statement?> ask(String clientId) async => statement;
}

class PretendKeyBox implements KeyBox {
  PretendKeyBox([this.kept]);

  String? kept;

  @override
  Future<String?> read() async => kept;

  @override
  Future<void> write(String? text) async => kept = text;
}

/// Reads nothing aloud, but remembers what it was asked. A page is over when the test says so.
class PretendEars implements Ears, Teller {
  PretendEars({this.languages = const {'English'}});

  final Set<String> languages;
  final said = <String>[];
  final volumes = <double>[];
  bool silent = true, broken = false, free = true;
  Voice? voice;
  double times = 1, musicShare = 0;
  File? playing;
  VoidCallback? hush;
  Completer<bool>? _page;

  void pageIsOver() {
    final page = _page;
    _page = null;
    page?.complete(true);
  }

  @override
  final ValueNotifier<Span?> word = ValueNotifier(null);

  @override
  Teller recorded(Voice voice) => this..voice = voice;
  @override
  Teller get phone => this..voice = null;
  @override
  Future<bool> phoneSpeaks(String language) async =>
      languages.contains(language);

  @override
  Future<bool> tell(Book book, BookPage page) {
    if (broken) throw const SocketException('No network');
    said.add('${voice?.name ?? 'phone'}: ${page.words}');
    return (_page = Completer()).future;
  }

  @override
  Future<void> pause() async {
    final page = _page;
    _page = null;
    page?.complete(false);
  }

  @override
  void forget() => said.add('from the start');
  @override
  Future<void> speed(double times) async => this.times = times;
  @override
  Future<void> volume(double share) async => volumes.add(share);

  @override
  Future<bool> begin(ListenPlayer player, {required VoidCallback hush}) async {
    this.hush = hush;
    silent = !free;
    return free;
  }

  @override
  Future<void> end() async => silent = true;
  @override
  Future<void> music(File sound) async => playing = sound;
  @override
  Future<void> musicVolume(double share) async => musicShare = share;
  @override
  Future<void> stopMusic() async => playing = null;
}

/// A server with books. The app's own pictures stand in for the books' pages.
class PretendLibrary {
  PretendLibrary({this.books = const []}) {
    server.answers = _answer;
    for (final name in ['brothers', 'friend-girl', 'ny-land']) {
      final bytes = File('assets/pictures/$name.webp').readAsBytesSync();
      pictures['${sha256.convert(bytes)}'] = bytes;
    }
  }

  final server = PretendServer();
  final pictures = <String, Uint8List>{};
  final asked = <String>[];
  List<Json> books;
  bool online = true;

  Library library({KidsDatabase? database, Directory? folder}) {
    final place = folder ?? newFolder();
    return Library(
      database ?? memoryDatabase(),
      server.dio,
      PictureBox(server.dio, () async => place),
    );
  }

  static Directory newFolder() {
    final folder = Directory.systemTemp.createTempSync('kids');
    addTearDown(() => folder.deleteSync(recursive: true));
    return folder;
  }

  Json book(
    String id,
    String name, {
    String kind = 'story',
    int release = 1,
    List<Json> voices = const [],
    String? music,
    List<String> pages = const ['Ruva lost a red button.', 'They looked.'],
  }) {
    Json picture(int i) => {
      'small': pictures.keys.elementAt(i % 3),
      'large': pictures.keys.elementAt(i % 3),
      'width': 1000,
      'height': 1200,
    };
    return {
      'id': id,
      'release': release,
      'kind': kind,
      'name': name,
      'blurb': 'Two brothers look twice.',
      'language': 'English',
      'ageFrom': 3,
      'ageTo': 6,
      'languages': <Object>[],
      'ai': 'Made with the help of AI.',
      'cover': picture(0),
      'voices': voices,
      'music': music,
      'pages': [
        for (final (i, text) in pages.indexed)
          {'number': i + 1, 'text': text, 'picture': picture(i + 1)},
      ],
      'bytes': 1,
    };
  }

  (int, Object?) _answer(RequestOptions request) {
    if (!online) throw const SocketException('No network');
    asked.add(
      '${request.uri.pathSegments.skip(3).join('/')}?${request.uri.query}',
    );
    final query = request.uri.queryParameters;
    List<Json> cards(Iterable<Json> from) => [
      for (final book in from)
        {...book, 'cover': (book['cover'] as Json)['small']},
    ];
    bool ofKind(Json book, String? kind) =>
        (book['kind'] == 'colouring') == (kind == 'colouring');
    final body = switch (request.uri.pathSegments.skip(3).toList()) {
      ['home'] => {
        'rows': [
          if (books.isNotEmpty) {'key': 'new', 'books': cards(books)},
          {'key': 'a_row_of_later', 'books': cards(books)},
        ],
      },
      ['books'] => () {
        final page = int.parse(query['page'] ?? '1');
        final all = books
            .where((b) => ofKind(b, query['kind']))
            .where(
              (b) => query['voice'] == null || (b['voices'] as List).isNotEmpty,
            )
            .where(
              (b) => '${b['name']}'.toLowerCase().contains(query['q'] ?? ''),
            )
            .where((b) => int.parse(query['age'] ?? '4') <= (b['ageTo'] as int))
            .toList();
        return {
          'books': cards(all.skip((page - 1) * 24).take(24)),
          'page': page,
          'more': all.length > page * 24,
        };
      }(),
      ['books', final id] => books.where((b) => b['id'] == id).firstOrNull,
      ['files', final hash] => pictures[hash],
      _ => null,
    };
    if (body == null) return (404, {'code': 'gone'});
    final tag = '"${sha256.convert(utf8.encode(jsonEncode(body)))}"';
    return request.headers['If-None-Match'] == tag ? (304, null) : (200, body);
  }
}
