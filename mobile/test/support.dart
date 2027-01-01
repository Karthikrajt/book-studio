import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'dart:typed_data' show BytesBuilder;

import 'package:crypto/crypto.dart';
import 'package:dio/dio.dart';
import 'package:drift/drift.dart' show driftRuntimeOptions;
import 'package:drift/native.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:kids/ads/ads.dart';
import 'package:kids/app.dart';
import 'package:kids/data/badges.dart';
import 'package:kids/data/database.dart';
import 'package:kids/data/downloads.dart';
import 'package:kids/data/library.dart';
import 'package:kids/data/my_shelf.dart';
import 'package:kids/data/network.dart';
import 'package:kids/data/pictures.dart';
import 'package:kids/data/remote_settings.dart';
import 'package:kids/data/session.dart';
import 'package:kids/data/space.dart';
import 'package:kids/draw/artworks.dart';
import 'package:kids/listen/ears.dart';
import 'package:kids/listen/listening.dart';
import 'package:kids/listen/teller.dart';
import 'package:kids/play/my_games.dart';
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
  Artworks? artworks,
  MyGames? games,
  Badges? badges,
  Downloads? downloads,
  AdSource? ads,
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
  final folder = PretendLibrary.newFolder();
  final books = library ?? PretendLibrary().library();
  final mine = shelf ?? MyShelf(memoryDatabase(), PretendServer().dio);
  final own = artworks ?? Artworks(memoryDatabase(), () async => folder);
  final played = games ?? MyGames(memoryDatabase());
  final rules =
      settings ?? SettingsCubit(memoryDatabase(), PretendServer().dio);
  final network = PretendNetwork();
  await tester.pumpWidget(
    KidsApp(
      settings: rules,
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
      artworks: own,
      games: played,
      network: network,
      ads: Ads(ads ?? PretendAds()),
      downloads:
          downloads ?? downloadsFor(memoryDatabase(), books, folder, network),
      badges: badges ?? Badges(memoryDatabase(), rules, mine, own, played),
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

/// Waits until something is true, however slow this computer is. A phone writes pictures in its own time.
Future<void> until(WidgetTester tester, bool Function() what) async {
  for (var i = 0; i < 200 && !what(); i++) {
    await settle(tester);
  }
  expect(what(), isTrue);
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
  Future<void> say(String text, String language) async =>
      said.add('says: $text');
  @override
  Future<void> ding(Ding sound) async => said.add(sound.name);
  @override
  Future<void> hushSaying() async {}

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

/// A picture file whose dots [color] tells, as red, green and blue.
Uint8List png(int width, int height, int Function(int x, int y) color) {
  final out = BytesBuilder()
    ..add([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
  void part(String name, List<int> data) {
    final all = [...name.codeUnits, ...data];
    var crc = 0xFFFFFFFF;
    for (final byte in all) {
      crc ^= byte;
      for (var i = 0; i < 8; i++) {
        crc = crc & 1 == 1 ? crc >> 1 ^ 0xEDB88320 : crc >> 1;
      }
    }
    final number = ByteData(4)..setUint32(0, data.length);
    out
      ..add(number.buffer.asUint8List().toList())
      ..add(all);
    number.setUint32(0, crc ^ 0xFFFFFFFF);
    out.add(number.buffer.asUint8List());
  }

  final head = ByteData(13)
    ..setUint32(0, width)
    ..setUint32(4, height)
    ..setUint8(8, 8)
    ..setUint8(9, 2);
  part('IHDR', head.buffer.asUint8List());
  part(
    'IDAT',
    zlib.encode([
      for (var y = 0; y < height; y++) ...[
        0,
        for (var x = 0; x < width; x++) ...[
          color(x, y) >> 16 & 255,
          color(x, y) >> 8 & 255,
          color(x, y) & 255,
        ],
      ],
    ]),
  );
  part('IEND', const []);
  return out.toBytes();
}

/// A page to colour, 100 by 120: a line down the middle, left of it area 1 and right of it area 2.
final linesFile = png(100, 120, (x, _) => x == 49 || x == 50 ? 0 : 0xFFFFFF);
final mapFile = png(100, 120, (x, _) => (x < 50 ? 1 : 2) << 8);

/// A server with books. The app's own pictures stand in for the books' pages.
class PretendLibrary {
  PretendLibrary({this.books = const []}) {
    server.answers = _answer;
    for (final name in ['brothers', 'friend-girl', 'ny-land']) {
      final bytes = File('assets/pictures/$name.webp').readAsBytesSync();
      pictures['${sha256.convert(bytes)}'] = bytes;
    }
    for (final bytes in [linesFile, mapFile]) {
      pictures['${sha256.convert(bytes)}'] = bytes;
    }
  }

  final server = PretendServer();
  final pictures = <String, Uint8List>{};
  final asked = <String>[];
  List<Json> books;
  List<Json> games = [];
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
    bool canColour = false,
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
          {
            'number': i + 1,
            'text': text,
            'picture': picture(i + 1),
            if (canColour)
              'drawing': {
                'lines': '${sha256.convert(linesFile)}',
                'map': '${sha256.convert(mapFile)}',
                'width': 100,
                'height': 120,
                'areas': 2,
              },
          },
      ],
      'bytes': 1,
    };
  }

  Json picture(int i) => {
    'small': pictures.keys.elementAt(i % 3),
    'large': pictures.keys.elementAt(i % 3),
    'width': 1000,
    'height': 1200,
  };

  /// A game as the server tells it. [own] is what its kind needs.
  Json game(String id, String kind, [Json own = const {}]) => {
    'id': id,
    'kind': kind,
    'name': 'The $kind game',
    'language': 'English',
    'ageFrom': 3,
    'ageTo': 8,
    'books': <String>[],
    'across': 2,
    'level': 1,
    'rounds': 3,
    'picture': null,
    'things': <Object>[],
    'questions': <Object>[],
    'places': <String>[],
    'spots': <Object>[],
    'games': <Object>[],
    ...own,
  };

  (int, Object?) _answer(RequestOptions request) {
    if (!online) throw const SocketException('No network');
    asked.add(
      '${request.uri.pathSegments.skip(3).join('/')}?${request.uri.query}',
    );
    final query = request.uri.queryParameters;
    List<Json> cards(Iterable<Json> from) => [
      for (final book in from)
        {
          for (final key in const [
            'id',
            'kind',
            'name',
            'language',
            'ageFrom',
            'ageTo',
          ])
            key: book[key],
          'cover': (book['cover'] as Json)['small'],
        },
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
      ['activities'] => {
        'games': [
          for (final g in games) {...g, 'picture': null},
        ],
      },
      ['activities', final id] => games.where((g) => g['id'] == id).firstOrNull,
      ['files', final hash] => pictures[hash],
      _ => null,
    };
    if (body == null) return (404, {'code': 'gone'});
    final tag = '"${sha256.convert(utf8.encode(jsonEncode(body)))}"';
    return request.headers['If-None-Match'] == tag ? (304, null) : (200, body);
  }
}

/// The badges of a phone with this shelf and these games.
Future<Badges> badgesFor(
  MyShelf shelf,
  MyGames games, [
  Artworks? works,
]) async {
  final badges = Badges(
    memoryDatabase(),
    SettingsCubit(memoryDatabase(), PretendServer().dio),
    shelf,
    works ?? Artworks(memoryDatabase(), () async => PretendLibrary.newFolder()),
    games,
  );
  await badges.start();
  return badges;
}

class PretendNetwork implements Network {
  PretendNetwork([this.way = Way.wifi]);

  Way way;
  final _changes = StreamController<Way>.broadcast();

  void become(Way way) => _changes.add(this.way = way);

  @override
  Future<Way> now() async => way;
  @override
  Stream<Way> get changes => _changes.stream;
}

Downloads downloadsFor(
  KidsDatabase database,
  Library library,
  Directory folder,
  Network network, [
  Future<Set<String>> Function()? ofArtwork,
]) => Downloads(
  database,
  library,
  network,
  Space(database, () async => folder, ofArtwork ?? () async => const {}),
);

/// Ads without Google. [fails] is a phone without a network, or one that blocks ads.
class PretendAds implements AdSource {
  PretendAds({this.fails = false});

  bool fails;
  final asked = <AdSpot>[];
  int shown = 0;

  @override
  Future<ReadyAd?> load(AdSpot spot) async {
    asked.add(spot);
    if (fails) throw const SocketException('No network');
    shown++;
    return ReadyAd(
      const ColoredBox(key: ValueKey('an ad'), color: Color(0xFF00FF00)),
      const Size(320, 50),
      () => shown--,
    );
  }
}

/// One game of each kind, and one of a kind this app doesn't know.
List<Json> everyGame(PretendLibrary server) {
  Json things(int count) => {
    'things': [
      for (var i = 0; i < count; i++)
        {'word': 'Bear $i', 'picture': server.picture(i), 'place': i % 2},
    ],
  };
  return [
    server.game('jigsaw', 'jigsaw', {'picture': server.picture(0)}),
    server.game('pictures', 'pictures', things(3)),
    server.game('words', 'words', things(3)),
    server.game('memory', 'memory', things(2)),
    server.game('quiz', 'quiz', {
      'questions': [
        {
          'text': 'Who sleeps all winter?',
          'answers': ['The bear', 'The cow', 'The fish'],
          'picture': server.picture(1),
        },
      ],
    }),
    for (final kind in ['counting', 'numbers', 'letters', 'shapes', 'colours'])
      server.game(kind, kind),
    server.game('hidden', 'hidden', {
      'picture': server.picture(0),
      'spots': [
        {'x': .3, 'y': .3, 'r': .1, 'label': 'Button'},
        {'x': .7, 'y': .7, 'r': .1, 'label': 'Spoon'},
      ],
    }),
    server.game('maze', 'maze'),
    server.game('sort', 'sort', {
      ...things(4),
      'places': ['In the sea', 'On land'],
    }),
    server.game('later', 'dancing'),
    server.game('challenge', 'challenge', {
      'games': [
        {'id': 'hidden', 'kind': 'hidden', 'name': 'x'},
        {'id': 'pictures', 'kind': 'pictures', 'name': 'y'},
      ],
    }),
  ];
}
