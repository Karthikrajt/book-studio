import 'package:flutter_test/flutter_test.dart';
import 'package:kids/data/library.dart';
import 'package:kids/data/my_shelf.dart';
import 'package:kids/listen/listening.dart';
import 'package:material_ui/material_ui.dart';

import 'support.dart';

void main() {
  setUpAll(loadFonts);

  late PretendLibrary books;
  late PretendEars ears;
  late MyShelf shelf;
  late ListenPlayer player;

  Map<String, Object?> grandpa() => {
    'id': 'v1',
    'name': 'Grandpa',
    'ai': false,
    'clips': [
      for (final page in [1, 2])
        {'page': page, 'file': books.pictures.keys.first, 'ms': 2000},
    ],
  };

  setUp(() {
    books = PretendLibrary();
    ears = PretendEars();
  });

  ListenPlayer newPlayer() {
    final database = memoryDatabase();
    shelf = MyShelf(database, books.server.dio);
    player = ListenPlayer(
      database,
      books.library(database: database),
      shelf,
      ears,
    );
    addTearDown(player.close);
    return player;
  }

  /// Until what was begun has come to rest. Longer than the breath between two pages.
  Future<void> rest([int ms = 60]) =>
      Future<void>.delayed(Duration(milliseconds: ms));
  final breath = ListenPlayer.breath.inMilliseconds + 100;

  group('The player', () {
    test(
      'reads page after page, and the page shown is the page heard',
      () async {
        newPlayer();
        await player.open(
          Book.fromJson(books.book('a', 'A')),
          phoneAllowed: true,
        );
        player.play().ignore();
        await rest();
        expect(ears.said, ['phone: Ruva lost a red button.']);
        expect(player.state.page, 0);
        expect(ears.silent, isFalse);

        ears.pageIsOver();
        await rest(breath);
        expect(ears.said.last, 'phone: They looked.');
        expect(player.state.page, 1);
        expect(shelf.find('a')!.page, 2);

        ears.pageIsOver();
        await rest();
        expect(player.state.ended, isTrue);
        expect(player.state.playing, isFalse);
        expect(ears.silent, isTrue);
        expect(shelf.find('a')!.finishedAt, isNotNull);

        player.play().ignore(); // Once more.
        await rest();
        expect(player.state.page, 0);
        expect(ears.said.last, 'phone: Ruva lost a red button.');
      },
    );

    test(
      'a jump is heard at once, and the page before is never finished',
      () async {
        newPlayer();
        await player.open(
          Book.fromJson(
            books.book('a', 'A', pages: ['One.', 'Two.', 'Three.']),
          ),
          phoneAllowed: true,
        );
        player.play().ignore();
        await rest();
        await player.go(2);
        await rest();
        expect(player.state.page, 2);
        expect(ears.said.last, 'phone: Three.');
        await player.go(3); // There is no such page.
        await player.go(-1);
        expect(player.state.page, 2);
        await player.pause();
        await player.go(0);
        await rest();
        expect(
          ears.said.last,
          'from the start',
        ); // Nothing is read while it is paused.
        expect(player.state.page, 0);
      },
    );

    test(
      'a call or pulled out headphones stop it, and it goes on where it was',
      () async {
        newPlayer();
        await player.open(
          Book.fromJson(books.book('a', 'A')),
          phoneAllowed: true,
        );
        player.play().ignore();
        await rest();
        ears.hush!();
        await rest();
        expect((player.state.playing, ears.silent), (false, true));
        expect(ears.said, hasLength(1));
        player.play().ignore();
        await rest();
        expect(ears.said, hasLength(2)); // Without "from the start".

        await player.pause();
        ears.free = false; // During a call nothing begins.
        await player.play();
        expect(player.state.playing, isFalse);
      },
    );

    test('a recorded voice comes before the phone, with its music, and the choice stays', () async {
      newPlayer();
      final book = Book.fromJson(
        books.book(
          'a',
          'A',
          voices: [grandpa()],
          music: books.pictures.keys.last,
        ),
      );
      await player.open(book, phoneAllowed: true);
      player.play().ignore();
      await rest(200);
      expect(ears.said.single, startsWith('Grandpa'));
      expect(ears.playing, isNotNull);
      await player.setVolumes(voice: .5, music: 0);
      await player.setSpeed(.75);
      expect((ears.volumes.last, ears.musicShare, ears.times), (.5, 0, .75));
      await player.choose(null);
      await rest();
      expect(ears.said.last, startsWith('phone'));
      await player.leave();
      expect(ears.playing, isNull);

      await player.open(book, phoneAllowed: true);
      expect((player.state.voiceVolume, player.state.speed), (.5, .75));
      await player.leave();
      await player.open(
        book,
        phoneAllowed: false,
      ); // The owner switched it off.
      expect(player.state.phoneSpeaks, isFalse);
      expect(player.state.hasTeller, isTrue);
    });

    test(
      'a page that is not on the phone stops it and can be tried again',
      () async {
        newPlayer();
        await player.open(
          Book.fromJson(books.book('a', 'A')),
          phoneAllowed: true,
        );
        ears.broken = true;
        await player.play();
        expect((player.state.stuck, player.state.playing), (true, false));
        ears.broken = false;
        player.play().ignore();
        await rest();
        expect((player.state.stuck, player.state.playing), (false, true));
      },
    );

    test('grows quiet and stops by itself', () async {
      newPlayer();
      await player.open(
        Book.fromJson(books.book('a', 'A')),
        phoneAllowed: true,
      );
      player.play().ignore();
      await rest();
      player.sleepIn(const Duration(milliseconds: 2500));
      await rest(1300);
      expect(ears.volumes.last, lessThan(.3));
      expect(player.state.playing, isTrue);
      await rest(1400);
      expect(player.state.playing, isFalse);
      expect(player.state.sleepAt, isNull);
      player.play().ignore();
      await rest();
      expect(ears.volumes.last, 1);
    });
  });

  group('The screens', () {
    Future<void> see(
      WidgetTester tester, {
      Size size = const Size(360, 740),
      double textScale = 1,
      String language = 'en',
    }) => openApp(
      tester,
      library: books.library(),
      ears: ears,
      size: size,
      textScale: textScale,
      language: language,
    );

    testWidgets(
      'a story is chosen in Listen and read aloud, until the child leaves',
      (tester) async {
        books.books = [
          books.book('a', 'The red button'),
          books.book('b', 'Fish', kind: 'colouring'),
        ];
        await see(tester);
        await tester.tap(find.byIcon(Icons.headphones_rounded).last);
        await settle(tester);
        expect(find.text('Fish'), findsNothing);
        await tester.tap(find.text('The red button'));
        await settle(tester);
        expect(ears.said.last, 'phone: Ruva lost a red button.');
        expect(find.text('1 of 2'), findsOneWidget);
        ears.word.value = (0, 4);
        await tester.pump();
        final lit = tester
            .widgetList<Text>(find.byType(Text))
            .map((t) => t.textSpan)
            .whereType<TextSpan>()
            .singleWhere((t) => t.children?.length == 3);
        expect((lit.children![1] as TextSpan).text, 'Ruva');

        await tester.tap(find.byTooltip('Pause'));
        await settle(tester);
        expect(ears.silent, isTrue);
        await tester.tap(find.byTooltip('Play'));
        await settle(tester);
        await tester.tap(find.byTooltip('Voice and sound'));
        await settle(tester);
        await tester.tap(find.text('After 10 minutes'));
        await tester.tap(find.text('Slow'));
        await settle(tester);
        expect(ears.times, .75);
        await tester.tap(find.text('Done'));
        await settle(tester);
        expect(find.byIcon(Icons.bedtime_rounded), findsOneWidget);
        await tester.tap(find.byTooltip('Stop listening'));
        await settle(tester);
        expect(ears.silent, isTrue);
        expect(find.text('The red button'), findsOneWidget);
      },
    );

    testWidgets('a phone without a voice says so, and nothing else breaks', (
      tester,
    ) async {
      ears = PretendEars(languages: {});
      books.books = [books.book('a', 'The red button')];
      await see(
        tester,
        size: const Size(740, 360),
        textScale: 2,
        language: 'ta',
      );
      await tester.tap(find.byIcon(Icons.headphones_rounded).last);
      await settle(tester);
      await tester.ensureVisible(find.text('The red button'));
      await tester.drag(
        find.byType(CustomScrollView),
        const Offset(0, -140), // Out from behind the crayons.
      );
      await tester.pump();
      await tester.tap(find.text('The red button'));
      await settle(tester);
      expect(find.textContaining('குரல் இந்த ஃபோனில் இல்லை'), findsOneWidget);
      expect(ears.said, isEmpty);
    });

    testWidgets('fits small phones with large letters', (tester) async {
      books.books = [books.book('a', 'The red button')];
      await see(
        tester,
        size: const Size(320, 568),
        textScale: 2,
        language: 'ta',
      );
      await tester.tap(find.byIcon(Icons.headphones_rounded).last);
      await settle(tester);
      await tester.ensureVisible(find.text('The red button'));
      await tester.tap(find.text('The red button'));
      await settle(tester);
      expect(ears.silent, isFalse);
      await tester.tap(find.byIcon(Icons.close_rounded));
      await settle(tester);
    });
  });
}
