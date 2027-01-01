import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:google_mobile_ads/google_mobile_ads.dart';
import 'package:kids/ads/ads.dart';
import 'package:kids/ads/google_ads.dart';
import 'package:kids/data/library.dart';
import 'package:kids/data/remote_settings.dart';
import 'package:kids/parts/part.dart';
import 'package:material_ui/material_ui.dart';

import 'draw_test.dart' show rest;
import 'support.dart';

String config({bool on = true}) => jsonEncode({
  'ads': {
    'on': on,
    'places': ['stories_list', 'colouring_list', 'reader', 'mine'],
    'minSecondsBetween': 0,
  },
});

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  final ad = find.byKey(const ValueKey('an ad'));

  test('every request is for a child', () {
    expect(childrensAds.ageRestrictedTreatment, AgeRestrictedTreatment.child);
    expect(childrensAds.maxAdContentRating, 'G');
    expect(childrensRequest.nonPersonalizedAds, isTrue);
    expect(childrensRequest.keywords, isNull);
  });

  test('the advertising number of the phone is never asked for', () {
    final manifest = File('android/app/src/main/AndroidManifest.xml')
        .readAsStringSync();
    for (final name in [
      'com.google.android.gms.permission.AD_ID',
      'android.permission.ACCESS_ADSERVICES_AD_ID',
      'android.permission.ACCESS_ADSERVICES_ATTRIBUTION',
      'android.permission.ACCESS_ADSERVICES_TOPICS',
    ]) {
      expect(manifest, contains('"$name" tools:node="remove"'));
    }
  });

  test('two ads keep their time apart', () async {
    final source = PretendAds();
    final ads = Ads(source);
    const hour = Duration(hours: 1);
    final both = await Future.wait([
      ads.ask(AdSpot.stories, hour),
      ads.ask(AdSpot.colouring, hour),
    ]);
    expect(both.nonNulls, hasLength(1));
    expect(source.shown, 1);
    expect(await ads.ask(AdSpot.stories, hour), isNull);
    expect(source.asked, hasLength(2));
    expect(await ads.ask(AdSpot.stories, Duration.zero), isNotNull);
  });

  group('On the screens', () {
    setUpAll(loadFonts);
    late PretendLibrary books;
    late PretendAds ads;
    late PretendServer server;
    late SettingsCubit settings;

    setUp(() {
      books = PretendLibrary();
      books.books = [
        books.book('button', 'The red button'),
        books.book(
          'sea',
          'Under the sea',
          kind: 'colouring',
          pages: ['', ''],
          canColour: true,
        ),
      ];
      books.games = [books.game('maze', 'maze')];
      ads = PretendAds();
      server = PretendServer(config());
      settings = SettingsCubit(memoryDatabase(), server.dio);
    });

    Future<void> open(WidgetTester tester) async {
      await tester.runAsync(settings.start);
      await openApp(
        tester,
        settings: settings,
        library: books.library(),
        ads: ads,
        size: const Size(390, 1600),
        still: true,
      );
      await rest(tester);
    }

    Future<void> go(WidgetTester tester, String way) async {
      final app = tester.widget<MaterialApp>(find.byType(MaterialApp));
      (app.routerConfig! as dynamic).go(way);
      await rest(tester);
    }

    testWidgets('two lists have one, and no other screen ever', (tester) async {
      await open(tester);
      for (final way in [Part.stories.path, Part.colour.path]) {
        await go(tester, way);
        expect(ad, findsOneWidget, reason: way);
        expect(find.text('Ad'), findsOneWidget);
        // Far enough from the nearest book.
        final gap =
            tester.getTopLeft(find.text('Ad')).dy -
            tester
                .getBottomLeft(
                  find.text(
                    way == Part.stories.path
                        ? 'The red button'
                        : 'Under the sea',
                  ),
                )
                .dy;
        expect(gap, greaterThanOrEqualTo(24));
      }
      expect(ads.shown, 1); // The one of the left screen is gone.
      final asked = ads.asked.length;
      for (final way in [
        '/',
        '/listen',
        '/play',
        '/mine',
        '/book/button',
        '/read/button',
        '/hear/button',
        '/pages/sea',
        '/canvas/sea/1',
        '/game/maze',
        '/gallery',
        '/badges',
        '/new-drawing',
        '/new-drawing/blank',
        '/grown-ups',
      ]) {
        await go(tester, way);
        expect(ad, findsNothing, reason: way);
      }
      expect(ads.asked, hasLength(asked));
      expect(ads.shown, 0);
    });

    testWidgets('none when the owner says so, and none without a network', (
      tester,
    ) async {
      server.answer = config(on: false);
      await open(tester);
      await go(tester, Part.stories.path);
      expect(ads.asked, isEmpty);
      final without = tester
          .state<ScrollableState>(find.byType(Scrollable).first)
          .position
          .maxScrollExtent;

      ads.fails = true;
      settings.emit(RemoteSettings.fromJson(jsonDecode(config()) as Json));
      await rest(tester);
      expect(ads.asked, [AdSpot.stories]);
      expect(ad, findsNothing);
      expect(find.text('Ad'), findsNothing);
      expect(
        tester
            .state<ScrollableState>(find.byType(Scrollable).first)
            .position
            .maxScrollExtent,
        without, // No gap.
      );
    });

    testWidgets('switched off while it is seen, it goes', (tester) async {
      await open(tester);
      await go(tester, Part.stories.path);
      expect(ad, findsOneWidget);
      settings.emit(const RemoteSettings());
      await rest(tester);
      expect(ad, findsNothing);
      expect(ads.shown, 0);
    });
  });
}
