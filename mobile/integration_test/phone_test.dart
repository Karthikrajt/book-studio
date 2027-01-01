// Runs the real app on an Android phone (an emulator on GitHub), with the plugins that play sounds and keep things. The server
// it talks to lives inside this test:
//   flutter test integration_test --dart-define=SERVER=http://127.0.0.1:8099
import 'dart:convert';
import 'dart:io';
import 'dart:math';
import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:crypto/crypto.dart';
import 'package:flutter/services.dart' show rootBundle;
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:kids/draw/areas.dart';
import 'package:kids/draw/painting.dart';
import 'package:kids/listen/listening.dart';
import 'package:kids/main.dart' as app;
import 'package:material_ui/material_ui.dart';

/// A tone of [ms] milliseconds as a WAV file.
Uint8List tone(int ms, int pitch) {
  const rate = 16000;
  final count = rate * ms ~/ 1000;
  final file = ByteData(44 + count * 2);
  void word(int at, String text) {
    for (final (i, c) in text.codeUnits.indexed) {
      file.setUint8(at + i, c);
    }
  }

  word(0, 'RIFF');
  file.setUint32(4, 36 + count * 2, Endian.little);
  word(8, 'WAVEfmt ');
  file.setUint32(16, 16, Endian.little);
  file.setUint16(20, 1, Endian.little);
  file.setUint16(22, 1, Endian.little);
  file.setUint32(24, rate, Endian.little);
  file.setUint32(28, rate * 2, Endian.little);
  file.setUint16(32, 2, Endian.little);
  file.setUint16(34, 16, Endian.little);
  word(36, 'data');
  file.setUint32(40, count * 2, Endian.little);
  for (var i = 0; i < count; i++) {
    file.setInt16(
      44 + i * 2,
      (sin(2 * pi * pitch * i / rate) * 8000).round(),
      Endian.little,
    );
  }
  return file.buffer.asUint8List();
}

/// A page to colour in its full size: a line down the middle, and the map of its two halves.
Future<Uint8List> page(Color left, Color right, Color? line) async {
  final recorder = ui.PictureRecorder();
  final canvas = Canvas(recorder)
    ..drawRect(const Rect.fromLTWH(0, 0, 700, 1900), Paint()..color = left)
    ..drawRect(const Rect.fromLTWH(700, 0, 700, 1900), Paint()..color = right);
  if (line != null) {
    canvas.drawRect(
      const Rect.fromLTWH(695, 0, 10, 1900),
      Paint()..color = line,
    );
  }
  final image = await recorder.endRecording().toImage(1400, 1900);
  final png = await image.toByteData(format: ui.ImageByteFormat.png);
  return png!.buffer.asUint8List();
}

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  testWidgets('a page is filled quickly in its full size', (tester) async {
    const white = Color(0xFFFFFFFF);
    final areas = await Areas.read(
      await page(const Color(0xFF000100), const Color(0xFF000200), null),
    );
    final lines = await page(white, white, const Color(0xFF000000));
    final codec = await ui.instantiateImageCodec(lines);
    final painting = Painting(
      width: 1400,
      height: 1900,
      areas: areas,
      lines: (await codec.getNextFrame()).image,
    );
    await painting.open();
    final times = <int>[];
    for (var i = 0; i < 60; i++) {
      final clock = Stopwatch()..start();
      await painting.fill(
        Offset(i.isEven ? 10 : 1390, 10),
        Color(0xFF000000 + i * 4000),
      );
      times.add(clock.elapsedMilliseconds);
    }
    times.sort();
    debugPrint(
      'Filling half a page: middle ${times[30]} ms, worst ${times.last} ms',
    );
    final clock = Stopwatch()..start();
    final png = await painting.toPng();
    debugPrint('The whole picture as a file: ${clock.elapsedMilliseconds} ms');
    expect(png.length, greaterThan(1000));
    for (var i = 0; i < 60; i++) {
      await painting.undo();
    }
    expect(painting.isEmpty, isTrue);
    painting.dispose();
  });

  testWidgets('a recorded story is read aloud to its end on a real phone', (
    tester,
  ) async {
    final files = <String, Uint8List>{};
    String keep(Uint8List bytes) {
      final name = '${sha256.convert(bytes)}';
      files[name] = bytes;
      return name;
    }

    final image = keep(
      (await rootBundle.load('assets/pictures/brothers.webp')).buffer
          .asUint8List(),
    );
    final picture = {
      'small': image,
      'large': image,
      'width': 1000,
      'height': 1000,
    };
    final card = {
      'id': '7f9c2a7e-0000-4000-8000-000000000001',
      'kind': 'story',
      'name': 'The red button',
      'cover': image,
    };
    final answers = {
      '/config': {'accountRule': 'off', 'phoneVoice': true},
      '/home': {
        'rows': [
          {
            'key': 'new',
            'books': [card],
          },
        ],
      },
      '/books': {
        'books': [card],
        'more': false,
      },
      '/books/${card['id']}': {
        ...card,
        'release': 1,
        'blurb': 'Look twice.',
        'language': 'English',
        'ageFrom': 3,
        'ageTo': 6,
        'languages': <Object>[],
        'ai': 'Made for a test.',
        'cover': picture,
        'pages': [
          for (final page in [1, 2])
            {'number': page, 'text': 'Page $page.', 'picture': picture},
        ],
        'music': keep(tone(3000, 220)),
        'voices': [
          {
            'id': 'v',
            'name': 'Grandpa',
            'ai': false,
            'clips': [
              for (final page in [1, 2])
                {
                  'page': page,
                  'file': keep(tone(1500, 400 * page)),
                  'ms': 1500,
                },
            ],
          },
        ],
      },
    };
    final server = await HttpServer.bind('127.0.0.1', 8099);
    server.listen((request) async {
      final path = request.uri.path.replaceFirst('/api/mobile/v1', '');
      final file = files[path.replaceFirst('/files/', '')];
      final answer = answers[path];
      if (file != null) {
        request.response.add(file);
      } else if (answer != null) {
        request.response.headers.contentType = ContentType.json;
        request.response.write(jsonEncode(answer));
      } else {
        request.response.statusCode = 404;
      }
      await request.response.close();
    });

    Future<void> until(bool Function() what, String name) async {
      for (var i = 0; i < 150 && !what(); i++) {
        await tester.pump(const Duration(milliseconds: 200));
      }
      expect(what(), isTrue, reason: name);
    }

    app.main();
    await until(
      () => find.text('The red button').evaluate().isNotEmpty,
      'the book on the first screen',
    );
    await tester.tap(find.byIcon(Icons.headphones_rounded).last);
    await tester.pump(const Duration(seconds: 1));
    await until(
      () => find.text('The red button').evaluate().isNotEmpty,
      'the book in Listen',
    );
    await tester.tap(find.text('The red button').last);
    await until(
      () => find.byType(IconButton).evaluate().length > 2,
      'the player',
    );
    final player = tester
        .element(find.byType(IconButton).first)
        .read<ListenPlayer>();
    await until(() => player.state.playing, 'it begins');
    final began = DateTime.now();
    await until(
      () => player.state.page == 1 || player.state.stuck,
      'the second page',
    );
    expect(player.state.stuck, isFalse);
    // The first page was truly played, for about its own length.
    expect(DateTime.now().difference(began).inMilliseconds, greaterThan(1200));
    await until(() => player.state.ended || player.state.stuck, 'the end');
    expect(player.state.ended, isTrue);

    // Asking for the phone's own voice never breaks the app, whether this phone has one or not.
    debugPrint('The phone speaks English: ${player.state.phoneSpeaks}');
    await server.close(force: true);
  });
}
