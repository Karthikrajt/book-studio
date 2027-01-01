import 'dart:math';

import 'package:flutter/foundation.dart';

/// What all games have in common: they can be solved, they help, and nobody ever loses.
abstract class Play extends ChangeNotifier {
  /// How often the child asked for help, or tried something that wasn't right.
  int helps = 0;

  bool get solved;

  /// Three stars without any help, and always at least one.
  int get stars => switch (helps) {
    0 => 3,
    <= 3 => 2,
    _ => 1,
  };

  /// Shows the child a way on.
  void hint();

  @protected
  void help() {
    helps++;
    notifyListeners();
  }
}

/// Everything has its place: pieces of a picture, words below pictures, things in a box.
class PutPlay extends Play {
  /// [homes]: the place of each piece.
  PutPlay(this.homes, this.places, Random random)
    : tray = [for (var i = 0; i < homes.length; i++) i]..shuffle(random);

  final List<int> homes;
  final int places;

  /// The pieces that wait, in the order they lie there.
  final List<int> tray;

  /// What lies in each place.
  late final placed = List.generate(places, (_) => <int>[]);

  /// The piece in the child's hand, after a touch.
  int? held;

  /// The place a hint points at.
  int? shown;

  @override
  bool get solved => tray.isEmpty;

  void hold(int piece) {
    held = held == piece ? null : piece;
    shown = null;
    notifyListeners();
  }

  /// Puts a piece down. A piece that doesn't belong there stays in the hand.
  bool put(int piece, int place) {
    if (!tray.contains(piece)) return false;
    shown = null;
    if (homes[piece] != place) {
      held = piece;
      help();
      return false;
    }
    held = null;
    tray.remove(piece);
    placed[place].add(piece);
    notifyListeners();
    return true;
  }

  @override
  void hint() {
    if (solved) return;
    held ??= tray.first;
    shown = homes[held!];
    help();
  }
}

/// Cards that lie face down, each there twice.
class MemoryPlay extends Play {
  MemoryPlay(int pairs, Random random)
    : cards = [
        for (var i = 0; i < pairs; i++) ...[i, i],
      ]..shuffle(random);

  /// What is on each card.
  final List<int> cards;
  final found = <int>{};
  final open = <int>[];

  /// All cards show themselves for a moment.
  bool peeking = false;

  @override
  bool get solved => found.length * 2 == cards.length;

  bool faceUp(int card) =>
      peeking || open.contains(card) || found.contains(cards[card]);

  /// Two open cards that aren't the same. They turn back by themselves, or when the child goes on.
  bool get missed => open.length == 2;

  /// Turns a card. True: a pair.
  bool turn(int card) {
    if (peeking || found.contains(cards[card])) return false;
    if (missed) open.clear();
    if (open.contains(card)) return false;
    open.add(card);
    final pair = missed && cards[open.first] == cards[open.last];
    if (pair) {
      found.add(cards[card]);
      open.clear();
    }
    notifyListeners();
    return pair;
  }

  void turnBack() {
    if (!missed && !peeking) return;
    open.clear();
    peeking = false;
    notifyListeners();
  }

  @override
  void hint() {
    open.clear();
    peeking = true;
    help();
  }
}

enum Shape { circle, square, triangle, star, heart, drop }

enum Crayon { red, blue, green, yellow, orange, pink }

/// One thing to choose: words, a shape or a colour.
class Choice {
  const Choice({this.word, this.shape, this.color});

  final String? word;
  final Shape? shape;
  final Crayon? color;
}

enum Ask {
  own,
  count,
  missing,
  sameLetter,
  smallLetter,
  nextLetter,
  shape,
  color,
}

/// A question with its answers. The words of the phone's own questions come from the app's language.
class Question {
  const Question(
    this.ask,
    this.choices,
    this.right, {
    this.about = '',
    this.picture,
    this.count = 0,
    this.things = Shape.star,
  });

  final Ask ask;
  final List<Choice> choices;
  final int right;

  /// The question itself, the letter asked for, or the row with a gap.
  final String about;

  /// Which of the game's pictures belongs to it.
  final int? picture;

  /// How many [things] there are to count.
  final int count;
  final Shape things;
}

/// One question after the other.
class ChoosePlay extends Play {
  ChoosePlay(this.questions);

  final List<Question> questions;
  int at = 0;

  /// The answers of this question that were tried and weren't right.
  final wrong = <int>{};

  /// The right answer was found, and the next question waits.
  bool answered = false;

  @override
  bool get solved => at >= questions.length;
  Question get now => questions[min(at, questions.length - 1)];

  bool choose(int choice) {
    if (answered || solved || wrong.contains(choice)) return false;
    if (choice != now.right) {
      wrong.add(choice);
      help();
      return false;
    }
    answered = true;
    notifyListeners();
    return true;
  }

  void next() {
    if (!answered) return;
    at++;
    answered = false;
    wrong.clear();
    notifyListeners();
  }

  /// Takes one wrong answer away.
  @override
  void hint() {
    if (answered || solved) return;
    for (var i = 0; i < now.choices.length; i++) {
      if (i != now.right && !wrong.contains(i)) {
        wrong.add(i);
        return help();
      }
    }
  }
}

/// Things hidden on a picture.
class FindPlay extends Play {
  FindPlay(this.count);

  final int count;
  final found = <int>{};
  int? shown;

  @override
  bool get solved => found.length == count;

  bool find(int spot) {
    if (!found.add(spot)) return false;
    shown = null;
    notifyListeners();
    return true;
  }

  @override
  void hint() {
    for (var i = 0; i < count; i++) {
      if (!found.contains(i)) {
        shown = i;
        return help();
      }
    }
  }
}

typedef Cell = (int x, int y);

/// A maze with one way between any two cells, from the top left to the bottom right.
class MazePlay extends Play {
  MazePlay(this.columns, this.rows, Random random) {
    final stack = <Cell>[(0, 0)];
    final seen = {(0, 0)};
    while (stack.isNotEmpty) {
      final here = stack.last;
      final next = [
        for (final cell in _beside(here))
          if (!seen.contains(cell)) cell,
      ];
      if (next.isEmpty) {
        stack.removeLast();
      } else {
        final cell = next[random.nextInt(next.length)];
        _open.add(_wall(here, cell));
        seen.add(cell);
        stack.add(cell);
      }
    }
  }

  final int columns, rows;
  final _open = <(Cell, Cell)>{};

  /// The way the child has gone.
  final way = <Cell>[(0, 0)];

  /// The next steps, after asking for help.
  List<Cell> shown = const [];

  Cell get goal => (columns - 1, rows - 1);

  @override
  bool get solved => way.last == goal;

  Iterable<Cell> _beside(Cell c) => [
    if (c.$1 > 0) (c.$1 - 1, c.$2),
    if (c.$1 < columns - 1) (c.$1 + 1, c.$2),
    if (c.$2 > 0) (c.$1, c.$2 - 1),
    if (c.$2 < rows - 1) (c.$1, c.$2 + 1),
  ];

  static (Cell, Cell) _wall(Cell a, Cell b) =>
      a.$1 < b.$1 || a.$2 < b.$2 ? (a, b) : (b, a);

  bool connected(Cell a, Cell b) => _open.contains(_wall(a, b));

  /// Goes towards a cell as far as the walls allow: first along the longer side, then along the other.
  void towards(Cell cell) {
    final before = way.last;
    final dx = cell.$1 - before.$1, dy = cell.$2 - before.$2;
    for (final along in dx.abs() >= dy.abs() ? [true, false] : [false, true]) {
      for (var i = along ? dx.abs() : dy.abs(); i > 0 && !solved; i--) {
        if (!step(along ? dx.sign : 0, along ? 0 : dy.sign, tell: false)) break;
      }
    }
    if (way.last != before) notifyListeners();
  }

  /// One cell on. Going back takes the last step away.
  bool step(int dx, int dy, {bool tell = true}) {
    final here = way.last;
    final next = (here.$1 + dx, here.$2 + dy);
    if (solved || !connected(here, next)) return false;
    if (way.length > 1 && way[way.length - 2] == next) {
      way.removeLast();
    } else {
      way.add(next);
    }
    shown = const [];
    if (tell) notifyListeners();
    return true;
  }

  /// The one way from where the child is to the goal.
  List<Cell> wayOn() {
    final from = <Cell, Cell?>{way.last: null};
    final queue = [way.last];
    for (var i = 0; i < queue.length; i++) {
      for (final next in _beside(queue[i])) {
        if (!from.containsKey(next) && connected(queue[i], next)) {
          from[next] = queue[i];
          queue.add(next);
        }
      }
    }
    final path = <Cell>[];
    for (Cell? at = goal; at != null; at = from[at]) {
      path.add(at);
    }
    return path.reversed.toList();
  }

  @override
  void hint() {
    if (solved) return;
    shown = wayOn().skip(1).take(5).toList();
    help();
  }
}

const english = [
  ...['A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M'],
  ...['N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'V', 'W', 'X', 'Y', 'Z'],
];
const _vowels = [
  ...['அ', 'ஆ', 'இ', 'ஈ', 'உ', 'ஊ', 'எ', 'ஏ', 'ஐ', 'ஒ', 'ஓ', 'ஔ'],
];
const _consonants = [
  ...['க', 'ங', 'ச', 'ஞ', 'ட', 'ண', 'த', 'ந', 'ப'],
  ...['ம', 'ய', 'ர', 'ல', 'வ', 'ழ', 'ள', 'ற', 'ன'],
];

/// Questions the phone makes up, new each time. [level] is 1 to 3.
class Questions {
  Questions(this.level, this.random);

  final int level;
  final Random random;
  int get _many => level + 2;

  /// Never the same question twice, as long as there are enough.
  List<T> _few<T>(List<T> all, int rounds) {
    final few = <T>[];
    while (few.length < rounds) {
      few.addAll([...all]..shuffle(random));
    }
    return few.sublist(0, rounds);
  }

  /// The right one among others.
  (List<T>, int) _among<T>(T right, Iterable<T> others, [int? many]) {
    final wrong = {...others}..remove(right);
    final mixed = [
      right,
      ...(wrong.toList()..shuffle(random)).take((many ?? _many) - 1),
    ]..shuffle(random);
    return (mixed, mixed.indexOf(right));
  }

  List<Question> counting(int rounds) => [
    for (final n in _few([
      for (var i = 1; i <= const [5, 10, 20][level - 1]; i++) i,
    ], rounds))
      () {
        final (numbers, right) = _among(n, [
          for (var i = n - 3; i <= n + 3; i++)
            if (i > 0) i,
        ], 3);
        return Question(
          Ask.count,
          [for (final i in numbers) Choice(word: '$i')],
          right,
          count: n,
          things: Shape.values[random.nextInt(Shape.values.length)],
        );
      }(),
  ];

  List<Question> numbers(int rounds) {
    final asked = <String>{};
    return List.generate(rounds, (_) {
      while (true) {
        final step = level < 3 ? 1 : const [2, 5, 10][random.nextInt(3)];
        final from = level < 3
            ? 1 + random.nextInt(level == 1 ? 7 : 45)
            : step * (1 + random.nextInt(5));
        final row = [for (var i = 0; i < 4; i++) from + i * step];
        final gap = random.nextInt(4);
        final about = [for (final (i, n) in row.indexed) i == gap ? '?' : '$n']
            .join('  ');
        if (!asked.add(about)) continue;
        final right = row[gap];
        final (few, at) = _among(right, [
          for (var i = -6; i <= 6; i++)
            if (right + i > 0 && !row.contains(right + i)) right + i,
        ], 3);
        return Question(
          Ask.missing,
          [for (final n in few) Choice(word: '$n')],
          at,
          about: about,
        );
      }
    });
  }

  List<Question> letters(int rounds, {required bool tamil}) {
    final all = !tamil
        ? english
        : level == 1
        ? _vowels
        : _consonants;
    return [
      if (level == 3)
        // What comes after the last one, nobody can say.
        for (final i in _few([
          for (var i = 0; i < all.length - 1; i++) i,
        ], rounds))
          _letter(
            Ask.nextLetter,
            all[i],
            all[i + 1],
            all.where((l) => l != all[i]),
          )
      else
        for (final letter in _few(all, rounds))
          level == 2 && !tamil
              ? _letter(Ask.smallLetter, letter, letter.toLowerCase(), [
                  for (final l in all) l.toLowerCase(),
                ])
              : _letter(Ask.sameLetter, letter, letter, all),
    ];
  }

  Question _letter(Ask ask, String about, String right, Iterable<String> all) {
    final (few, at) = _among(right, all, 4);
    return Question(
      ask,
      [for (final l in few) Choice(word: l)],
      at,
      about: about,
    );
  }

  List<Question> shapes(int rounds) => [
    for (final shape in _few(Shape.values, rounds))
      () {
        final (few, at) = _among(shape, Shape.values);
        return Question(Ask.shape, [
          for (final s in few)
            Choice(
              shape: s,
              color: Crayon.values[random.nextInt(Crayon.values.length)],
            ),
        ], at);
      }(),
  ];

  List<Question> colors(int rounds) => [
    for (final color in _few(Crayon.values, rounds))
      () {
        final (few, at) = _among(color, Crayon.values);
        final shape = Shape.values[random.nextInt(Shape.values.length)];
        return Question(Ask.color, [
          for (final c in few) Choice(shape: shape, color: c),
        ], at);
      }(),
  ];
}
