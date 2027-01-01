import 'dart:async';
import 'dart:ui' as ui;

import 'package:flutter/foundation.dart';
import 'package:flutter/painting.dart';

import 'areas.dart';
import 'steps.dart';

/// A picture while it is being made: its steps, how many of them count now, and the line that is being drawn.
class Painting extends ChangeNotifier {
  Painting({
    required this.width,
    required this.height,
    this.areas,
    this.lines,
    List<Step> steps = const [],
  }) : _steps = [...steps],
       _now = steps.length;

  final int width, height;

  /// Null on an empty sheet: there a fill colours the paper, below everything that is drawn.
  final Areas? areas;

  /// The drawing, black on white. It is laid over the picture and never changes.
  final ui.Image? lines;

  final List<Step> _steps;
  int _now;
  MarkStep? live;

  /// The picture as it was after some steps, so that not every step is drawn each time.
  List<(int after, ui.Image image)> _shots = [];
  static const _many = 25, _shotsKept = 3;

  Future<void> _work = Future.value();
  bool _over = false;

  List<Step> get steps => _steps.sublist(0, _now);
  bool get canUndo => _now > 0;
  bool get canRedo => _now < _steps.length;
  bool get isEmpty => _now == 0 || _steps[_now - 1] is ClearStep;

  /// Grows with every change that is worth saving.
  int changes = 0;

  /// Gets the picture ready to be shown.
  Future<void> open() => _do(() => _settle(_now));

  Future<void> add(Step step) => _do(() async {
    _steps
      ..removeRange(_now, _steps.length)
      ..add(step);
    await _settle(_now + 1);
  });

  /// A finger fills the area below it.
  Future<void> fill(Offset at, Color color) {
    final (x, y) = (at.dx.floor(), at.dy.floor());
    if (x < 0 || y < 0 || x >= width || y >= height) return Future.value();
    return add(FillStep(x, y, color));
  }

  Future<void> undo() =>
      _do(() async => canUndo ? await _settle(_now - 1) : null);
  Future<void> redo() =>
      _do(() async => canRedo ? await _settle(_now + 1) : null);

  void begin(MarkStep mark) {
    live = mark;
    notifyListeners();
  }

  void move(Offset to) {
    live?.move(to);
    notifyListeners();
  }

  Future<void> end() async {
    final mark = live;
    if (mark == null) return;
    await add(mark);
  }

  /// A second finger landed: what the first one began was not meant as a line.
  void dropLive() {
    live = null;
    notifyListeners();
  }

  /// One after another, in the order of the touches.
  Future<void> _do(Future<void> Function() what) =>
      _work = _work.then((_) async {
        if (_over) return;
        await what();
      });

  /// Makes sure that everything for showing [count] steps is there, and only then shows them.
  Future<void> _settle(int count) async {
    final shots = [..._shots.where((shot) => shot.$1 <= count)];
    var first = _first(count, shots);
    await _shapes(first, count);
    if (_over) return;
    if (count - first > _many) {
      // A few steps stay outside, so that undoing them costs nothing.
      first = count - 5;
      final shot = await _draw(first, shots);
      if (_over) return shot.dispose();
      shots.add((first, shot));
      if (shots.length > _shotsKept) shots.removeAt(0);
      await _shapes(first, count);
      if (_over) return;
    }
    final gone = [..._shots.where((shot) => !shots.contains(shot))];
    final changed = count != _now;
    _shots = shots;
    _now = count;
    if (live != null && count > 0 && identical(_steps[count - 1], live)) {
      live = null;
    }
    if (changed) changes++;
    notifyListeners();
    for (final (_, image) in gone) {
      image.dispose();
    }
    areas?.letGo({
      for (final step in _steps.sublist(first, count))
        if (step is FillStep) areas!.at(step.x, step.y),
    });
  }

  /// The first step that has to be drawn: nothing before "start again" can be seen.
  static int _firstOf(List<Step> steps, int from, int count) =>
      from +
      steps.sublist(from, count).lastIndexWhere((s) => s is ClearStep) +
      1;

  int _first(int count, List<(int, ui.Image)> shots) =>
      _firstOf(_steps, shots.isEmpty ? 0 : shots.last.$1, count);

  Future<void> _shapes(int from, int to) async {
    for (final step in _steps.sublist(from, to)) {
      if (step is FillStep) await areas?.shape(areas!.at(step.x, step.y));
      if (step is StickerStep) await step.sticker.load();
    }
  }

  void _paint(Canvas canvas, int to, List<(int, ui.Image)> shots) {
    final first = _first(to, shots);
    if (shots.isNotEmpty && first == shots.last.$1) {
      canvas.drawImage(shots.last.$2, Offset.zero, Paint());
    }
    for (final step in _steps.sublist(first, to)) {
      switch (step) {
        case FillStep(:final x, :final y, :final color):
          final areas = this.areas;
          if (areas?.ready(areas.at(x, y)) case final shape?) {
            canvas.drawImage(
              shape.image,
              shape.place,
              Paint()..colorFilter = ColorFilter.mode(color, BlendMode.srcIn),
            );
          }
        case MarkStep():
          step.paint(canvas);
        case GroundStep() || ClearStep():
          break;
      }
    }
  }

  /// The paper of an empty sheet: white until the child chooses a colour or a picture for it.
  void _paper(Canvas canvas) {
    canvas.drawColor(const Color(0xFFFFFFFF), BlendMode.src);
    if (areas != null) return;
    for (final step in steps.reversed) {
      switch (step) {
        case FillStep(:final color):
          return canvas.drawColor(color, BlendMode.src);
        case GroundStep(:final ground):
          return ground.paint(canvas, _all.size);
        case ClearStep():
          return;
        case MarkStep():
      }
    }
  }

  Rect get _all => Rect.fromLTWH(0, 0, width.toDouble(), height.toDouble());

  Future<ui.Image> _draw(int count, List<(int, ui.Image)> shots) {
    final recorder = ui.PictureRecorder();
    final canvas = Canvas(recorder, _all)..clipRect(_all);
    _paint(canvas, count, shots);
    return _finish(recorder, width, height);
  }

  /// The picture on white paper with its lines, as others see it.
  void paintWhole(Canvas canvas) {
    canvas
      ..saveLayer(_all, Paint())
      ..clipRect(_all);
    _paper(canvas);
    // The rubber takes away colour and never the paper, which is why the colours have their own layer.
    canvas.saveLayer(_all, Paint());
    _paint(canvas, _now, _shots);
    live?.paint(canvas);
    canvas.restore();
    if (lines case final lines?) {
      canvas.drawImage(
        lines,
        Offset.zero,
        Paint()
          ..blendMode = BlendMode.multiply
          ..filterQuality = FilterQuality.medium,
      );
    }
    canvas.restore();
  }

  /// [wide]: how many dots from left to right.
  Future<Uint8List> toPng({int? wide}) async {
    await _work;
    final scale = (wide ?? width) / width;
    final recorder = ui.PictureRecorder();
    final canvas = Canvas(recorder)..scale(scale);
    paintWhole(canvas);
    final image = await _finish(
      recorder,
      (width * scale).round(),
      (height * scale).round(),
    );
    final png = await image.toByteData(format: ui.ImageByteFormat.png);
    image.dispose();
    return png!.buffer.asUint8List();
  }

  static Future<ui.Image> _finish(
    ui.PictureRecorder recorder,
    int w,
    int h,
  ) async {
    final picture = recorder.endRecording();
    final image = await picture.toImage(w, h);
    picture.dispose();
    return image;
  }

  @override
  void dispose() {
    _over = true;
    for (final (_, image) in _shots) {
      image.dispose();
    }
    areas?.dispose();
    lines?.dispose();
    super.dispose();
  }
}
