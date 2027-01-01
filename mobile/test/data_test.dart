import 'dart:io';
import 'dart:typed_data';

import 'package:crypto/crypto.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:kids/data/pictures.dart';
import 'package:kids/data/remote_settings.dart';
import 'package:kids/shared/entitlements.dart';
import 'package:kids/shared/version.dart';

import 'support.dart';

const _config =
    '{"accountRule":"optional","googleClientId":"client","minAppVersion":"9.0.0","serverTime":"2027-03-01T08:00:00Z","features":["standard"],'
    '"ads":{"on":true,"places":["stories_list"],"minSecondsBetween":120},"somethingNew":{"x":1}}';

void main() {
  setUpAll(loadFonts);

  test('the server\'s answer is kept for a start without a network', () async {
    final database = memoryDatabase();
    final server = PretendServer(_config);
    final first = SettingsCubit(database, server.dio);
    await first.start();
    expect(first.state.googleClientId, 'client');
    expect(first.state.showsAdsIn('stories_list'), isTrue);
    expect(first.state.showsAdsIn('reader'), isFalse);

    await first.refresh();
    expect(server.asked, 1, reason: 'at most once an hour');

    server.answer = null;
    final later = SettingsCubit(database, server.dio);
    await later.start();
    expect(later.state.minAppVersion, '9.0.0');
  });

  test(
    'the very first start without a network offers no account and shows no ad',
    () async {
      final settings = SettingsCubit(memoryDatabase(), PretendServer().dio);
      await settings.start();
      expect(settings.state.googleClientId, isNull);
      expect(settings.state.adPlaces, isEmpty);
      expect(settings.state.updateNeeded, isFalse);
    },
  );

  test('a strange answer is never kept', () async {
    final database = memoryDatabase();
    await SettingsCubit(database, PretendServer(_config).dio).start();
    for (final odd in [
      '<html>Sign in to this Wi-Fi</html>',
      '[]',
      '{"minAppVersion":7}',
      '',
    ]) {
      final settings = SettingsCubit(database, PretendServer(odd).dio);
      await settings.start();
      expect(settings.state.minAppVersion, '9.0.0', reason: odd);
    }
  });

  test('a recording that is wanted twice at once is fetched once', () async {
    final place = Directory.systemTemp.createTempSync('sounds');
    addTearDown(() => place.deleteSync(recursive: true));
    final bytes = Uint8List(200000);
    final hash = '${sha256.convert(bytes)}';
    final server = PretendServer()..answers = (_) => (200, bytes);
    final box = PictureBox(server.dio, () async => place);

    // The book is being kept while its first page is already read aloud.
    final sounds = await Future.wait([
      box.keepSounds([hash]).then((_) => box.sound(hash)),
      box.sound(hash),
      box.sound(hash),
    ]);

    expect(server.asked, 1);
    expect(sounds.first.lengthSync(), bytes.length);
  });

  test('without ads one day, no place shows any', () {
    const settings = RemoteSettings(
      features: ['no_ads'],
      adPlaces: ['stories_list'],
    );
    expect(settings.showsAdsIn('stories_list'), isFalse);
  });

  testWidgets('home asks for an update and everything still opens', (
    tester,
  ) async {
    final settings = SettingsCubit(
      memoryDatabase(),
      PretendServer(_config).dio,
    );
    await tester.runAsync(settings.start);
    await openApp(tester, settings: settings);
    expect(find.textContaining('newer app'), findsOneWidget);
    await tester.tap(find.bySemanticsLabel('Stories'));
    await tester.pumpAndSettle();
    expect(find.text('Stories to read will be here soon.'), findsOneWidget);
  });

  test('versions are compared by number', () {
    expect(isOlder('1.9.0', '1.10.0'), isTrue);
    expect(isOlder('1.10', '1.10.0'), isFalse);
    expect(isOlder('2.0.0', '1.10.0'), isFalse);
    expect(isOlder('1.0.0', ''), isFalse);
    expect(
      File('pubspec.yaml').readAsStringSync(),
      contains('version: $appVersion+'),
    );
  });
}
