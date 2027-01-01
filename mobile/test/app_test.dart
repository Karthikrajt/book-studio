import 'dart:convert';
import 'dart:io';
import 'dart:ui';

import 'package:flutter_test/flutter_test.dart';
import 'package:kids/look/look.dart';
import 'package:kids/parts/home_screen.dart';
import 'package:kids/parts/part.dart';

import 'support.dart';

void main() {
  setUpAll(loadFonts);

  testWidgets('every crayon opens its part, and the button leads home', (
    tester,
  ) async {
    await openApp(tester);
    expect(find.byType(HomeScreen), findsOneWidget);
    for (final sentence in {
      'Stories': 'Stories to read will be here soon.',
      'Colour': 'Pictures to colour will be here soon.',
      'Listen': 'Stories to hear will be here soon.',
      'Play': 'Puzzles and games will be here soon.',
      'Mine': 'Your first picture will hang here.',
    }.entries) {
      await tester.tap(find.bySemanticsLabel(sentence.key).last);
      await tester.pumpAndSettle();
      expect(find.text(sentence.value), findsOneWidget);
    }
    await tester.tap(find.bySemanticsLabel('Play').last);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Go home'));
    await tester.pumpAndSettle();
    expect(find.byType(HomeScreen), findsOneWidget);
  });

  testWidgets('a screen reader hears each crayon, and which one is chosen', (
    tester,
  ) async {
    final reader = tester.ensureSemantics();
    await openApp(tester);
    await tester.tap(find.bySemanticsLabel('Listen'));
    await tester.pumpAndSettle();
    expect(
      tester.getSemantics(find.bySemanticsLabel('Listen').last),
      isSemantics(isButton: true, isSelected: true, hasTapAction: true),
    );
    reader.dispose();
  });

  for (final language in ['en', 'ta']) {
    for (final size in const [
      Size(360, 640),
      Size(800, 1280),
      Size(740, 360),
    ]) {
      for (final textScale in [1.0, 2.0]) {
        testWidgets(
          'fits: $language ${size.width.toInt()} × ${size.height.toInt()}, text × $textScale',
          (tester) async {
            final reader = tester.ensureSemantics();
            await openApp(
              tester,
              size: size,
              language: language,
              textScale: textScale,
              still: true,
            );
            for (final part in [null, ...Part.values]) {
              if (part != null) {
                await tester.tap(find.byIcon(part.icon).last);
                await tester.pumpAndSettle();
              }
              // Nothing ran out of its place: the test framework reports that as a failure by itself.
              await expectLater(
                tester,
                meetsGuideline(androidTapTargetGuideline),
              );
              await expectLater(
                tester,
                meetsGuideline(labeledTapTargetGuideline),
              );
            }
            reader.dispose();
          },
        );
      }
    }
  }

  test('words can be read on every colour they stand on', () {
    double light(Color c) => c.computeLuminance() + .05;
    double contrast(Color a, Color b) {
      final (x, y) = (light(a), light(b));
      return x > y ? x / y : y / x;
    }

    for (final part in Part.values) {
      expect(contrast(part.onCrayon, part.crayon), greaterThanOrEqualTo(4.5));
      expect(contrast(part.onGround, part.ground), greaterThanOrEqualTo(4.5));
    }
    expect(contrast(Hue.line, Hue.yellow), greaterThanOrEqualTo(4.5));
  });

  test('every English sentence has its Tamil one', () {
    Set<String> keys(String language) => (jsonDecode(
      File('lib/l10n/app_$language.arb').readAsStringSync(),
    ) as Map<String, dynamic>).keys.where((k) => !k.startsWith('@')).toSet();
    expect(keys('ta'), keys('en'));
  });
}
