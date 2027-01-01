import 'dart:async';

import 'package:dio/dio.dart';
import 'package:drift/drift.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_bloc/flutter_bloc.dart';

import 'badges.dart';
import 'database.dart';
import 'library.dart';
import 'session.dart';
import '../play/my_games.dart';

/// What was read on this phone and which books have a heart, the last one first. It works without an account; with one, the
/// phones tell each other. The server and the phone use the same rules, so the same news twice changes nothing.
class MyShelf extends Cubit<List<MyBook>> {
  MyShelf(this._database, this._server) : super(const []);

  final KidsDatabase _database;
  final Dio _server;
  static const _size = 'text-size', _sent = 'sums-sent';

  /// The size of the words in a story, 0 to 3. It belongs to this phone.
  final textSize = ValueNotifier(1);

  Future<void> start() async {
    textSize.value = int.tryParse(await _database.read(_size) ?? '') ?? 1;
    await _show();
  }

  @override
  Future<void> close() {
    textSize.dispose();
    return super.close();
  }

  MyBook? find(String id) => state.where((b) => b.id == id).firstOrNull;

  /// Begun and not at the end yet.
  List<BookCard> carryOn([BookKind? only]) =>
      _cards((b) => b.page > 1 && (only == null || _kind(b) == only));
  List<BookCard> hearts(bool Function(BookKind) of) =>
      _cards((b) => b.heart && of(_kind(b)));
  List<BookCard> readBefore() =>
      _cards((b) => b.finishedAt != null && b.page <= 1);

  static BookKind _kind(MyBook b) => BookKind.of(b.kind)!;

  List<BookCard> _cards(bool Function(MyBook) which) => [
    for (final book in state)
      if (which(book)) BookCard(book.id, _kind(book), book.name, book.cover),
  ];

  Future<void> setTextSize(int step) {
    textSize.value = step;
    return _database.write(_size, '$step');
  }

  Future<void> opened(Book book) => _database.addToSum('opened', book.id);

  /// The child is on this page, counted from 1.
  Future<void> turned(Book book, int page) async {
    final before = find(book.id);
    await _write(
      BookCard.of(book),
      MyBooksCompanion(
        page: Value(page),
        furthest: Value(
          page > (before?.furthest ?? 0) ? page : before!.furthest,
        ),
        readAt: Value(DateTime.now()),
      ),
    );
  }

  /// The child reached the end. The next time begins at the start.
  Future<void> finished(Book book) async {
    final now = DateTime.now();
    final before = find(book.id);
    await _database.addToSum('finished', book.id);
    await _write(
      BookCard.of(book),
      MyBooksCompanion(
        page: const Value(0),
        furthest: Value(book.pages.length),
        finishedAt: Value(before?.finishedAt ?? now),
        readAt: Value(now),
      ),
    );
  }

  Future<void> setHeart(Book book, bool on) => _write(
    BookCard.of(book),
    MyBooksCompanion(heart: Value(on), heartAt: Value(DateTime.now())),
  );

  /// The owner took the book out of the app.
  Future<void> forget(String id) async {
    await (_database.delete(
      _database.myBooks,
    )..where((b) => b.id.equals(id))).go();
    await _show();
  }

  Future<void> _write(BookCard card, MyBooksCompanion what) async {
    await _put(card, what);
    await _show();
  }

  Future<void> _show() async {
    final all =
        await (_database.select(_database.myBooks)..orderBy([
              (b) => OrderingTerm.desc(b.readAt, nulls: NullsOrder.last),
              (b) => OrderingTerm.desc(b.heartAt),
            ]))
            .get();
    if (!isClosed) {
      emit([
        for (final book in all)
          if (BookKind.of(book.kind) != null) book,
      ]);
    }
  }

  /// Tells the account what happened here, and takes in what happened on its other phones. Everything goes each time: it is
  /// small, and a phone that missed an answer can't be wrong for long. Throws when there is no network.
  Future<void> sync(SessionCubit session, MyGames games, Badges badges) async {
    final mine = state.take(250);
    try {
      final answer = await session.call<Json>(
        'POST',
        '/sync',
        data: {
          'reading': [
            for (final b in mine)
              if (b.readAt case final at?)
                {
                  'book': b.id,
                  'page': b.page,
                  'furthest': b.furthest,
                  'finishedAt': b.finishedAt?.toUtc().toIso8601String(),
                  'at': at.toUtc().toIso8601String(),
                },
          ],
          'games': games.lines(),
          'badges': badges.lines(),
          'favourites': [
            for (final b in mine)
              if (b.heartAt case final at?)
                {
                  'book': b.id,
                  'on': b.heart,
                  'at': at.toUtc().toIso8601String(),
                },
          ],
        },
      );
      await _takeIn(answer.data!);
      await games.takeIn(answer.data!['games']);
      await badges.takeIn(answer.data!['badges']);
    } on TypeError {
      // An answer of another shape.
    }
  }

  Future<void> _takeIn(Json answer) async {
    final cards = {
      for (final card in BookCard.list(answer['books'])) card.id: card,
    };
    DateTime? time(Object? text) =>
        text == null ? null : DateTime.parse(text as String).toLocal();
    await _database.transaction(() async {
      for (final line in answer['reading'] as List) {
        final Json it = line as Json;
        final card = cards[it['book']];
        final here = find(it['book'] as String);
        final at = time(it['at'])!;
        // The phone keeps whole seconds.
        if (card == null || (here?.readAt?.isAfter(at) ?? false)) continue;
        await _put(
          card,
          MyBooksCompanion(
            page: Value(it['page'] as int),
            furthest: Value(it['furthest'] as int),
            finishedAt: Value(time(it['finishedAt'])),
            readAt: Value(at),
          ),
        );
      }
      for (final line in answer['favourites'] as List) {
        final Json it = line as Json;
        final card = cards[it['book']];
        final at = time(it['at'])!;
        if (card == null || (find(card.id)?.heartAt?.isAfter(at) ?? false)) {
          continue;
        }
        await _put(
          card,
          MyBooksCompanion(heart: Value(it['on'] as bool), heartAt: Value(at)),
        );
      }
    });
    await _show();
  }

  Future<void> _put(BookCard card, MyBooksCompanion what) async {
    final row = what.copyWith(
      id: Value(card.id),
      kind: Value(card.kind.name),
      name: Value(card.name),
      cover: Value(card.cover),
    );
    await _database
        .into(_database.myBooks)
        .insert(row, onConflict: DoUpdate((_) => row));
  }

  /// Sends the sums, at most once a day. They hold no name, no number of this phone and no time.
  Future<void> sendSums() async {
    final today = DateTime.now().toIso8601String().substring(0, 10);
    if (await _database.read(_sent) == today) return;
    final sums = await _database.select(_database.sums).get();
    if (sums.isEmpty) return;
    try {
      await _server.post<void>(
        '/counts',
        data: {
          'counts': [
            for (final s in sums)
              {'measure': s.measure, 'book': s.book, 'count': s.count},
          ],
        },
      );
      await _database.transaction(() async {
        await _database.delete(_database.sums).go();
        await _database.write(_sent, today);
      });
    } on DioException {
      // Tomorrow, then.
    }
  }
}
