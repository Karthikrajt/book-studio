import 'dart:async';
import 'dart:io';
import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:flutter_test/flutter_test.dart';
import 'package:kids/data/library.dart';
import 'package:kids/draw/areas.dart';
import 'package:kids/draw/artworks.dart';
import 'package:kids/draw/canvas_screen.dart';
import 'package:kids/draw/pages_screen.dart';
import 'package:kids/draw/painting.dart';
import 'package:kids/draw/paper.dart';
import 'package:kids/draw/steps.dart';
import 'package:material_ui/material_ui.dart' hide Step;

import 'support.dart';

const red = Color(0xFFE23B3B), blue = Color(0xFF2C6FD6);
const white = 0xFFFFFF;

Future<ui.Image> picture(Uint8List file) async =>
    (await (await ui.instantiateImageCodec(file)).getNextFrame()).image;

Future<Painting> newPainting([List<Step> steps = const []]) async {
  final painting = Painting(
    width: 100,
    height: 120,
    lines: await picture(linesFile),
    areas: await Areas.read(mapFile),
    steps: steps,
  );
  addTearDown(painting.dispose);
  await painting.open();
  return painting;
}

/// The colour at this place of the finished picture.
Future<int> dot(Painting painting, int x, int y) async {
  final image = await picture(await painting.toPng());
  final dots = (await image.toByteData())!;
  final at = (y * image.width + x) * 4;
  return dots.getUint32(at) >> 8;
}

int rgb(Color color) => color.toARGB32() & 0xFFFFFF;

StrokeStep line(double y, {Brush brush = Brush.brush, Color color = blue}) =>
    StrokeStep(brush, color, 10, [Offset(5, y), Offset(50, y), Offset(95, y)]);

/// Files and pictures go back and forth between the test's time and real time, so they need more rounds than a page of text.
Future<void> rest(WidgetTester tester) async {
  for (var i = 0; i < 7; i++) {
    await settle(tester);
  }
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  group('A picture', () {
    test('is filled up to its lines, and the lines stay', () async {
      final painting = await newPainting();
      await painting.fill(const Offset(10, 10), red);
      expect(await dot(painting, 3, 110), rgb(red));
      expect(await dot(painting, 48, 60), rgb(red));
      expect(await dot(painting, 49, 60), 0); // The line.
      expect(await dot(painting, 51, 60), white);
      await painting.fill(const Offset(-3, 10), blue); // Beside the page.
      expect(painting.steps, hasLength(1));
    });

    test(
      'has colours over one another, and the rubber brings back the paper',
      () async {
        final painting = await newPainting();
        await painting.add(line(60));
        expect(await dot(painting, 20, 60), rgb(blue));
        await painting.fill(const Offset(10, 10), red);
        expect(await dot(painting, 20, 60), rgb(red));
        expect(await dot(painting, 80, 60), rgb(blue));
        await painting.add(line(60, brush: Brush.rubber));
        expect(await dot(painting, 20, 60), white);
        expect(await dot(painting, 20, 20), rgb(red));
        expect(await dot(painting, 49, 60), 0);
        await painting.add(line(90, brush: Brush.marker));
        final over = await dot(painting, 20, 90);
        expect(over, isNot(anyOf(rgb(red), rgb(blue)))); // Seen through.
      },
    );

    test('goes sixty steps back and forward', () async {
      final painting = await newPainting();
      for (var i = 0; i < 60; i++) {
        await painting.fill(
          Offset(i.isEven ? 10 : 90, 10),
          Color(0xFF000000 + i + 1),
        );
      }
      expect(await dot(painting, 10, 50), 59);
      expect(await dot(painting, 90, 50), 60);
      for (var i = 0; i < 59; i++) {
        await painting.undo();
      }
      expect(await dot(painting, 10, 50), 1);
      expect(await dot(painting, 90, 50), white);
      await painting.undo();
      await painting.undo(); // Nothing is left to undo.
      expect((painting.canUndo, painting.isEmpty), (false, true));
      expect(await dot(painting, 10, 50), white);
      for (var i = 0; i < 60; i++) {
        await painting.redo();
      }
      expect(await dot(painting, 10, 50), 59);
      expect(await dot(painting, 90, 50), 60);
      await painting.undo();
      await painting.add(line(60)); // Something new: nothing to do again.
      expect(painting.canRedo, isFalse);
      expect(painting.steps, hasLength(60));
    });

    test('can start again, and that can be undone', () async {
      final painting = await newPainting();
      for (var i = 0; i < 30; i++) {
        await painting.fill(const Offset(10, 10), red);
      }
      await painting.add(const ClearStep());
      expect(await dot(painting, 10, 10), white);
      expect(painting.isEmpty, isTrue);
      await painting.add(line(60));
      expect(await dot(painting, 10, 10), white);
      await painting.undo();
      await painting.undo();
      expect(await dot(painting, 10, 10), rgb(red));
    });

    test('touches that come quickly keep their order', () async {
      final painting = await newPainting();
      final all = [
        painting.fill(const Offset(10, 10), red),
        painting.fill(const Offset(10, 10), blue),
        painting.undo(),
        painting.add(line(60)),
      ];
      await Future.wait(all);
      expect(painting.steps, hasLength(2));
      expect(await dot(painting, 10, 10), rgb(red));
      expect(await dot(painting, 10, 60), rgb(blue));
    });

    test(
      'is the same after it was kept, and steps of a later app are left out',
      () {
        const sheet = Sheet(width: 100, height: 120, lines: 'l', map: 'm');
        final steps = [
          const FillStep(3, 4, red),
          line(60, brush: Brush.pencil),
          const ClearStep(),
        ];
        final back = KeptPicture.fromBytes(KeptPicture(sheet, steps).toBytes());
        expect(
          (
            back.sheet.width,
            back.sheet.height,
            back.sheet.lines,
            back.sheet.map,
          ),
          (100, 120, 'l', 'm'),
        );
        expect(
          [for (final s in back.steps) s.toJson()],
          [for (final s in steps) s.toJson()],
        );
        expect(Step.of({'k': 'glitter', 'x': 1}), isNull);
        expect(
          Step.of({
            'k': 'brush',
            'c': 1,
            's': 2,
            'p': [1],
          }),
          isNull,
        );
        expect(Step.of('?'), isNull);
      },
    );
  });

  group('Saving', () {
    late Directory folder;
    late Artworks works;
    const sheet = Sheet(width: 100, height: 120);
    final thumb = Uint8List.fromList([1, 2, 3]);

    setUp(() {
      folder = PretendLibrary.newFolder();
      works = Artworks(memoryDatabase(), () async => folder);
      addTearDown(works.close);
    });

    Future<void> save(List<Step> steps) => works.save(
      'a',
      KeptPicture(sheet, steps),
      thumb: thumb,
      book: 'b',
      page: 1,
      name: 'Bear',
    );

    test('a damaged file never costs more than the last save', () async {
      await save([line(10)]);
      await save([line(10), line(20)]);
      expect((await works.open('a'))!.steps, hasLength(2));
      final file = File('${folder.path}/artworks/a.steps');
      file.writeAsBytesSync(file.readAsBytesSync().sublist(0, 20));
      expect((await works.open('a'))!.steps, hasLength(1));
      file.deleteSync(); // Killed between the two renames.
      expect((await works.open('a'))!.steps, hasLength(1));
      expect(await works.open('other'), isNull);
    });

    test('opened again at once, it waits for its last marks', () async {
      final saving = Completer<void>();
      works.held.add('a');
      final gone = works.letGo('a', saving.future);
      KeptPicture? back;
      final opening = works.open('a').then((it) => back = it);
      await save([line(10)]);
      expect(back, isNull);
      saving.complete();
      await (gone, opening).wait;
      expect(back!.steps, hasLength(1));
      expect(works.held, isEmpty);
    });

    test('the bin gives back what was thrown away', () async {
      await save([line(10)]);
      expect(works.of('b', 1)?.name, 'Bear');
      await works.throwAway('a');
      expect(works.state, isEmpty);
      await works.throwAway('a', away: false);
      expect(works.state.single.finished, isFalse);
    });

    test('every picture gets a name of its own', () {
      final names = {for (var i = 0; i < 200; i++) Artworks.newId()};
      expect(names, hasLength(200));
      expect(
        names.every(
          (n) => RegExp(
            r'^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$',
          ).hasMatch(n),
        ),
        isTrue,
      );
    });
  });

  group('The screens', () {
    setUpAll(loadFonts);
    late PretendLibrary books;
    late Artworks works;
    late Library library;

    setUp(() {
      books = PretendLibrary();
      books.books = [
        books.book(
          'fish',
          'Under the sea',
          kind: 'colouring',
          pages: ['', ''],
          canColour: true,
        ),
      ];
      final folder = PretendLibrary.newFolder();
      works = Artworks(memoryDatabase(), () async => folder);
      library = books.library();
    });

    Future<void> see(
      WidgetTester tester, {
      Size size = const Size(360, 740),
      double textScale = 1,
      String language = 'en',
    }) async {
      await openApp(
        tester,
        library: library,
        artworks: works,
        size: size,
        textScale: textScale,
        language: language,
      );
      await tester.tap(find.byIcon(Icons.brush_rounded).last);
      await rest(tester);
    }

    Future<void> firstPage(WidgetTester tester) async {
      await tester.tapAt(
        tester.getTopLeft(find.byType(GridView)) + const Offset(60, 60),
      );
      await rest(tester);
    }

    Future<void> openPage(WidgetTester tester) async {
      await tester.tap(find.text('Under the sea').last);
      await rest(tester);
      await tester.tap(find.byIcon(Icons.brush_rounded).last);
      await rest(tester);
      await firstPage(tester);
      await rest(tester);
    }

    /// A place on the paper, as shares of it.
    Offset at(WidgetTester tester, double x, double y) {
      final paper = tester.getRect(find.byType(Paper));
      final painting = tester.widget<Paper>(find.byType(Paper)).painting;
      final scale =
          (paper.width / painting.width) < (paper.height / painting.height)
          ? paper.width / painting.width
          : paper.height / painting.height;
      return paper.center +
          Offset(
            (x - .5) * painting.width * scale,
            (y - .5) * painting.height * scale,
          );
    }

    Painting painting(WidgetTester tester) =>
        tester.widget<Paper>(find.byType(Paper)).painting;

    testWidgets('a page is coloured, closed, and goes on where it was', (
      tester,
    ) async {
      await see(tester);
      await openPage(tester);
      await tester.tapAt(at(tester, .2, .2));
      await rest(tester);
      expect(painting(tester).steps.single, isA<FillStep>());

      await tester.tap(find.byTooltip('Brush'));
      await tester.pump();
      await tester.tap(find.byTooltip('Brush')); // Once more: its widths.
      await tester.pump();
      await tester.tap(find.byTooltip('Line 5'));
      await tester.pump();
      await tester.tap(find.byTooltip('Yellow'));
      await tester.pump();
      await tester.dragFrom(at(tester, .2, .5), const Offset(80, 10));
      await rest(tester);
      final stroke = painting(tester).steps.last as StrokeStep;
      expect((stroke.brush, stroke.size), (Brush.brush, 120));
      expect(stroke.points.length, greaterThan(1));

      await tester.tap(find.byTooltip('Undo'));
      await rest(tester);
      await tester.tap(find.byTooltip('Do it again'));
      await rest(tester);
      await tester.tap(find.byTooltip('Back'));
      await rest(tester);
      await until(tester, () => works.state.isNotEmpty);
      expect(works.state.single.page, 1);

      await firstPage(tester);
      await rest(tester);
      expect(painting(tester).steps, hasLength(2));
      await tester.tap(find.byTooltip('Start again'));
      await rest(tester);
      await tester.tap(find.text('Yes, start again'));
      await rest(tester);
      expect(painting(tester).isEmpty, isTrue);
      await tester.tap(find.byTooltip('Undo'));
      await rest(tester);
      expect(painting(tester).steps, hasLength(2));
    });

    testWidgets('two fingers move the paper and leave no mark', (tester) async {
      await see(tester);
      await openPage(tester);
      await tester.tap(find.byTooltip('Pencil'));
      await tester.pump();
      final one = await tester.startGesture(at(tester, .3, .5), pointer: 7);
      await one.moveBy(const Offset(12, 0));
      final two = await tester.startGesture(at(tester, .7, .5), pointer: 8);
      await one.moveBy(const Offset(-60, 0));
      await two.moveBy(const Offset(60, 0));
      await two.up();
      await one.moveBy(
        const Offset(20, 20),
      ); // One finger is left: still no line.
      await one.up();
      await rest(tester);
      expect(painting(tester).steps, isEmpty);
      expect(painting(tester).live, isNull);
      await tester.dragFrom(at(tester, .5, .5), const Offset(30, 0));
      await rest(tester);
      final stroke = painting(tester).steps.single as StrokeStep;
      // Larger on the screen means a shorter line on the page.
      expect(stroke.points.last.dx - stroke.points.first.dx, lessThan(9));
    });

    testWidgets(
      'a picture that was begun opens without a network and without its book',
      (tester) async {
        await see(tester);
        await openPage(tester);
        await tester.tapAt(at(tester, .2, .2));
        await rest(tester);
        await tester.tap(find.byTooltip('Back'));
        await rest(tester);
        books.online = false;
        await tester.pumpWidget(const SizedBox()); // The app is closed.
        await openApp(tester, library: library, artworks: works);
        await tester.tap(find.byIcon(Icons.brush_rounded).last);
        await rest(tester);
        expect(find.text('Carry on'), findsOneWidget);
        await tester.tap(find.byType(OwnPicture));
        await rest(tester);
        expect(painting(tester).steps, hasLength(1));
      },
    );

    testWidgets('a grown-up saves the finished picture as a photo', (
      tester,
    ) async {
      await see(tester);
      final saved = <Uint8List>[];
      await openPage(tester);
      await tester.tapAt(at(tester, .2, .2));
      await rest(tester);
      await tester.tap(find.byTooltip('Done'));
      await rest(tester);
      await until(
        tester,
        () => find.text('What a picture!').evaluate().isNotEmpty,
      );
      expect(works.state.single.finished, isTrue);
      await tester.tap(find.text('Save as a photo'));
      await rest(tester);
      final sum = tester
          .widget<Text>(find.textContaining('×'))
          .data!
          .split(' × ')
          .map(int.parse);
      expect(saved, isEmpty);
      await tester.enterText(find.byType(TextField), '${sum.first * sum.last}');
      await tester.tap(find.text('Go on'));
      await rest(tester);
      // There is no photo app in a test, and that is said in words.
      expect(
        find
                .textContaining('It didn’t work', findRichText: true)
                .evaluate()
                .length +
            find.textContaining("didn't work").evaluate().length,
        1,
      );
      await tester.tap(find.text('Go on colouring'));
      await rest(tester);
      expect(find.byType(CanvasScreen), findsOneWidget);
    });

    for (final (size, scale, language) in [
      (const Size(320, 568), 2.0, 'ta'),
      (const Size(740, 360), 1.3, 'ta'),
      (const Size(800, 1280), 1.0, 'en'),
    ]) {
      testWidgets('fits $size with letters × $scale in $language', (
        tester,
      ) async {
        await see(tester, size: size, textScale: scale, language: language);
        await tester.ensureVisible(find.text('Under the sea').last);
        await tester.drag(find.byType(CustomScrollView), const Offset(0, -130));
        await tester.pumpAndSettle();
        await tester.tap(find.text('Under the sea').last);
        await rest(tester);
        await tester.tap(find.byIcon(Icons.brush_rounded).last);
        await rest(tester);
        await tester.tapAt(
          tester.getTopLeft(find.byType(GridView)) + const Offset(60, 60),
        );
        await rest(tester);
        expect(find.byType(Paper), findsOneWidget);
        for (final tool in [Icons.edit_rounded, Icons.edit_rounded]) {
          await tester.tap(find.byIcon(tool));
          await tester.pump();
        }
        await tester.tap(find.byIcon(Icons.check_rounded));
        await rest(tester);
        expect(find.byType(Paper), findsNothing);
      });
    }
  });
}
