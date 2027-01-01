import 'dart:convert';
import 'dart:math';

import 'package:dio/dio.dart';
import 'package:flutter/services.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:google_sign_in/google_sign_in.dart';

/// Which privacy text the grown-up saw. It changes with the text in lib/l10n.
const consentVersion = '2027-01';

/// Google's signed statement about who someone is, and the one-time number inside it.
typedef Statement = ({String idToken, String nonce});

/// Google's own sign-in window. Null: the grown-up closed it.
abstract interface class GoogleDoor {
  Future<Statement?> ask(String clientId);
}

class RealGoogleDoor implements GoogleDoor {
  String? _nonce;

  @override
  Future<Statement?> ask(String clientId) async {
    final google = GoogleSignIn.instance;
    if (_nonce == null) {
      // Google's package takes the number once for each start of the app. The server accepts each statement only once.
      final random = Random.secure();
      final nonce = base64UrlEncode([
        for (var i = 0; i < 24; i++) random.nextInt(256),
      ]);
      await google.initialize(serverClientId: clientId, nonce: nonce);
      _nonce = nonce;
    }
    await google
        .signOut(); // So that the grown-up chooses the account each time.
    try {
      final token = (await google.authenticate()).authentication.idToken;
      return token == null ? null : (idToken: token, nonce: _nonce!);
    } on GoogleSignInException catch (problem) {
      if (problem.code == GoogleSignInExceptionCode.canceled ||
          problem.code == GoogleSignInExceptionCode.interrupted) {
        return null;
      }
      rethrow;
    }
  }
}

/// The phone's protected place for the renewal key.
abstract interface class KeyBox {
  Future<String?> read();
  Future<void> write(String? text);
}

class RealKeyBox implements KeyBox {
  static const _name = 'kids-session';
  final _box = const FlutterSecureStorage();

  @override
  Future<String?> read() => _box.read(key: _name);

  @override
  Future<void> write(String? text) => text == null
      ? _box.delete(key: _name)
      : _box.write(key: _name, value: text);
}

/// Why something didn't work, as the screen says it.
enum Trouble {
  noNetwork,
  blocked,
  passwordAccount,
  off,
  refused,
  update,
  wrongAccount,
}

class Session {
  const Session({this.name, this.busy = false, this.trouble});

  /// The grown-up's name. Null: nobody is signed in, and everything works all the same.
  final String? name;
  final bool busy;
  final Trouble? trouble;

  bool get signedIn => name != null;
}

/// Signs grown-ups in and out. Children never need it.
class SessionCubit extends Cubit<Session> {
  SessionCubit(this._server, this._google, this._box) : super(const Session());

  final Dio _server;
  final GoogleDoor _google;
  final KeyBox _box;
  String? _access, _renewal;
  Future<bool>? _renewing;

  /// Too young a year was typed: signing in isn't offered again until the app starts anew. The year is kept nowhere.
  bool tooYoung = false;

  Future<void> start() async {
    try {
      if (await _box.read() case final kept?) {
        final {'key': String key, 'name': String name} =
            jsonDecode(kept) as Map<String, dynamic>;
        _renewal = key;
        emit(Session(name: name));
      }
    } on Object {
      // The protected place was reset, for example after a repair. The grown-up signs in again.
      await _forget();
    }
  }

  Future<void> signIn(String clientId) => _work(() async {
    final statement = await _google.ask(clientId);
    if (statement == null) return emit(Session(name: state.name));
    final answer = await _server.post<Map<String, dynamic>>(
      '/auth/google',
      data: {
        'idToken': statement.idToken,
        'nonce': statement.nonce,
        'adult': true,
        'consentVersion': consentVersion,
        'device': {'platform': 'android'},
      },
    );
    final name = (answer.data!['account'] as Map)['name'] as String;
    await _keep(answer.data!, name);
    emit(Session(name: name));
  });

  /// Signs out here even without a network; the server's side then ends by itself after 60 quiet days.
  Future<void> signOut({bool everywhere = false}) => _work(() async {
    try {
      await call('POST', '/auth/logout${everywhere ? '?all=true' : ''}');
    } on DioException {
      if (everywhere) rethrow; // The other phones must really be out.
    }
    await _forget();
  });

  /// Google asks once more who it is, then everything about the account is deleted on the server. True: done.
  Future<bool> delete(String clientId) async {
    var done = false;
    await _work(() async {
      final statement = await _google.ask(clientId);
      if (statement == null) return emit(Session(name: state.name));
      await call(
        'DELETE',
        '/me',
        data: {'idToken': statement.idToken, 'nonce': statement.nonce},
      );
      await _forget();
      done = true;
    });
    return done;
  }

  /// A request for the signed-in account. Renews the short key when it has run out.
  Future<Response<T>> call<T>(
    String method,
    String path, {
    Object? data,
    ResponseType? type,
  }) async {
    if (_access == null) await _renew();
    try {
      return await _send(method, path, data, type);
    } on DioException catch (problem) {
      if (problem.response?.statusCode != 401) rethrow;
      if (_code(problem) == 'expired' && await _renew()) {
        return _send(method, path, data, type);
      }
      await _forget();
      rethrow;
    }
  }

  Future<Response<T>> _send<T>(
    String method,
    String path,
    Object? data,
    ResponseType? type,
  ) => _server.request<T>(
    path,
    data: data,
    options: Options(
      method: method,
      responseType: type,
      headers: {if (_access != null) 'Authorization': 'Bearer $_access'},
    ),
  );

  /// One at a time: a renewal key works once, so two requests must not both use it.
  Future<bool> _renew() =>
      _renewing ??= _renewOnce().whenComplete(() => _renewing = null);

  Future<bool> _renewOnce() async {
    final key = _renewal;
    if (key == null) return false;
    try {
      final answer = await _server.post<Map<String, dynamic>>(
        '/auth/refresh',
        data: {'refreshToken': key},
      );
      await _keep(answer.data!, state.name!);
      return true;
    } on DioException catch (problem) {
      // Without a network the grown-up stays signed in. Only the server's own word ends it.
      if (problem.response?.statusCode != 401) rethrow;
      await _forget();
      return false;
    }
  }

  Future<void> _keep(Map<String, dynamic> answer, String name) async {
    _renewal = answer['refreshToken'] as String;
    await _box.write(jsonEncode({'key': _renewal, 'name': name}));
    _access = answer['accessToken'] as String;
  }

  Future<void> _forget() async {
    _access = _renewal = null;
    await _box.write(null);
    if (!isClosed) emit(const Session());
  }

  Future<void> _work(Future<void> Function() work) async {
    if (state.busy) return;
    emit(Session(name: state.name, busy: true));
    try {
      await work();
      if (state.busy) emit(Session(name: state.name));
    } on DioException catch (problem) {
      _fail(switch (_code(problem)) {
        'blocked' => Trouble.blocked,
        'accounts_off' || 'closed' => Trouble.off,
        'update_app' => Trouble.update,
        'invalid' => switch (problem.response?.data) {
          {'field': 'email'} => Trouble.passwordAccount,
          _ => Trouble.wrongAccount,
        },
        null => Trouble.noNetwork,
        _ => Trouble.refused,
      });
    } on GoogleSignInException {
      _fail(Trouble.refused);
    } on PlatformException {
      _fail(Trouble.refused);
    }
  }

  void _fail(Trouble trouble) =>
      emit(Session(name: state.name, trouble: trouble));

  static String? _code(DioException problem) =>
      switch (problem.response?.data) {
        {'code': final String code} => code,
        _ => null,
      };
}
