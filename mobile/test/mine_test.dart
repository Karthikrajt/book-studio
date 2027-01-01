import 'dart:convert';
import 'dart:io';
import 'dart:math';
import 'dart:typed_data';

import 'package:dio/dio.dart' show RequestOptions;
import 'package:drift/drift.dart' show Value;
import 'package:flutter_test/flutter_test.dart';
import 'package:kids/data/badges.dart';
import 'package:kids/data/database.dart';
import 'package:kids/data/library.dart';
import 'package:kids/data/my_shelf.dart';
import 'package:kids/data/remote_settings.dart';
import 'package:kids/data/session.dart';
import 'package:kids/draw/art.dart';
import 'package:kids/draw/artwork_sync.dart';
import 'package:kids/draw/artworks.dart';
import 'package:kids/draw/painting.dart';
import 'package:kids/draw/paper.dart';
import 'package:kids/draw/starters.dart';
import 'package:kids/draw/steps.dart';
import 'package:kids/mine/work_tile.dart';
import 'package:kids/play/my_games.dart';
import 'package:material_ui/material_ui.dart' hide Badge, Step;

import 'draw_test.dart' show dot, line, rest, rgb, red, blue, white;
import 'support.dart';

/// The pictures of one account, with the server's rules (ArtworkService).
class PretendAccount {
  PretendAccount() {
    server.answers = (request) {
      if (cut(before: true)) throw const SocketException('Cut');
      final answer = _answer(request);
      if (cut(before: false)) throw const SocketException('Cut');
      return answer;
    };
  }

  final server = PretendServer();
  final pictures = <String, Json>{};
  bool Function({required bool before}) cut = ({required before}) => false;
  int room = 200;

  Future<SessionCubit> session() async {
    final session = SessionCubit(
      server.dio,
      PretendGoogle(),
      PretendKeyBox('{"key":"k","name":"Meena"}'),
    );
    await session.start();
    return session;
  }

  (int, Object?) _answer(RequestOptions request) {
    final path = request.uri.pathSegments.skip(3).toList();
    if (path.first == 'auth') {
      return (200, {'accessToken': 'a', 'refreshToken': 'k'});
    }
    if (path.length == 1) {
      return (
        200,
        {
          'artworks': [
            for (final p in pictures.values)
              {...p}
                ..remove('steps')
                ..remove('thumb'),
          ],
        },
      );
    }
    final here = pictures[path[1]];
    const newer = (409, {'code': 'newer_version'});
    switch (request.method) {
      case 'GET':
        return here == null
            ? (404, {'code': 'not_found'})
            : (200, base64Decode(here[path[2]] as String));
      case 'DELETE':
        if (here == null) return (404, {'code': 'not_found'});
        if ('${here['version']}' != request.uri.queryParameters['basedOn']) {
          return newer;
        }
        here['deletedAt'] = DateTime.now().toUtc().toIso8601String();
        return (200, {'version': here['version'] = here['version'] + 1});
      default:
        final Json it = {...request.data as Json};
        if (here != null &&
            here['version'] != it['basedOn'] &&
            here['deletedAt'] == null) {
          return newer;
        }
        if (here == null && pictures.length >= room) {
          return (413, {'code': 'full'});
        }
        final version = (here?['version'] as int? ?? 0) + 1;
        pictures[path[1]] = it
          ..addAll({
            'id': path[1],
            'version': version,
            'changedAt': DateTime.now().toUtc().toIso8601String(),
            'deletedAt': null,
          });
        return (200, {'version': version});
    }
  }
}

/// A phone that is signed in to the account.
class Phone {
  Phone._(this.works, this.sync, this.session);

  static Future<Phone> of(PretendAccount account) async {
    final folder = PretendLibrary.newFolder();
    final works = Artworks(memoryDatabase(), () async => folder);
    addTearDown(works.close);
    return Phone._(
      works,
      ArtworkSync(works, PretendLibrary().library().pictures),
      await account.session(),
    );
  }

  final Artworks works;
  final ArtworkSync sync;
  final SessionCubit session;

  Future<void> tell() => sync.run(session);

  Future<void> draw(String id, int what, {String name = ''}) => works.save(
    id,
    drawing(what),
    thumb: Uint8List.fromList([what & 255]),
    name: name,
  );

  /// What the picture shows, as the number it was drawn with.
  Future<double> shows(String id) async =>
      ((await works.open(id))!.steps.single as StrokeStep).size;
}

KeptPicture drawing(int what) =>
    KeptPicture(const Sheet(width: 100, height: 120), [
      StrokeStep(Brush.brush, blue, what.toDouble(), [const Offset(5, 5)]),
    ]);

const a = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  group('A free drawing', () {
    Future<Painting> sheet([List<Step> steps = const []]) async {
      final painting = Painting(width: 100, height: 120, steps: steps);
      addTearDown(painting.dispose);
      await painting.open();
      return painting;
    }

    test('colours its paper below what is drawn, and undoes that', () async {
      final painting = await sheet();
      await painting.add(line(60));
      await painting.fill(const Offset(10, 10), red);
      expect(await dot(painting, 10, 10), rgb(red));
      expect(await dot(painting, 20, 60), rgb(blue));
      await painting.add(line(60, brush: Brush.rubber));
      expect(await dot(painting, 20, 60), rgb(red)); // The paper's colour.
      await painting.add(const GroundStep(Ground.night));
      expect(await dot(painting, 10, 10), isNot(anyOf(rgb(red), white)));
      await painting.undo();
      expect(await dot(painting, 10, 10), rgb(red));
      await painting.add(const ClearStep());
      expect(await dot(painting, 10, 10), white);
    });

    test('has stickers and stamps that stay after it was kept', () async {
      for (final art in Sticker.values) {
        await art.load();
      }
      final steps = <Step>[
        const GroundStep(Ground.sea),
        for (final art in Sticker.values)
          StickerStep(art, 60, const Offset(50, 60)),
        for (final art in Stamp.values)
          StampStep(art, red, 40, const Offset(20, 20)),
      ];
      final back = KeptPicture.fromBytes(
        KeptPicture(starterSheet, steps).toBytes(),
      );
      expect(
        [for (final s in back.steps) s.toJson()],
        [for (final s in steps) s.toJson()],
      );
      for (final k in ['ground', 'sticker', 'stamp']) {
        expect(
          Step.of({'k': k, 'n': 'dragon', 'x': 1, 'y': 1, 's': 9, 'c': 1}),
          isNull,
        );
      }
      for (final art in Sticker.values) {
        final painting = await sheet([
          StickerStep(art, 90, const Offset(50, 60)),
        ]);
        final empty = await sheet();
        expect(
          await painting.toPng(),
          isNot(await empty.toPng()),
          reason: '$art',
        );
      }
    });

    test('every beginning can be drawn', () async {
      for (final starter in Starter.values) {
        final painting = Painting(
          width: starterSheet.width,
          height: starterSheet.height,
          steps: starter.steps,
        );
        await painting.open();
        expect(await painting.toPng(wide: 60), isNotEmpty);
        painting.dispose();
      }
    });
  });

  group('The bin', () {
    test('empties itself after thirty days, files and all', () async {
      final folder = PretendLibrary.newFolder();
      final database = memoryDatabase();
      final works = Artworks(database, () async => folder);
      for (final id in ['old', 'young', 'unsent']) {
        await works.save(
          id,
          drawing(1),
          thumb: Uint8List.fromList([1]),
          name: '',
        );
        await works.throwAway(id);
      }
      await (database.update(
        database.artworkTable,
      )..where((a) => a.id.isIn(['old', 'unsent']))).write(
        ArtworkTableCompanion(
          deletedAt: Value(DateTime.now().subtract(const Duration(days: 31))),
        ),
      );
      // The account still has this one and must hear of it first.
      await (database.update(database.artworkTable)
            ..where((a) => a.id.equals('unsent')))
          .write(const ArtworkTableCompanion(version: Value(2)));
      await works.start();
      expect(works.bin.map((a) => a.id), {'young', 'unsent'});
      expect(File('${folder.path}/artworks/old.steps').existsSync(), isFalse);
      expect(File('${folder.path}/artworks/young.steps').existsSync(), isTrue);
    });
  });

  group('Two phones of one account', () {
    late PretendAccount account;
    late Phone one, two;

    setUp(() async {
      account = PretendAccount();
      one = await Phone.of(account);
      two = await Phone.of(account);
    });

    test('a picture goes on, on the other phone', () async {
      await one.draw(a, 7, name: 'w:fish');
      await one.works.setHeart(a, true);
      await one.tell();
      await two.tell();
      expect(await two.shows(a), 7);
      expect(two.works.find(a)!.name, 'w:fish');
      expect(two.works.find(a)!.heart, isTrue);
      await two.draw(a, 8);
      await two.tell();
      await one.tell();
      expect(await one.shows(a), 8);
      expect(one.works.state, hasLength(1));
      final asked = account.server.asked;
      await one.tell();
      expect(account.server.asked, asked + 1); // Only the list.
    });

    test('both drew on: both pictures stay, on both phones', () async {
      await one.draw(a, 1);
      await one.tell();
      await two.tell();
      await one.draw(a, 2);
      await two.draw(a, 3, name: 'w:sun');
      await one.tell();
      await two.tell();
      await one.tell();
      for (final phone in [one, two]) {
        expect(
          {for (final w in phone.works.state) await phone.shows(w.id)},
          {2, 3},
        );
        expect(await phone.shows(a), 2);
      }
      expect(one.works.state.map((w) => w.name), contains('copy:w:sun'));
    });

    test('an answer that got lost makes no second picture', () async {
      account.cut = ({required before}) =>
          !before && account.pictures.isNotEmpty;
      await one.draw(a, 1);
      await expectLater(one.tell(), throwsA(anything));
      account.cut = ({required before}) => false;
      await one.tell();
      expect(one.works.state.single.sent, isTrue);
      expect(account.pictures, hasLength(1));
    });

    test('the bin travels too, and a changed picture leaves it', () async {
      await one.draw(a, 1);
      await one.tell();
      await two.tell();
      await one.works.throwAway(a);
      await one.tell();
      await two.tell();
      expect(two.works.state, isEmpty);
      expect(two.works.bin.single.id, a);
      await two.works.throwAway(a, away: false);
      await two.tell();
      await one.tell();
      expect(one.works.state.single.id, a);
      // Thrown away here, drawn on there.
      await one.works.throwAway(a);
      await two.draw(a, 5);
      await two.tell();
      await one.tell();
      expect(await one.shows(a), 5);
      expect(one.works.state.single.id, a);
    });

    test('an open picture is never replaced', () async {
      await one.draw(a, 1);
      await one.tell();
      await two.tell();
      await one.draw(a, 2);
      await one.tell();
      two.works.held.add(a);
      await two.tell();
      expect(await two.shows(a), 1);
      two.works.held.clear();
      await two.tell();
      expect(await two.shows(a), 2);
    });

    test('a full account stops nothing on the phone', () async {
      account.room = 1;
      await one.draw(a, 1);
      await one.draw(a.replaceFirst('a', 'b'), 2);
      await one.tell();
      expect(one.works.state.where((w) => w.sent), hasLength(1));
      expect(one.works.state, hasLength(2));
    });

    test('a hundred cut connections lose no picture', () async {
      final dice = Random(5);
      var cuts = 0;
      account.cut = ({required before}) {
        if (cuts >= 100 || dice.nextInt(before ? 5 : 4) > 0) return false;
        cuts++;
        return true;
      };
      final ids = [for (var i = 0; i < 4; i++) a.replaceFirst('a', '$i')];
      final drawn = <double>{}, over = <double>{};
      var what = 1;
      while (cuts < 100) {
        final phone = dice.nextBool() ? one : two;
        if (dice.nextInt(3) == 0) {
          final id = ids[dice.nextInt(4)];
          // Only what the child saw and drew on may be gone in the end.
          if (phone.works.find(id) != null) over.add(await phone.shows(id));
          await phone.draw(id, what);
          drawn.add(what.toDouble());
          if (what++ % 5 == 0) {
            await phone.works.setHeart(id, dice.nextBool());
          }
        }
        try {
          await phone.tell();
        } on Object {
          // Cut.
        }
      }
      for (final phone in [one, two, one, two]) {
        await phone.tell();
      }
      final shown = [
        for (final phone in [one, two])
          {for (final w in phone.works.state) w.id: await phone.shows(w.id)},
      ];
      expect(shown.first, shown.last);
      expect(shown.first.values.toSet(), containsAll(drawn.difference(over)));
      expect(drawn.length, greaterThan(20));
      expect(account.pictures, hasLength(one.works.state.length));
      expect(
        [...one.works.state, ...two.works.state].every((w) => w.sent),
        isTrue,
      );
    });
  });

  group('Badges', () {
    test('come once, without a network, and stay', () async {
      final shelf = MyShelf(memoryDatabase(), PretendServer().dio);
      final games = MyGames(memoryDatabase());
      final folder = PretendLibrary.newFolder();
      final works = Artworks(memoryDatabase(), () async => folder);
      final badges = await badgesFor(shelf, games, works);
      await works.save(
        a,
        drawing(1),
        thumb: Uint8List.fromList([1]),
        name: '',
        finished: true,
      );
      await games.won('maze', 3);
      await pumpEventQueue();
      expect(badges.state.keys, {'drawings_1', 'games_1'});
      expect(badges.state.values.every((b) => !b.seen), isTrue);
      final at = badges.state['games_1']!.at;
      await badges.seen();
      await works.throwAway(a);
      await games.won('quiz', 2);
      await pumpEventQueue();
      expect(badges.state.keys, {'drawings_1', 'games_1'});
      expect(badges.state['games_1']!.at, at);
      expect(badges.state['games_1']!.seen, isTrue);
      expect(badges.done(Deed.stars), 5);
    });

    test('the earlier time of two phones counts', () async {
      final badges = await badgesFor(
        MyShelf(memoryDatabase(), PretendServer().dio),
        MyGames(memoryDatabase()),
      );
      await badges.takeIn([
        {'badge': 'games_1', 'at': '2026-12-01T10:00:00Z'},
        {'badge': 'games_1', 'at': '2026-12-05T10:00:00Z'},
      ]);
      expect(badges.lines().single['at'], startsWith('2026-12-01T10:00:00'));
    });

    test('the server can add one of a kind the app knows', () {
      final settings = RemoteSettings.fromJson({
        'badges': [
          {'key': 'stories_80', 'count': 'stories', 'at': 80},
          {'key': 'songs_1', 'count': 'songs', 'at': 1},
        ],
      });
      expect(settings.badges.single.id, 'stories_80');
      expect(const RemoteSettings().badges, hasLength(15));
    });
  });

  group('The screens', () {
    setUpAll(loadFonts);
    late Artworks works;
    late MyGames games;

    setUp(() {
      final folder = PretendLibrary.newFolder();
      works = Artworks(memoryDatabase(), () async => folder);
      games = MyGames(memoryDatabase());
    });

    Future<void> mine(
      WidgetTester tester, {
      Size size = const Size(360, 740),
      double textScale = 1,
      String language = 'en',
    }) async {
      await openApp(
        tester,
        artworks: works,
        games: games,
        size: size,
        textScale: textScale,
        language: language,
        still: true,
      );
      await tester.tap(find.byIcon(Icons.favorite_rounded).last);
      await rest(tester);
    }

    testWidgets('a drawing is made, named, loved, thrown away and back', (
      tester,
    ) async {
      await mine(tester);
      expect(find.text('Your first picture will hang here.'), findsOneWidget);
      await tester.tap(find.text('Draw something new'));
      await rest(tester);
      await tester.tap(find.bySemanticsLabel('Empty sheet'));
      await rest(tester);
      Painting painting() => tester.widget<Paper>(find.byType(Paper)).painting;
      await tester.tap(find.byTooltip('Stickers'));
      await rest(tester);
      await tester.tap(find.bySemanticsLabel('Rainbow'));
      await rest(tester);
      await tester.tapAt(tester.getCenter(find.byType(Paper)));
      await rest(tester);
      final put = painting().steps.single as StickerStep;
      expect((put.sticker, put.size), (Sticker.rainbow, 400));
      await tester.ensureVisible(find.byTooltip('Paper'));
      await tester.tap(find.byTooltip('Paper'));
      await rest(tester);
      await tester.tap(find.bySemanticsLabel('Night'));
      await rest(tester);
      expect(painting().steps.last, isA<GroundStep>());
      await tester.tap(find.byTooltip('Done'));
      await until(
        tester,
        () => find.text('Give it a name').evaluate().isNotEmpty,
      );
      await tester.ensureVisible(find.text('Give it a name'));
      await tester.tap(find.text('Give it a name'));
      await rest(tester);
      await tester.tap(find.text('Rocket'));
      await rest(tester);
      expect(works.state.single.name, 'w:rocket');
      expect(works.state.single.finished, isTrue);
      await tester.ensureVisible(find.text('My pictures'));
      await tester.tap(find.text('My pictures'));
      await rest(tester);

      await tester.tap(find.byType(WorkTile));
      await rest(tester);
      expect(find.text('Rocket'), findsOneWidget);
      await tester.ensureVisible(find.text('Add to my favourites'));
      await tester.tap(find.text('Add to my favourites'));
      await rest(tester);
      expect(works.state.single.heart, isTrue);
      await tester.ensureVisible(find.text('Into the bin'));
      await tester.tap(find.text('Into the bin'));
      await rest(tester);
      expect(works.state, isEmpty);
      await tester.ensureVisible(find.text('Bring it back'));
      await tester.tap(find.text('Bring it back'));
      await rest(tester);
      expect(works.state.single.name, 'w:rocket');
    });

    testWidgets('an empty sheet that stays empty is not kept', (tester) async {
      await mine(tester);
      await tester.tap(find.text('Draw something new'));
      await rest(tester);
      await tester.tap(find.bySemanticsLabel('Empty sheet'));
      await rest(tester);
      await tester.tap(find.byTooltip('Done'));
      await rest(tester);
      expect(find.byType(Paper), findsNothing);
      expect(works.state, isEmpty);
      expect(works.held, isEmpty);
    });

    testWidgets('two hundred pictures scroll', (tester) async {
      await tester.runAsync(() async {
        for (var i = 0; i < 200; i++) {
          await works.save(
            '$i',
            drawing(1),
            thumb: linesFile,
            name: 'w:sun',
            finished: i.isEven,
          );
        }
      });
      await mine(tester);
      await tester.ensureVisible(find.text('Show all'));
      await tester.tap(find.text('Show all'));
      await rest(tester);
      expect(find.byType(WorkTile).evaluate().length, lessThan(40));
      await tester.fling(
        find.byType(CustomScrollView).last,
        const Offset(0, -4000),
        8000,
      );
      await tester.pumpAndSettle();
      await tester.fling(
        find.byType(CustomScrollView).last,
        const Offset(0, 9000),
        9000,
      );
      await tester.pumpAndSettle();
      await tester.tap(find.text('Bin'));
      await rest(tester);
      expect(find.text('The bin is empty.'), findsOneWidget);
    });

    for (final (size, scale, language) in [
      (const Size(320, 568), 2.0, 'ta'),
      (const Size(740, 360), 1.3, 'en'),
      (const Size(800, 1280), 1.0, 'ta'),
    ]) {
      testWidgets('fit $size with letters × $scale in $language', (
        tester,
      ) async {
        final reader = tester.ensureSemantics();
        await tester.runAsync(() async {
          await works.save(
            'x',
            drawing(1),
            thumb: linesFile,
            name: 'copy:w:butterfly',
          );
          await games.won('maze', 3);
        });
        Future<void> good() async {
          await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
          await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
        }

        await mine(tester, size: size, textScale: scale, language: language);
        for (final way in [
          '/gallery',
          '/picture/x',
          '/badges',
          '/new-drawing',
          '/new-drawing/meadow',
          '/draw/x',
        ]) {
          await good();
          final app = tester.widget<MaterialApp>(find.byType(MaterialApp));
          (app.routerConfig! as dynamic).go(way);
          await rest(tester);
        }
        expect(find.byType(Paper), findsOneWidget);
        await good();
        await tester.tap(find.byIcon(Icons.check_rounded));
        await rest(tester);
        await good();
        reader.dispose();
      });
    }
  });
}
