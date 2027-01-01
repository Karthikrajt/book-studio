import '../data/library.dart';

/// The kinds of games this app knows. The server's words are the same.
enum GameKind {
  jigsaw,
  pictures,
  words,
  memory,
  quiz,
  counting,
  numbers,
  letters,
  shapes,
  colours,
  hidden,
  maze,
  sort,
  challenge;

  /// Null: a kind this app is too old for. Such a game isn't shown.
  static GameKind? of(Object? word) => values.asNameMap()[word];
}

/// What the list shows of a game.
class GameCard {
  const GameCard(this.id, this.kind, this.name, this.picture, this.books);

  final String id, name;
  final GameKind kind;
  final String? picture;

  /// The books its pictures are from.
  final List<String> books;

  static List<GameCard> list(Object? games) => [
    for (final game in games as List)
      if (game case {
        'id': final String id,
        'kind': final Object kind,
        'name': final String name,
      })
        if (GameKind.of(kind) case final known?)
          GameCard(id, known, name, game['picture'] as String?, [
            ...(game['books'] as List? ?? const []).cast<String>(),
          ]),
  ];
}

class GameThing {
  GameThing.fromJson(Json json)
    : word = json['word'] as String,
      place = json['place'] as int,
      picture = _picture(json['picture']);

  final String word;
  final int place;
  final PagePicture? picture;
}

class GameQuestion {
  GameQuestion.fromJson(Json json)
    : text = json['text'] as String,
      answers = (json['answers'] as List).cast<String>(),
      picture = _picture(json['picture']);

  final String text;

  /// The first one is right.
  final List<String> answers;
  final PagePicture? picture;
}

typedef HiddenThing = ({double x, double y, double r, String label});

PagePicture? _picture(Object? json) =>
    json is Json ? PagePicture.fromJson(json) : null;

/// A whole game, as the owner approved it.
class Game {
  Game.fromJson(Json json)
    : id = json['id'] as String,
      kind = GameKind.of(json['kind'])!,
      name = json['name'] as String,
      language = json['language'] as String?,
      across = (json['across'] as int).clamp(2, 6),
      level = (json['level'] as int).clamp(1, 3),
      rounds = (json['rounds'] as int).clamp(1, 20),
      picture = _picture(json['picture']),
      things = [
        for (final t in json['things'] as List) GameThing.fromJson(t as Json),
      ],
      questions = [
        for (final q in json['questions'] as List)
          GameQuestion.fromJson(q as Json),
      ],
      places = (json['places'] as List).cast<String>(),
      hidden = [
        for (final s in json['spots'] as List)
          (
            x: (s['x'] as num).toDouble(),
            y: (s['y'] as num).toDouble(),
            r: (s['r'] as num).toDouble(),
            label: s['label'] as String,
          ),
      ],
      games = GameCard.list(json['games']);

  final String id, name;
  final GameKind kind;

  /// Null: a game without words.
  final String? language;
  final int across, level, rounds;
  final PagePicture? picture;
  final List<GameThing> things;
  final List<GameQuestion> questions;
  final List<String> places;
  final List<HiddenThing> hidden;

  /// Everything the game shows.
  Iterable<String> get pictures => [
    ?picture?.large,
    for (final thing in things) ?thing.picture?.small,
    for (final question in questions) ?question.picture?.large,
  ];

  /// The games of a challenge.
  final List<GameCard> games;
}
