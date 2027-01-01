import 'dart:math';

import 'package:flutter_test/flutter_test.dart';
import 'package:kids/data/library.dart';
import 'package:kids/play/game_screen.dart';
import 'package:kids/play/game.dart';
import 'package:kids/play/my_games.dart';
import 'package:kids/play/play_screen.dart';
import 'package:kids/play/rules.dart';
import 'package:material_ui/material_ui.dart';

import 'support.dart';

void main() {
  setUpAll(loadFonts);

  group('the rules', () {
    test('every piece ends in its place, and a wrong one stays', () {
      final play = PutPlay([0, 1, 1], 2, Random(1));
      expect(play.put(0, 1), isFalse);
      expect(play.held, 0);
      expect(play.put(0, 0), isTrue);
      expect(play.put(0, 0), isFalse);
      play.hint();
      expect(play.shown, 1);
      expect(play.put(1, 1) && play.put(2, 1), isTrue);
      expect(play.solved, isTrue);
      expect(play.stars, 2);
    });

    test('memory cards turn back unless they are a pair', () {
      for (var pairs = 2; pairs <= 10; pairs++) {
        final play = MemoryPlay(pairs, Random(pairs));
        expect(play.cards.length, pairs * 2);
        final first = play.cards.indexOf(0), last = play.cards.lastIndexOf(0);
        final other = play.cards.indexOf(1);
        expect(play.turn(first), isFalse);
        expect(play.turn(first), isFalse);
        expect(play.turn(other), isFalse);
        expect(play.missed, isTrue);
        play.turn(first);
        expect(play.faceUp(other), isFalse);
        expect(play.turn(last), isTrue);
        for (var p = 1; p < pairs; p++) {
          play
            ..turn(play.cards.indexOf(p))
            ..turn(play.cards.lastIndexOf(p));
        }
        expect(play.solved, isTrue);
        expect(play.stars, 3);
      }
    });

    test('every maze can be solved, and help leads to the star', () {
      for (final (w, h) in [(5, 6), (7, 9), (9, 12), (12, 9)]) {
        for (var seed = 0; seed < 40; seed++) {
          final play = MazePlay(w, h, Random(seed));
          final way = play.wayOn();
          expect(way.first, (0, 0));
          expect(way.last, play.goal);
          for (var i = 0; !play.solved && i < w * h; i++) {
            play.hint();
            for (final cell in play.shown) {
              play.towards(cell);
            }
          }
          expect(play.solved, isTrue);
          expect(play.stars, lessThan(3));
        }
      }
    });

    test('nobody walks through a wall, and going back takes the line back', () {
      final play = MazePlay(6, 6, Random(3));
      play.towards(play.goal);
      for (var i = 1; i < play.way.length; i++) {
        expect(play.connected(play.way[i - 1], play.way[i]), isTrue);
      }
      final one = play.way[1];
      while (play.way.length > 1) {
        play.towards(play.way[play.way.length - 2]);
      }
      play.towards(one);
      expect(play.way, [(0, 0), one]);
    });

    test(
      'every made-up question has one right answer among different ones',
      () {
        for (var seed = 0; seed < 30; seed++) {
          for (var level = 1; level <= 3; level++) {
            final make = Questions(level, Random(seed));
            for (final questions in [
              make.counting(10),
              make.numbers(10),
              make.letters(10, tamil: false),
              make.letters(10, tamil: true),
              make.shapes(10),
              make.colors(10),
            ]) {
              expect(questions.length, 10);
              for (final q in questions) {
                String key(Choice c) => switch (q.ask) {
                  Ask.shape => c.shape!.name,
                  Ask.color => c.color!.name,
                  _ => c.word!,
                };
                expect(q.choices.map(key).toSet().length, q.choices.length);
                expect(q.choices.length, inInclusiveRange(3, 5));
                final right = q.choices[q.right].word;
                if (q.ask == Ask.count) expect(right, '${q.count}');
                if (q.ask == Ask.sameLetter) expect(right, q.about);
                if (q.ask == Ask.missing) {
                  final row = [
                    for (final n in q.about.replaceAll('?', right!).split('  '))
                      int.parse(n),
                  ];
                  expect(
                    {for (var i = 1; i < 4; i++) row[i] - row[i - 1]}.length,
                    1,
                  );
                }
              }
            }
          }
        }
      },
    );

    test('stars stay the best ones, and the first day', () async {
      final database = memoryDatabase();
      final games = MyGames(database);
      await games.won('maze', 3);
      await games.won('maze', 1);
      final again = MyGames(database);
      await again.start();
      expect(again.stars('maze'), 3);
    });

    test('a kind this app is too old for is left out', () {
      final cards = GameCard.list([
        {'id': 'a', 'kind': 'maze', 'name': 'A'},
        {'id': 'b', 'kind': 'dancing', 'name': 'B'},
      ]);
      expect(cards.single.id, 'a');
    });
  });

  group('on the screen', () {
    late PretendLibrary server;
    late PretendEars ears;
    late MyGames games;

    setUp(() {
      server = PretendLibrary();
      ears = PretendEars();
      games = MyGames(memoryDatabase());
      Json things(int count) => {
        'things': [
          for (var i = 0; i < count; i++)
            {'word': 'Bear $i', 'picture': server.picture(i), 'place': i % 2},
        ],
      };
      server.games = [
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
        for (final kind in [
          'counting',
          'numbers',
          'letters',
          'shapes',
          'colours',
        ])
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
    });

    Future<void> open(
      WidgetTester tester,
      String kind, {
      Size size = const Size(360, 740),
      String language = 'en',
      double textScale = 1,
    }) async {
      await openApp(
        tester,
        size: size,
        language: language,
        textScale: textScale,
        library: server.library(),
        ears: ears,
        games: games,
      );
      await tester.tap(find.text(language == 'en' ? 'Play' : 'விளையாடு').last);
      await settle(tester);
      final tile = find.widgetWithText(GameTile, 'The $kind game');
      await tester.scrollUntilVisible(
        tile,
        200,
        scrollable: find.byType(Scrollable).first,
      );
      await tester.pumpAndSettle();
      await tester.tap(tile);
      await settle(tester);
    }

    Future<void> touch(WidgetTester tester, String label) async {
      final it = find.bySemanticsLabel(label).first;
      await tester.ensureVisible(it);
      await tester.tap(it);
      await tester.pump(const Duration(milliseconds: 50));
    }

    Future<void> theEnd(WidgetTester tester) async {
      await tester.pump(const Duration(milliseconds: 1200));
      await settle(tester);
    }

    testWidgets('a game of a later day isn\'t shown', (tester) async {
      await open(tester, 'maze');
      expect(ears.said, contains('says: Find the way to the star.'));
      await tester.tap(find.byTooltip('Back'));
      await settle(tester);
      expect(find.text('The later game'), findsNothing);
    });

    testWidgets('a jigsaw is solved by touching the piece and its place', (
      tester,
    ) async {
      await open(tester, 'jigsaw');
      await touch(tester, 'Piece 1');
      await touch(tester, 'Place 4');
      expect(ears.said, contains('no'));
      await touch(tester, 'Place 1');
      for (var i = 2; i <= 4; i++) {
        await touch(tester, 'Piece $i');
        await touch(tester, 'Place $i');
      }
      await theEnd(tester);
      expect(find.text('Well done!'), findsOneWidget);
      expect(games.stars('jigsaw'), 2);
      await tester.tap(find.text('Play again'));
      await settle(tester);
      expect(find.bySemanticsLabel('Piece 1'), findsOneWidget);
    });

    testWidgets('a word is dragged to its picture', (tester) async {
      await open(tester, 'words');
      for (var i = 0; i < 3; i++) {
        final word = find.bySemanticsLabel('Bear $i').first;
        await tester.ensureVisible(word);
        await tester.pumpAndSettle();
        final hand = await tester.startGesture(tester.getCenter(word));
        await hand.moveBy(const Offset(0, -30));
        await tester.pump();
        await hand.moveTo(
          tester.getCenter(find.bySemanticsLabel('Picture ${i + 1}')),
        );
        await tester.pump();
        await hand.up();
        await tester.pumpAndSettle();
      }
      await theEnd(tester);
      expect(games.stars('words'), 3);
    });

    testWidgets('a wrong answer steps back, and the right one goes on', (
      tester,
    ) async {
      await open(tester, 'quiz');
      expect(find.text('Who sleeps all winter?'), findsOneWidget);
      await touch(tester, 'The cow');
      expect(ears.said, contains('no'));
      await touch(tester, 'The bear');
      await tester.pump(const Duration(seconds: 1));
      await theEnd(tester);
      expect(find.text('Well done!'), findsOneWidget);
      expect(games.stars('quiz'), 2);
    });

    testWidgets('memory cards are found in pairs', (tester) async {
      await open(tester, 'memory');
      // Turns every card with every other one until all are found.
      for (var a = 1; a <= 4; a++) {
        for (var b = a + 1; b <= 4; b++) {
          for (final card in [a, b]) {
            final it = find.bySemanticsLabel('Card $card');
            if (it.evaluate().isNotEmpty) await tester.tap(it);
            await tester.pump(const Duration(milliseconds: 300));
          }
          await tester.pump(const Duration(seconds: 2));
          await tester.pump(const Duration(milliseconds: 300));
        }
      }
      await theEnd(tester);
      expect(games.stars('memory'), 3);
    });

    testWidgets('a challenge goes from one game to the next', (tester) async {
      await open(tester, 'challenge');
      expect(find.text('Game 1 of 2'), findsOneWidget);
      await touch(tester, 'Button');
      await touch(tester, 'Spoon');
      await theEnd(tester);
      expect(find.text('Game 2 of 2'), findsOneWidget);
      for (var i = 0; i < 3; i++) {
        await touch(tester, 'Bear $i');
        await touch(tester, 'Picture ${i + 1}');
      }
      await theEnd(tester);
      expect(games.stars('challenge'), 3);
      expect(games.stars('hidden'), 3);
    });

    for (final (size, language, scale) in [
      (const Size(360, 640), 'ta', 1.3),
      (const Size(740, 360), 'en', 1.0),
      (const Size(800, 1280), 'ta', 1.0),
    ]) {
      testWidgets('every kind fits $size in $language', (tester) async {
        for (final game in server.games) {
          final kind = game['kind'] as String;
          if (kind == 'dancing') continue;
          await open(
            tester,
            kind,
            size: size,
            language: language,
            textScale: scale,
          );
          expect(tester.takeException(), isNull, reason: kind);
          expect(find.byType(GameRound), findsOneWidget, reason: kind);
          await tester.pumpWidget(const SizedBox());
        }
      });
    }

    testWidgets('without a network the games from before are there', (
      tester,
    ) async {
      final database = memoryDatabase();
      final folder = PretendLibrary.newFolder();
      await openApp(
        tester,
        library: server.library(database: database, folder: folder),
      );
      await tester.tap(find.text('Play').last);
      await settle(tester);
      await tester.pumpWidget(const SizedBox());
      server.online = false;
      await openApp(
        tester,
        library: server.library(database: database, folder: folder),
      );
      await tester.tap(find.text('Play').last);
      await settle(tester);
      expect(find.text('The jigsaw game'), findsOneWidget);
    });
  });
}
