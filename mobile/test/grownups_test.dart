import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:kids/data/remote_settings.dart';
import 'package:kids/data/session.dart';
import 'package:kids/parts/home_screen.dart';
import 'package:material_ui/material_ui.dart';

import 'support.dart';

/// Behaves like the server's sign-in: a renewal key works once, a short key until [expire].
class _Server {
  _Server() {
    http.answers = _answer;
  }

  final http = PretendServer();
  final List<String> seen = [];
  int _turn = 0;
  String? _short, _renewal;
  bool network = true, out = false;
  (int, Object?)? next;

  void expire() => _short = null;

  Map<String, Object?> _pair() => {
    'accessToken': _short = 'short${++_turn}',
    'refreshToken': _renewal = 'long$_turn',
    'account': {'name': 'Meena'},
  };

  (int, Object?) _answer(RequestOptions request) {
    if (!network) {
      throw DioException.connectionError(
        requestOptions: request,
        reason: 'off',
      );
    }
    seen.add('${request.method} ${request.path}');
    if (next case final answer?) {
      next = null;
      return answer;
    }
    final data = request.data;
    if (request.path == '/auth/google') return (200, _pair());
    if (request.path == '/auth/refresh') {
      final right = !out && (data as Map)['refreshToken'] == _renewal;
      return right ? (200, _pair()) : (401, {'code': 'signed_out'});
    }
    if (out) return (401, {'code': 'signed_out'});
    if (request.headers['Authorization'] != 'Bearer $_short') {
      return (401, {'code': 'expired'});
    }
    return (200, {'shopAccountStays': false});
  }
}

void main() {
  setUpAll(loadFonts);

  late _Server server;
  late PretendGoogle google;
  late PretendKeyBox box;
  late SessionCubit session;
  setUp(() {
    (server, google, box) = (_Server(), PretendGoogle(), PretendKeyBox());
    session = SessionCubit(server.http.dio, google, box);
  });

  group('the account', () {
    test(
      'stays after a restart, and a run-out key is renewed by itself',
      () async {
        await session.signIn('client');
        expect(session.state.name, 'Meena');

        final later = SessionCubit(server.http.dio, google, box);
        await later.start();
        expect(later.state.name, 'Meena');
        await later.call<Object>('GET', '/me');
        server.expire();
        await later.call<Object>('GET', '/me');
        expect(server.seen.where((s) => s.contains('refresh')), hasLength(2));
      },
    );

    test('two requests at once renew only once', () async {
      await session.signIn('client');
      server.expire();
      await Future.wait([
        session.call<Object>('GET', '/me'),
        session.call<Object>('GET', '/me'),
      ]);
      expect(server.seen.where((s) => s.contains('refresh')), hasLength(1));
      expect(session.state.signedIn, isTrue);
    });

    test('without a network the grown-up stays signed in', () async {
      await session.signIn('client');
      final later = SessionCubit(server.http.dio, google, box);
      await later.start();
      server.network = false;
      await expectLater(
        later.call<Object>('GET', '/me'),
        throwsA(isA<DioException>()),
      );
      expect(later.state.signedIn, isTrue);
      expect(box.kept, isNotNull);

      await later.signOut(everywhere: true);
      expect(later.state.trouble, Trouble.noNetwork);
      expect(later.state.signedIn, isTrue);
      await later.signOut();
      expect(later.state.signedIn, isFalse);
      expect(box.kept, isNull);
    });

    test('ended on another phone, it is over here too', () async {
      await session.signIn('client');
      server.out = true;
      await expectLater(
        session.call<Object>('GET', '/me'),
        throwsA(isA<DioException>()),
      );
      expect(session.state.signedIn, isFalse);
      expect(box.kept, isNull);
    });

    test('a broken protected place means: sign in again', () async {
      final broken = SessionCubit(server.http.dio, google, PretendKeyBox('{'));
      await broken.start();
      expect(broken.state.signedIn, isFalse);
    });

    test('every refusal has its own sentence', () async {
      for (final (status, body, trouble) in [
        (403, {'code': 'blocked'}, Trouble.blocked),
        (403, {'code': 'accounts_off'}, Trouble.off),
        (503, {'code': 'closed'}, Trouble.off),
        (426, {'code': 'update_app'}, Trouble.update),
        (400, {'code': 'invalid', 'field': 'email'}, Trouble.passwordAccount),
        (401, {'code': 'signed_out'}, Trouble.refused),
      ]) {
        server.next = (status, body);
        await session.signIn('client');
        expect(session.state.trouble, trouble);
      }
      google.statement = null;
      await session.signIn('client');
      expect(
        session.state.trouble,
        isNull,
        reason: 'closing the window is no mistake',
      );
      expect(session.state.busy, isFalse);
    });

    test(
      'deleting another person\'s account doesn\'t work, and says so',
      () async {
        await session.signIn('client');
        server.next = (400, {'code': 'invalid', 'field': 'idToken'});
        expect(await session.delete('client'), isFalse);
        expect(session.state.trouble, Trouble.wrongAccount);
        expect(session.state.signedIn, isTrue);
        expect(await session.delete('client'), isTrue);
        expect(session.state.signedIn, isFalse);
      },
    );
  });

  group('the screens', () {
    Future<void> tap(WidgetTester tester, String label) async {
      final it = find.text(label).last;
      await tester.ensureVisible(it);
      await tester.tap(it);
      await tester.pump();
      // The pretend server answers in real time, not in the test's.
      await tester.runAsync(
        () => Future<void>.delayed(const Duration(milliseconds: 50)),
      );
      await tester.pumpAndSettle();
    }

    Future<void> solve(WidgetTester tester) async {
      final sum = tester
          .widget<Text>(find.textContaining('×'))
          .data!
          .split(' × ');
      await tester.enterText(
        find.byType(TextField),
        '${int.parse(sum[0]) * int.parse(sum[1])}',
      );
      await tap(tester, 'Go on');
    }

    Future<void> enter(WidgetTester tester) async {
      final settings = SettingsCubit(
        memoryDatabase(),
        PretendServer('{"accountRule":"optional","googleClientId":"client"}')
            .dio,
      );
      await tester.runAsync(settings.start);
      await openApp(tester, settings: settings, session: session);
      await tester.tap(find.byTooltip('For grown-ups'));
      await tester.pumpAndSettle();
    }

    testWidgets('a wrong sum opens nothing', (tester) async {
      await enter(tester);
      await tester.enterText(find.byType(TextField), '1');
      await tap(tester, 'Go on');
      expect(find.text('Not quite. Here is a new one.'), findsOneWidget);
      expect(find.text('Sign in with Google'), findsNothing);
    });

    testWidgets('a grown-up signs in, signs out and deletes the account', (
      tester,
    ) async {
      await enter(tester);
      await solve(tester);
      await tap(tester, 'Sign in with Google');
      await tester.enterText(find.byType(TextField), '1985');
      await tap(tester, 'Go on');
      expect(find.textContaining('We save your name'), findsOneWidget);
      await tap(tester, 'Sign in with Google');
      expect(find.text('Signed in as Meena'), findsOneWidget);
      await tap(tester, 'Delete the account');
      await tap(tester, 'Keep it');
      expect(server.seen, isNot(contains('DELETE /me')));
      await tap(tester, 'Delete the account');
      await tap(tester, 'Delete');
      expect(server.seen, contains('DELETE /me'));
      expect(find.text('The account is deleted.'), findsOneWidget);
    });

    testWidgets(
      'a child\'s year of birth ends the offer, and nothing is sent',
      (tester) async {
        await enter(tester);
        await solve(tester);
        await tap(tester, 'Sign in with Google');
        await tester.enterText(
          find.byType(TextField),
          '${DateTime.now().year - 18}',
        );
        await tap(tester, 'Go on');
        expect(
          find.text('You can use the whole app without signing in.'),
          findsOneWidget,
        );
        await tester.tap(find.byTooltip('Back'));
        await tester.pumpAndSettle();
        expect(find.text('Sign in with Google'), findsNothing);
        expect(server.seen, isEmpty);
      },
    );

    testWidgets('the phone\'s back key leads home', (tester) async {
      await enter(tester);
      await tester.binding.handlePopRoute();
      await tester.pumpAndSettle();
      expect(find.byType(HomeScreen), findsOneWidget);
      await tester.tap(find.bySemanticsLabel('Play'));
      await tester.pumpAndSettle();
      await tester.binding.handlePopRoute();
      await tester.pumpAndSettle();
      expect(find.byType(HomeScreen), findsOneWidget);
    });

    for (final language in ['en', 'ta']) {
      testWidgets('fits at double text size: $language', (tester) async {
        final reader = tester.ensureSemantics();
        await tester.runAsync(() => session.signIn('client'));
        final settings = SettingsCubit(
          memoryDatabase(),
          PretendServer('{"accountRule":"optional","googleClientId":"client"}')
              .dio,
        );
        await tester.runAsync(settings.start);
        await openApp(
          tester,
          language: language,
          textScale: 2,
          settings: settings,
          session: session,
        );
        await tester.tap(find.byIcon(Icons.lock_rounded));
        await tester.pumpAndSettle();
        final sum = tester
            .widget<Text>(find.textContaining('×'))
            .data!
            .split(' × ');
        await tester.enterText(
          find.byType(TextField),
          '${int.parse(sum[0]) * int.parse(sum[1])}',
        );
        await tester.testTextInput.receiveAction(TextInputAction.done);
        await tester.pumpAndSettle();
        // Both ways to sign out, and below them the books on this phone.
        expect(find.byType(OutlinedButton), findsAtLeast(2));
        await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
        await expectLater(tester, meetsGuideline(textContrastGuideline));
        reader.dispose();
      });
    }
  });
}
