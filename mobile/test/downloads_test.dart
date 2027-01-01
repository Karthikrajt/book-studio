import 'dart:io';
import 'dart:math';
import 'dart:typed_data';

import 'package:crypto/crypto.dart';
import 'package:drift/drift.dart' show Value;
import 'package:flutter_test/flutter_test.dart';
import 'package:kids/books/reader_screen.dart';
import 'package:kids/data/database.dart';
import 'package:kids/data/downloads.dart';
import 'package:kids/data/library.dart';
import 'package:kids/data/network.dart';
import 'package:kids/data/syncer.dart';
import 'package:kids/draw/artworks.dart';
import 'package:kids/draw/paper.dart';
import 'package:kids/listen/listen_screen.dart';
import 'package:material_ui/material_ui.dart';

import 'draw_test.dart' show rest;
import 'mine_test.dart' show drawing;
import 'support.dart';

/// A server with books that have files of their own.
class Shop {
  Shop({Directory? folder, KidsDatabase? database})
    : folder = folder ?? PretendLibrary.newFolder(),
      database = database ?? memoryDatabase() {
    again();
  }

  final books = PretendLibrary();
  final Directory folder;
  final KidsDatabase database;
  final network = PretendNetwork();
  late Library library;
  late Downloads downloads;
  Set<String> ofArtwork = {};

  /// As after a restart of the app.
  void again() {
    library = books.library(database: database, folder: folder);
    downloads = downloadsFor(
      database,
      library,
      folder,
      network,
      () async => ofArtwork,
    );
  }

  /// A book of [pages] pages and a voice, each file [kilo] KB large.
  Book add(String id, {int pages = 3, int kilo = 1}) {
    final dice = Random(id.hashCode);
    String file() {
      final bytes = Uint8List.fromList([
        for (var i = 0; i < kilo * 1024; i++) dice.nextInt(256),
      ]);
      final hash = '${sha256.convert(bytes)}';
      books.pictures[hash] = bytes;
      return hash;
    }

    Json picture() => {
      'small': file(),
      'large': file(),
      'width': 10,
      'height': 12,
    };
    final json = books.book(id, 'Book $id')
      ..['cover'] = picture()
      ..['pages'] = [
        for (var i = 1; i <= pages; i++)
          {'number': i, 'text': 'Page $i', 'picture': picture()},
      ]
      ..['voices'] = [
        {
          'id': 'v',
          'name': 'Mother',
          'clips': [
            for (var i = 1; i <= pages; i++) {'page': i, 'file': file()},
          ],
        },
      ]
      ..['bytes'] = (2 + pages * 3) * kilo * 1024;
    books.books.add(json);
    return Book.fromJson(json);
  }

  List<File> get files => [
    for (final kind in ['pictures', 'sounds'])
      if (Directory('${folder.path}/$kind') case final place
          when place.existsSync())
        ...place.listSync(recursive: true).whereType<File>(),
  ];

  Future<void> old(String path, int hours) =>
      (database.update(database.saved)..where((s) => s.key.equals(path))).write(
        SavedCompanion(
          savedAt: Value(DateTime.now().subtract(Duration(hours: hours))),
        ),
      );
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  group('A download', () {
    late Shop shop;
    setUp(() {
      shop = Shop();
      shop.books.books = [];
    });

    Future<void> want(Book book) async {
      await shop.downloads.add(book);
      await shop.downloads.go();
    }

    test('brings every file, and the book opens without a network', () async {
      final book = shop.add('a');
      await want(book);
      final here = shop.downloads.find('a')!;
      expect((here.progress, here.share), (Progress.ready, 1));
      expect(here.bytes, 8 * 1024); // The reader needs only the large ones.
      shop.books.online = false;
      for (final hash in book.pictures) {
        expect(await shop.library.pictures.read(hash), hasLength(1024));
      }
      for (final hash in book.sounds) {
        expect(await shop.library.pictures.sound(hash), isNotNull);
      }
      final one = shop.library.book('a');
      await one.refresh();
      expect(one.state.what!.name, 'Book a');
    });

    test('goes on after a hundred cuts and restarts', () async {
      final all = [shop.add('a', pages: 30), shop.add('b', pages: 30)];
      for (final book in all) {
        await shop.downloads.add(book);
      }
      final dice = Random(3);
      final own = shop.books.server.answers!;
      var cuts = 0;
      shop.books.server.answers = (request) {
        if (cuts < 100 && dice.nextInt(3) == 0) {
          cuts++;
          throw const SocketException('Cut');
        }
        return own(request);
      };
      var tries = 0;
      while (!await shop.downloads.go() ||
          shop.downloads.state.any((d) => d.progress != Progress.ready)) {
        expect(tries++, lessThan(400));
        if (tries % 10 == 0) {
          shop.again();
          await shop.downloads.start();
        }
      }
      expect(cuts, greaterThan(20));
      for (final file in shop.files) {
        expect(file.path, isNot(endsWith('.part')));
        final name = file.uri.pathSegments.last.split('.').first;
        expect('${sha256.convert(file.readAsBytesSync())}', name);
      }
      // No file came twice.
      final fetched = shop.books.asked.where((a) => a.startsWith('files/'));
      expect(fetched.toSet(), hasLength(fetched.length));
    });

    test('a damaged file is fetched again', () async {
      final book = shop.add('a');
      await shop.library.pictures.keepSounds(book.sounds);
      final file = shop.files.first..writeAsBytesSync([1, 2, 3]);
      await want(book);
      expect(file.lengthSync(), 1024);
    });

    test('waits for Wi-Fi, unless a grown-up allows mobile data', () async {
      shop.network.way = Way.mobile;
      final book = shop.add('a');
      await want(book);
      expect(shop.downloads.state.single.progress, Progress.waitsForWifi);
      expect(shop.files, isEmpty);
      await shop.downloads.setWifiOnly(false);
      await shop.downloads.go();
      expect(shop.downloads.state.single.progress, Progress.ready);
      shop.again();
      await shop.downloads.start();
      expect(shop.downloads.wifiOnly.value, isFalse);
    });

    test('a book the owner took out leaves the phone', () async {
      await want(shop.add('a'));
      await shop.database
          .update(shop.database.downloadTable)
          .write(
            DownloadTableCompanion(
              readyAt: Value(DateTime.now().subtract(const Duration(days: 2))),
            ),
          );
      shop.books.books.clear();
      await shop.downloads.go();
      expect(shop.downloads.state, isEmpty);
    });
  });

  group('The space', () {
    late Shop shop;
    setUp(() async {
      shop = Shop();
      shop.books.books = [];
      // One book of 1 MB each: 250 KB for each file.
      for (final id in ['a', 'b', 'c']) {
        final book = shop.add(id, pages: 10, kilo: 100);
        await shop.downloads.add(book);
        await shop.downloads.go();
      }
      await shop.old('/books/a', 30);
      await shop.old('/books/b', 50);
      await shop.old('/books/c', 2);
    });

    test('is made by the book nobody opened for the longest time', () async {
      shop.downloads.limit.value = 5;
      final books = [for (final b in shop.books.books) Book.fromJson(b)];
      shop.ofArtwork = {books[1].pages.first.picture.large};
      expect(shop.downloads.used.value, greaterThan(6 * 1000 * 1000));
      await shop.downloads.setLimit(5);
      expect({for (final d in shop.downloads.state) d.card.id}, {'a', 'c'});
      expect(shop.downloads.used.value, lessThan(5 * Downloads.mega));
      final box = shop.library.pictures;
      // The drawing below a picture of the child stays.
      expect(await box.has(shop.ofArtwork.single), isTrue);
      expect(await box.has(books[1].pages.last.picture.large), isFalse);
      expect(await box.has(books[0].pages.last.picture.large), isTrue);
    });

    test('a book larger than all of it says so', () async {
      await shop.downloads.setLimit(1);
      final large = shop.add('d', pages: 20, kilo: 100);
      await shop.downloads.add(large);
      await shop.downloads.go();
      expect(shop.downloads.find('d')!.progress, Progress.tooLarge);
      await shop.downloads.setLimit(100);
      await shop.downloads.go();
      expect(shop.downloads.find('d')!.progress, Progress.ready);
    });

    test('taking one off leaves what others need', () async {
      final a = Book.fromJson(shop.books.books.first);
      await shop.downloads.remove('a');
      expect(shop.downloads.find('a'), isNull);
      expect(await shop.library.pictures.has(a.cover.large), isFalse);
      expect(shop.files, hasLength(44));
      shop.ofArtwork = {
        Book.fromJson(shop.books.books.last).pages.first.picture.large,
      };
      await shop.downloads.removeAll();
      expect(shop.files, hasLength(1));
      expect(shop.downloads.state, isEmpty);
    });
  });

  test('a failure waits longer each time, and success starts anew', () async {
    expect(
      [for (var i = 1; i < 9; i++) Again.waitAfter(i).inMinutes],
      [1, 2, 4, 8, 16, 32, 60, 60],
    );
    var (times, well) = (0, false);
    final again = Again(() async {
      times++;
      return well;
    });
    await Future.wait([again.now(), again.now()]);
    expect(times, 1);
    well = true;
    await again.now();
    expect(times, 2);
    again.rest();
  });

  testWidgets('a book is read, heard and coloured in flight mode', (
    tester,
  ) async {
    await loadFonts();
    final shop = Shop();
    shop.books.books = [
      shop.books.book(
        'button',
        'The red button',
        voices: [
          {
            'id': 'v',
            'name': 'Mother',
            'clips': [
              {'page': 1, 'file': shop.books.pictures.keys.first},
              {'page': 2, 'file': shop.books.pictures.keys.first},
            ],
          },
        ],
      ),
      shop.books.book(
        'sea',
        'Under the sea',
        kind: 'colouring',
        pages: ['', ''],
        canColour: true,
      ),
    ];
    final works = Artworks(memoryDatabase(), () async => shop.folder);
    Future<void> open() async {
      await openApp(
        tester,
        library: shop.library,
        downloads: shop.downloads,
        artworks: works,
        still: true,
      );
      await rest(tester);
    }

    Future<void> go(String way) async {
      final app = tester.widget<MaterialApp>(find.byType(MaterialApp));
      (app.routerConfig! as dynamic).go(way);
      await rest(tester);
    }

    await open();
    for (final id in ['button', 'sea']) {
      await go('/');
      await go('/book/$id');
      final keep = find.textContaining('Keep on the phone');
      await tester.ensureVisible(keep);
      await tester.tap(keep);
      await rest(tester);
      await rest(tester);
      expect(find.text('On the phone'), findsOneWidget);
    }
    shop.books.online = false;
    shop.network.way = Way.none;
    shop.again();
    await tester.runAsync(shop.downloads.start);
    await tester.pumpWidget(const SizedBox());
    await open();
    expect(find.text('On this phone'), findsOneWidget);
    await go('/read/button');
    expect(find.byType(ReaderScreen), findsOneWidget);
    expect(find.textContaining('red button', findRichText: true), findsWidgets);
    await go('/hear/button');
    expect(find.byType(ListenScreen), findsOneWidget);
    await go('/canvas/sea/1');
    expect(find.byType(Paper), findsOneWidget);
  });

  for (final (size, scale, language) in [
    (const Size(320, 568), 2.0, 'ta'),
    (const Size(740, 360), 1.0, 'en'),
  ]) {
    testWidgets('a grown-up sees and frees space: $size in $language', (
      tester,
    ) async {
      await loadFonts();
      final shop = Shop();
      shop.books.books = [];
      final book = shop.add('a');
      await tester.runAsync(() async {
        await shop.downloads.add(book);
        await shop.downloads.go();
      });
      await openApp(
        tester,
        library: shop.library,
        downloads: shop.downloads,
        size: size,
        textScale: scale,
        language: language,
        still: true,
      );
      await tester.tap(find.byIcon(Icons.lock_rounded));
      await rest(tester);
      final sum = tester
          .widget<Text>(find.textContaining('×'))
          .data!
          .split(' × ')
          .map(int.parse);
      await tester.scrollUntilVisible(
        find.byType(TextField),
        100,
        scrollable: find.byType(Scrollable).first,
      );
      await tester.enterText(find.byType(TextField), '${sum.first * sum.last}');
      await tester.testTextInput.receiveAction(TextInputAction.done);
      await rest(tester);
      final way = find.byIcon(Icons.download_rounded);
      await tester.scrollUntilVisible(way, 200);
      await tester.ensureVisible(way);
      await tester.pumpAndSettle();
      await tester.tap(way);
      await rest(tester);
      final bin = find.byIcon(Icons.delete_outline_rounded);
      await tester.scrollUntilVisible(
        bin,
        200,
        scrollable: find.byType(Scrollable).first,
      );
      await tester.ensureVisible(bin);
      await tester.pumpAndSettle();
      await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
      await tester.tap(bin);
      await rest(tester);
      for (var i = 0; i < 20 && shop.files.length > 1; i++) {
        await settle(tester);
      }
      expect(shop.downloads.state, isEmpty);
      expect(shop.files.length, lessThan(2)); // The cover on a shelf.
    });
  }

  test('a picture of the child names the drawing below it', () async {
    final folder = PretendLibrary.newFolder();
    final works = Artworks(memoryDatabase(), () async => folder);
    await works.save(
      'free',
      drawing(1),
      thumb: Uint8List.fromList([1]),
      name: '',
    );
    await works.save(
      'page',
      const KeptPicture(Sheet(width: 1, height: 1, lines: 'l', map: 'm'), []),
      thumb: Uint8List.fromList([1]),
      name: '',
      book: 'b',
      page: 1,
    );
    await works.throwAway('page'); // It may come back.
    expect(await works.drawings(), {'l', 'm'});
  });
}
