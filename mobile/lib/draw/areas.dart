import 'dart:async';
import 'dart:typed_data';
import 'dart:ui' as ui;

/// Which area of a page each dot belongs to. The server worked it out, so the phone only looks it up.
class Areas {
  Areas._(this.width, this.height, this._map, this._boxes);

  final int width, height;
  final Uint16List _map;

  /// Left, top, right and bottom of each area, four numbers after another.
  final Int32List _boxes;
  final _shapes = <int, AreaShape>{};

  static Future<Areas> read(Uint8List file) async {
    final codec = await ui.instantiateImageCodec(file);
    final image = (await codec.getNextFrame()).image;
    final (width, height) = (image.width, image.height);
    final dots = (await image.toByteData())!.buffer.asUint8List();
    image.dispose();
    codec.dispose();
    final map = Uint16List(width * height);
    var highest = 0;
    for (var i = 0, at = 0; i < map.length; i++, at += 4) {
      final area = dots[at] << 8 | dots[at + 1];
      map[i] = area;
      if (area > highest) highest = area;
    }
    final boxes = Int32List((highest + 1) * 4);
    for (var area = 0; area <= highest; area++) {
      boxes[area * 4] = width;
      boxes[area * 4 + 1] = height;
    }
    for (var y = 0, i = 0; y < height; y++) {
      for (var x = 0; x < width; x++, i++) {
        final box = map[i] * 4;
        if (x < boxes[box]) boxes[box] = x;
        if (y < boxes[box + 1]) boxes[box + 1] = y;
        if (x >= boxes[box + 2]) boxes[box + 2] = x + 1;
        if (y >= boxes[box + 3]) boxes[box + 3] = y + 1;
      }
    }
    return Areas._(width, height, map, boxes);
  }

  int at(int x, int y) =>
      _map[y.clamp(0, height - 1) * width + x.clamp(0, width - 1)];

  /// The shape of an area, which any colour can be poured into.
  Future<AreaShape> shape(int area) async => _shapes[area] ??= await _cut(area);
  AreaShape? ready(int area) => _shapes[area];

  /// The large ones take much memory. They are made again when they are needed.
  void letGo(Set<int> needed) => _shapes.removeWhere((area, shape) {
    if (needed.contains(area)) return false;
    final large = shape.image.width * shape.image.height > 1 << 18;
    if (large) shape.image.dispose();
    return large;
  });

  void dispose() {
    for (final shape in _shapes.values) {
      shape.image.dispose();
    }
    _shapes.clear();
  }

  Future<AreaShape> _cut(int area) {
    final [left, top, right, bottom] = _boxes.sublist(area * 4, area * 4 + 4);
    final (wide, high) = (right - left, bottom - top);
    final dots = Uint32List(wide * high);
    for (var y = 0, i = 0; y < high; y++) {
      var from = (top + y) * width + left;
      for (var x = 0; x < wide; x++, i++, from++) {
        if (_map[from] == area) dots[i] = 0xFFFFFFFF;
      }
    }
    final done = Completer<AreaShape>();
    ui.decodeImageFromPixels(
      dots.buffer.asUint8List(),
      wide,
      high,
      ui.PixelFormat.rgba8888,
      (image) => done.complete(
        AreaShape(ui.Offset(left.toDouble(), top.toDouble()), image),
      ),
    );
    return done.future;
  }
}

class AreaShape {
  const AreaShape(this.place, this.image);

  final ui.Offset place;
  final ui.Image image;
}
