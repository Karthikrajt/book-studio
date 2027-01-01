import 'package:material_ui/material_ui.dart';

import '../l10n/words.dart';
import '../look/look.dart';

/// The five parts of the app, in the order of the crayons.
enum Part {
  stories(
    Hue.tomato,
    Hue.paper,
    Hue.sky,
    Icons.menu_book_rounded,
    'friend-boy',
  ),
  colour(Hue.orange, Hue.line, Hue.peach, Icons.brush_rounded, 'friend-girl'),
  listen(
    Hue.blue,
    Hue.paper,
    Hue.night,
    Icons.headphones_rounded,
    'ny-grandma',
  ),
  play(Hue.green, Hue.paper, Hue.mint, Icons.extension_rounded, 'brothers'),
  mine(Hue.pink, Hue.paper, Hue.rose, Icons.favorite_rounded, 'friend-little');

  const Part(this.crayon, this.onCrayon, this.ground, this.icon, this._child);

  /// The part's colour, and the colour of words and icons on it.
  final Color crayon, onCrayon;

  /// The quiet colour behind the part's screens.
  final Color ground;
  final IconData icon;
  final String _child;

  String get path => '/$name';
  String get child => 'assets/pictures/$_child.webp';
  Color get onGround => this == listen ? Hue.paper : Hue.line;

  /// The part an address belongs to, or null for home.
  static Part? of(String path) {
    for (final part in values) {
      if (path == part.path || path.startsWith('${part.path}/')) return part;
    }
    return null;
  }

  String label(Words words) => switch (this) {
    stories => words.stories,
    colour => words.colour,
    listen => words.listen,
    play => words.play,
    mine => words.mine,
  };

  String title(Words words) => this == mine ? words.myWorld : label(words);

  String empty(Words words) => switch (this) {
    stories => words.storiesEmpty,
    colour => words.colourEmpty,
    listen => words.listenEmpty,
    play => words.playEmpty,
    mine => words.mineEmpty,
  };
}
