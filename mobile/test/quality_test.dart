import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:kids/data/my_shelf.dart';
import 'package:kids/draw/artworks.dart';
import 'package:kids/play/game.dart';
import 'package:kids/play/my_games.dart';
import 'package:material_ui/material_ui.dart';

import 'draw_test.dart' show rest;
import 'support.dart';

/// Every screen of the app, with a book of each kind and every game.
final ways = [
  '/',
  '/stories',
  '/colour',
  '/listen',
  '/play',
  '/mine',
  '/book/button',
  '/book/sea',
  '/read/button',
  '/hear/button',
  '/pages/sea',
  '/canvas/sea/1',
  for (final kind in GameKind.values) '/game/${kind.name}',
  '/gallery',
  '/badges',
  '/new-drawing',
  '/new-drawing/blank',
  '/grown-ups',
];

PretendLibrary world() {
  final books = PretendLibrary();
  return books
    ..games = everyGame(books)
    ..books = [
      books.book('button', 'The red button'),
      books.book(
        'sea',
        'Under the sea',
        kind: 'colouring',
        pages: ['', ''],
        canColour: true,
      ),
    ];
}

Future<void> go(WidgetTester tester, String way) async {
  final app = tester.widget<MaterialApp>(find.byType(MaterialApp));
  (app.routerConfig! as dynamic).go(way);
  await rest(tester);
}

void main() {
  setUpAll(loadFonts);

  for (final (language, size, textScale) in const [
    ('en', Size(360, 640), 1.0),
    ('en', Size(800, 1280), 1.0),
    ('en', Size(360, 640), 2.0),
    ('ta', Size(360, 640), 2.0),
    ('ta', Size(740, 360), 2.0),
  ]) {
    for (final way in ways) {
      testWidgets(
        '$way: $language ${size.width.toInt()} × ${size.height.toInt()}, text × $textScale',
        (tester) async {
          final reader = tester.ensureSemantics();
          await openApp(
            tester,
            size: size,
            language: language,
            textScale: textScale,
            still: true,
            library: world().library(),
          );
          // What doesn't fit into its place is a failure by itself.
          await go(tester, way);
          await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
          await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
          if (textScale == 1) {
            await expectLater(tester, meetsGuideline(textContrastGuideline));
          }
          reader.dispose();
        },
      );
    }
  }

  testWidgets('without an account nothing tells who it is or what was made', (
    tester,
  ) async {
    final books = world();
    final sent = <RequestOptions>[];
    final before = books.server.answers!;
    books.server.answers = (request) {
      sent.add(request);
      return before(request);
    };
    final database = memoryDatabase();
    final folder = PretendLibrary.newFolder();
    final shelf = MyShelf(database, books.server.dio);
    await openApp(
      tester,
      still: true,
      library: books.library(database: database),
      shelf: shelf,
      artworks: Artworks(database, () async => folder),
      games: MyGames(database),
    );
    for (final way in ways) {
      await go(tester, way);
    }
    await tester.runAsync(shelf.sendSums);

    expect(sent, isNotEmpty);
    final known = RegExp(
      r'^/(config|home|books|books/[a-z]+|files/[0-9a-f]{64}|activities|activities/[a-z]+|counts)$',
    );
    for (final request in sent) {
      expect(
        request.uri.path.replaceFirst('/api/mobile/v1', ''),
        matches(known),
      );
      expect(
        request.headers.keys.map((k) => k.toLowerCase()).toSet().difference({
          'content-type',
          'content-length',
          'if-none-match',
          'app-version',
          'accept',
        }),
        isEmpty,
        reason: request.path,
      );
      expect(
        request.uri.queryParameters.keys.toSet().difference({
          'kind',
          'age',
          'language',
          'q',
          'voice',
          'page',
        }),
        isEmpty,
      );
    }
    final bodies = [
      for (final request in sent)
        if (request.data != null) request,
    ];
    expect(bodies.map((r) => r.path).toSet(), {'/counts'});
    for (final request in bodies) {
      final lines = (jsonDecode(jsonEncode(request.data)) as Map)['counts'];
      for (final line in lines as List) {
        expect((line as Map).keys.toSet(), {'measure', 'book', 'count'});
      }
    }
  });
}
