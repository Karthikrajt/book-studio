import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:kids/books/reader_screen.dart';
import 'package:kids/books/shelf.dart';
import 'package:kids/data/library.dart';
import 'package:kids/parts/part.dart';
import 'package:material_ui/material_ui.dart';

import 'support.dart';

Future<void> touch(WidgetTester tester, Finder it) async {
  await tester.ensureVisible(it);
  await tester.pump();
  await tester.tap(it);
  await settle(tester);
}

void main() {
  setUpAll(loadFonts);

  late PretendLibrary server;
  setUp(() {
    server = PretendLibrary();
    server.books = [
      server.book('button', 'The Button under the Mango Tree'),
      server.book('sea', 'Under the Sea', kind: 'colouring', pages: ['', '']),
    ];
  });

  group('what is on the phone', () {
    test(
      'shows at once the next time, and "nothing new" costs nothing',
      () async {
        final database = memoryDatabase();
        await server.library(database: database).home.refresh();

        final later = server.library(database: database).home;
        final seen = <int?>[];
        later.stream.listen((s) => seen.add(s.what?.first.books.length));
        await later.refresh();
        await pumpEventQueue();
        expect(seen, [2, 2], reason: 'first the kept one, then the answer 304');

        server.online = false;
        final offline = server.library(database: database).home;
        await offline.refresh();
        expect(offline.state.offline, isTrue);
        expect(
          offline.state.what!.first.books.first.name,
          startsWith('The Button'),
        );
      },
    );

    test('a book taken out is gone, also from the phone', () async {
      final database = memoryDatabase();
      await server.library(database: database).book('button').refresh();
      server.books = [];
      final book = server.library(database: database).book('button');
      await book.refresh();
      expect(book.state.gone, isTrue);
      expect(book.state.what, isNull);
      expect(await database.read('/books/button'), isNull);
    });

    test(
      'a new copy takes the place of the old one only when it is whole',
      () async {
        final database = memoryDatabase();
        final folder = PretendLibrary.newFolder();
        final library = server.library(database: database, folder: folder);
        final first = library.book('button');
        await first.refresh();
        await library.pictures.keep(first.state.what!.pictures);

        // The next copy has a picture that can't be had.
        server.books = [
          server.book('button', 'The Blue Button', release: 2)
            ..['cover'] = {
              'small': 'a' * 64,
              'large': 'a' * 64,
              'width': 1,
              'height': 1,
            },
        ];
        final second = library.book('button');
        await second.refresh();
        expect(second.state.what!.release, 1);

        server.books = [server.book('button', 'The Blue Button', release: 2)];
        await second.refresh(now: true);
        expect(second.state.what!.release, 2);
      },
    );

    test(
      'a damaged picture is never kept, and a strange name opens no file',
      () async {
        final pictures = server.library().pictures;
        server.pictures['b' * 64] = server.pictures.values.first;
        await expectLater(pictures.read('b' * 64), throwsFormatException);
        expect(await pictures.has('b' * 64), isFalse);
        await expectLater(pictures.read('../../secret'), throwsFormatException);
      },
    );

    test('a damaged file on the phone is fetched again', () async {
      final folder = PretendLibrary.newFolder();
      final pictures = server.library(folder: folder).pictures;
      final hash = server.pictures.keys.first;
      await pictures.read(hash);
      File('${folder.path}/pictures/${hash.substring(0, 2)}/$hash.webp')
          .writeAsBytesSync([1, 2, 3]);
      expect(await pictures.read(hash), server.pictures[hash]);
    });

    test('long lists come page by page, each book once', () async {
      server.books = [
        for (var i = 0; i < 50; i++) server.book('$i', 'Book $i'),
      ];
      final stories = server.library().stories;
      await stories.refresh();
      expect(stories.state.what!.books, hasLength(24));
      await stories.more();
      await stories.more();
      await stories.more();
      expect(stories.state.what!.books, hasLength(50));
      expect(stories.state.what!.more, isFalse);
    });

    test('a kind of book this app is too old for is left out', () {
      final cards = BookCard.list([
        server.book('x', 'X', kind: 'hologram')..['cover'] = '',
        server.book('y', 'Y')..['cover'] = '',
      ]);
      expect(cards.single.name, 'Y');
    });
  });

  testWidgets('from home into a book, through it, and back', (tester) async {
    await openApp(tester, library: server.library(), still: true);
    expect(find.byType(ShelfRow), findsOneWidget);
    await touch(tester, find.text('The Button under the Mango Tree'));
    expect(find.text('Ages 3 to 6, English'), findsOneWidget);

    await tester.tap(find.text('Read'));
    await settle(tester);
    expect(find.text('Ruva lost a red button.'), findsOneWidget);
    expect(find.text('1 of 2'), findsOneWidget);
    expect(find.byTooltip('Page before'), findsNothing);
    await tester.tap(find.byTooltip('Next page'));
    await settle(tester);
    expect(find.text('They looked.'), findsOneWidget);

    // Taken out while it is open: the child reads to the end.
    server.books = [];
    await tester.fling(find.text('They looked.'), const Offset(-300, 0), 900);
    await settle(tester);
    expect(find.text('The end'), findsOneWidget);
    await tester.tap(find.byTooltip('Close the book'));
    await settle(tester);
    expect(find.text('Read'), findsOneWidget);
    await tester.tap(find.byTooltip('Back'));
    await settle(tester);
    expect(find.byType(ShelfRow), findsOneWidget);
  });

  testWidgets('a book read once opens without a network', (tester) async {
    final database = memoryDatabase();
    final folder = PretendLibrary.newFolder();
    await tester.runAsync(() async {
      final library = server.library(database: database, folder: folder);
      await library.home.refresh();
      final book = library.book('button');
      await book.refresh();
      await library.pictures.keep(book.state.what!.pictures);
    });
    server.online = false;
    await openApp(
      tester,
      library: server.library(database: database, folder: folder),
      still: true,
    );
    expect(
      find.text('No connection. Books you have read open all the same.'),
      findsOneWidget,
    );
    await touch(tester, find.text('The Button under the Mango Tree'));
    await tester.tap(find.text('Read'));
    await settle(tester);
    expect(find.text('Ruva lost a red button.'), findsOneWidget);
    expect(find.text("The picture hasn't arrived yet."), findsNothing);
  });

  testWidgets('a picture that is missing leaves the words, and comes later', (
    tester,
  ) async {
    final kept = {...server.pictures};
    server.pictures.clear();
    await openApp(tester, library: server.library(), still: true);
    await touch(tester, find.text('The Button under the Mango Tree'));
    await tester.tap(find.text('Read'));
    await settle(tester);
    expect(find.text('Ruva lost a red button.'), findsOneWidget);
    server.pictures.addAll(kept);
    await tester.tap(find.text('Try again'));
    await settle(tester);
    expect(find.text("The picture hasn't arrived yet."), findsNothing);
  });

  testWidgets('turning the phone stays on the page', (tester) async {
    await openApp(tester, library: server.library(), still: true);
    await touch(tester, find.text('The Button under the Mango Tree'));
    await tester.tap(find.text('Read'));
    await settle(tester);
    await tester.tap(find.byTooltip('Next page'));
    await settle(tester);
    tester.view.physicalSize = const Size(740, 360);
    await settle(tester);
    expect(find.text('2 of 2'), findsOneWidget);
    expect(find.text('They looked.').hitTestable(), findsOneWidget);
  });

  testWidgets('a book that is gone says so and leads to the others', (
    tester,
  ) async {
    await openApp(tester, library: server.library(), still: true);
    server.books = [];
    await touch(tester, find.text('Under the Sea'));
    expect(find.text('This book is no longer in the app.'), findsOneWidget);
    await tester.tap(find.text('More books'));
    await settle(tester);
    expect(find.byType(ReaderScreen), findsNothing);
  });

  for (final language in ['en', 'ta']) {
    for (final size in const [
      Size(360, 640),
      Size(800, 1280),
      Size(740, 360),
    ]) {
      for (final textScale in [1.0, 2.0]) {
        testWidgets(
          'fits with books: $language ${size.width.toInt()} × ${size.height.toInt()}, text × $textScale',
          (tester) async {
            final reader = tester.ensureSemantics();
            server.books = [
              server.book(
                'long',
                'மாமரத்தின் கீழே கிடந்த சிவப்புப் பொத்தானைத் தேடிய சகோதரர்கள்',
                pages: [
                  'மாமரத்தடியில் ஒரு சிவப்புப் பொத்தான் தொலைந்தது. ' * 6,
                  'End',
                ],
              ),
              ...server.books,
            ];
            await openApp(
              tester,
              size: size,
              language: language,
              textScale: textScale,
              library: server.library(),
              still: true,
            );
            Future<void> check() async {
              await expectLater(
                tester,
                meetsGuideline(androidTapTargetGuideline),
              );
              await expectLater(
                tester,
                meetsGuideline(labeledTapTargetGuideline),
              );
            }

            await check();
            for (final part in [Part.colour, Part.stories]) {
              await tester.tap(find.byIcon(part.icon).last);
              await settle(tester);
              await check();
            }
            await touch(tester, find.byType(StandingBook).first);
            await check();
            await tester.tap(find.byIcon(Icons.menu_book_rounded));
            await settle(tester);
            await check();
            for (var i = 0; i < 2; i++) {
              await tester.tap(find.byIcon(Icons.arrow_forward_rounded));
              await settle(tester);
              await check();
            }
            reader.dispose();
          },
        );
      }
    }
  }
}
