import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:kids/play/my_games.dart';
import 'package:kids/books/reader_screen.dart';
import 'package:kids/books/shelf.dart';
import 'package:kids/data/library.dart';
import 'package:kids/data/my_shelf.dart';
import 'package:kids/data/session.dart';
import 'package:kids/parts/part.dart';
import 'package:material_ui/material_ui.dart';

import 'package:kids/data/syncer.dart';
import 'package:kids/draw/artwork_sync.dart';
import 'package:kids/draw/artworks.dart';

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

  group('a story', () {
    Future<void> open(
      WidgetTester tester, {
      MyShelf? shelf,
      bool still = true,
    }) async {
      await openApp(
        tester,
        library: server.library(),
        shelf: shelf,
        still: still,
      );
      await touch(
        tester,
        find.widgetWithText(StandingBook, 'The Button under the Mango Tree'),
      );
    }

    testWidgets('goes on where it stopped, and has a heart', (tester) async {
      final database = memoryDatabase();
      final shelf = MyShelf(database, server.server.dio);
      await open(tester, shelf: shelf);
      await tester.tap(find.byTooltip('Add to my favourites'));
      await settle(tester);
      expect(find.byTooltip('Take out of my favourites'), findsOneWidget);
      await tester.tap(find.text('Read'));
      await settle(tester);
      await tester.tap(find.byTooltip('Next page'));
      await settle(tester);
      await tester.tap(find.byTooltip('Close the book'));
      await settle(tester);
      expect(find.text('Carry on reading'), findsOneWidget);

      // The app was closed meanwhile.
      final later = MyShelf(database, server.server.dio);
      await tester.runAsync(later.start);
      expect(later.carryOn().single.id, 'button');
      expect(later.hearts((_) => true).single.id, 'button');
      await tester.tap(find.text('Carry on reading'));
      await settle(tester);
      expect(find.text('2 of 2'), findsOneWidget);
      await tester.tap(find.byTooltip('Next page'));
      await settle(tester);
      expect(shelf.carryOn(), isEmpty);
      expect(shelf.readBefore().single.id, 'button');
    });

    testWidgets('spots speak, are found and lead on', (tester) async {
      final pages = server.books.first['pages'] as List;
      (pages.first as Json)['spots'] = [
        {
          'x': .2,
          'y': .2,
          'r': .1,
          'kind': 'speak',
          'label': 'Bear',
          'say': 'Hello!',
        },
        {'x': .8, 'y': .2, 'r': .1, 'kind': 'find', 'label': 'Button'},
        {'x': .5, 'y': .5, 'r': .1, 'kind': 'move', 'label': 'Ball'},
        {'x': .5, 'y': .8, 'r': .1, 'kind': 'go', 'label': 'Door', 'page': 2},
        {'x': .5, 'y': .8, 'r': .1, 'kind': 'fly', 'label': 'Later'},
      ];
      (pages.first as Json)['motion'] = 'float';
      await open(tester, still: false);
      await tester.tap(find.text('Read'));
      await settle(tester);
      expect(find.bySemanticsLabel('Later'), findsNothing);
      await tester.tap(find.bySemanticsLabel('Bear'));
      await settle(tester);
      expect(find.text('Hello!'), findsOneWidget);
      await tester.tap(find.bySemanticsLabel('Button'));
      await settle(tester);
      expect(find.text('You found it: Button!'), findsOneWidget);
      await tester.tap(find.bySemanticsLabel('Ball'));
      await settle(tester);
      await tester.tap(find.bySemanticsLabel('Door'));
      await settle(tester);
      expect(find.text('2 of 2'), findsOneWidget);
    });

    testWidgets(
      'larger letters stay, and the page is kept in another language',
      (tester) async {
        server.books.first['languages'] = [
          {'id': 'tamil', 'language': 'Tamil'},
        ];
        server.books.add(
          server.book('tamil', 'பொத்தான்', pages: ['ஒன்று', 'இரண்டு']),
        );
        final database = memoryDatabase();
        await open(tester, shelf: MyShelf(database, server.server.dio));
        await tester.tap(find.text('Read'));
        await settle(tester);
        await tester.tap(find.byTooltip('Next page'));
        await settle(tester);
        await tester.tap(find.byTooltip('Letters and language'));
        await settle(tester);
        await tester.tap(find.bySemanticsLabel('Size 4 of 4'));
        await settle(tester);
        expect(
          tester.widget<Text>(find.text('They looked.')).style!.fontSize,
          38,
        );
        await tester.tap(find.text('தமிழ்'));
        await settle(tester);
        expect(find.text('இரண்டு'), findsOneWidget);
        final later = MyShelf(database, server.server.dio);
        await tester.runAsync(later.start);
        expect(later.textSize.value, 3);
      },
    );

    testWidgets('can be looked for by age and name', (tester) async {
      await openApp(tester, library: server.library(), still: true);
      await tester.tap(find.byIcon(Part.stories.icon).last);
      await settle(tester);
      await touch(tester, find.text('9 years'));
      expect(find.text('Nothing with this.'), findsOneWidget);
      await tester.tap(find.text('Show all'));
      await settle(tester);
      await tester.tap(find.byTooltip('Search'));
      await settle(tester);
      await tester.enterText(find.byType(TextField), ' button ');
      await tester.testTextInput.receiveAction(TextInputAction.search);
      await settle(tester);
      expect(find.byType(StandingBook), findsOneWidget);
      expect(server.asked.last, 'books?kind=story&q=button');
    });
  });

  group('two phones', () {
    Json? told;
    late SessionCubit session;
    setUp(() async {
      final account = PretendServer()
        ..answers = (request) {
          if (request.path != '/sync') {
            return (200, {'accessToken': 'a', 'refreshToken': 'r'});
          }
          told = request.data as Json;
          return (
            200,
            {
              'reading': [
                {
                  'book': 'sea',
                  'page': 2,
                  'furthest': 2,
                  'finishedAt': null,
                  'at': '2027-01-01T10:00:00.5Z',
                },
                {
                  'book': 'button',
                  'page': 1,
                  'furthest': 2,
                  'finishedAt': null,
                  'at': '2020-01-01T10:00:00Z',
                },
                {
                  'book': 'gone',
                  'page': 1,
                  'furthest': 2,
                  'finishedAt': null,
                  'at': '2027-01-01T10:00:00Z',
                },
              ],
              'favourites': [
                {'book': 'sea', 'on': true, 'at': '2027-01-01T10:00:00Z'},
              ],
              'games': [
                {'game': 'maze', 'stars': 3, 'at': '2026-01-01T10:00:00Z'},
                {'game': 'quiz', 'stars': 2, 'at': '2027-01-01T10:00:00Z'},
              ],
              'books': server.books.map((b) => {...b, 'cover': 'c'}).toList(),
            },
          );
        };
      session = SessionCubit(
        account.dio,
        PretendGoogle(),
        PretendKeyBox('{"key":"k","name":"Meena"}'),
      );
      await session.start();
    });

    test('hear of each other, and the later one counts', () async {
      final shelf = MyShelf(memoryDatabase(), server.server.dio);
      final book = Book.fromJson(server.books.first);
      await shelf.turned(book, 2);
      final games = MyGames(memoryDatabase());
      await games.won('maze', 1);
      await shelf.sync(session, games, await badgesFor(shelf, games));
      expect((told!['games'] as List).single['stars'], 1);
      expect(games.stars('maze'), 3);
      expect(games.stars('quiz'), 2);
      expect((told!['reading'] as List).single['book'], 'button');
      expect(shelf.find('button')!.page, 2);
      expect(shelf.carryOn().map((b) => b.id), {'button', 'sea'});
      expect(shelf.hearts((_) => true).single.id, 'sea');
      expect(shelf.find('gone'), isNull);
    });

    test('without an account nothing is told', () async {
      told = null;
      final shelf = MyShelf(memoryDatabase(), server.server.dio);
      final games = MyGames(memoryDatabase());
      final works = Artworks(
        memoryDatabase(),
        () async => PretendLibrary.newFolder(),
      );
      final syncer = Syncer(
        SessionCubit(PretendServer().dio, PretendGoogle(), PretendKeyBox()),
        shelf,
        games,
        await badgesFor(shelf, games),
        downloadsFor(
          memoryDatabase(),
          server.library(),
          PretendLibrary.newFolder(),
          PretendNetwork(),
        ),
        PretendNetwork(),
        works,
        ArtworkSync(works, server.library().pictures),
      );
      await syncer.wake();
      syncer.dispose();
      expect(told, isNull);
    });
  });

  test('sums go once a day and say nothing about who', () async {
    final sent = <Object?>[];
    final counter = PretendServer()
      ..answers = (request) {
        sent.add(request.data);
        return (200, null);
      };
    final shelf = MyShelf(memoryDatabase(), counter.dio);
    final book = Book.fromJson(server.books.first);
    await shelf.opened(book);
    await shelf.opened(book);
    await shelf.sendSums();
    await shelf.opened(book);
    await shelf.sendSums();
    expect(sent, [
      {
        'counts': [
          {'measure': 'opened', 'book': 'button', 'count': 2},
        ],
      },
    ]);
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
