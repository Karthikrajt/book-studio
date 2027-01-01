import 'dart:convert';
import 'dart:io';

import 'package:dio/dio.dart';
import 'package:drift/native.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:kids/app.dart';
import 'package:kids/data/database.dart';
import 'package:kids/data/remote_settings.dart';
import 'package:kids/data/session.dart';
import 'package:material_ui/material_ui.dart';

/// Loads the app's real fonts, so that widths and heights in tests are true.
Future<void> loadFonts() async {
  const files = {
    'Fredoka': ['Fredoka-SemiBold'],
    'Nunito': ['Nunito-Regular', 'Nunito-Bold'],
    'NotoSansTamil': ['NotoSansTamil-Regular', 'NotoSansTamil-Bold'],
  };
  for (final MapEntry(:key, :value) in files.entries) {
    final loader = FontLoader(key);
    for (final file in value) {
      final bytes = File('assets/fonts/$file.ttf').readAsBytesSync();
      loader.addFont(Future.value(ByteData.sublistView(bytes)));
    }
    await loader.load();
  }
}

/// Opens the app on a phone or tablet of this size.
Future<void> openApp(
  WidgetTester tester, {
  Size size = const Size(360, 740),
  String language = 'en',
  double textScale = 1,
  bool still = false,
  SettingsCubit? settings,
  SessionCubit? session,
}) async {
  tester.view
    ..devicePixelRatio = 1
    ..physicalSize = size;
  tester.platformDispatcher
    ..textScaleFactorTestValue = textScale
    ..accessibilityFeaturesTestValue = FakeAccessibilityFeatures(
      disableAnimations: still,
    );
  addTearDown(tester.view.reset);
  addTearDown(tester.platformDispatcher.clearAllTestValues);
  await tester.pumpWidget(
    KidsApp(
      settings:
          settings ?? SettingsCubit(memoryDatabase(), PretendServer().dio),
      session:
          session ??
          SessionCubit(PretendServer().dio, PretendGoogle(), PretendKeyBox()),
      locale: Locale(language),
    ),
  );
  await tester.pumpAndSettle();
}

KidsDatabase memoryDatabase() {
  final database = KidsDatabase(NativeDatabase.memory());
  addTearDown(database.close);
  return database;
}

/// Answers like Book Studio. With no [answer] there is no network.
class PretendServer implements HttpClientAdapter {
  PretendServer([this.answer]) {
    dio.httpClientAdapter = this;
  }

  final dio = Dio(BaseOptions(baseUrl: 'https://server.test/api/mobile/v1'));
  String? answer;

  /// Another way to answer: a status and a body for each request.
  (int, Object?) Function(RequestOptions)? answers;
  int asked = 0;

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    asked++;
    if (answers case final own?) {
      final (status, body) = own(options);
      return ResponseBody.fromString(
        jsonEncode(body),
        status,
        headers: {
          'content-type': ['application/json'],
        },
      );
    }
    final text = answer;
    if (text == null) throw const SocketException('No network');
    return ResponseBody.fromString(text, 200);
  }

  @override
  void close({bool force = false}) {}
}

class PretendGoogle implements GoogleDoor {
  Statement? statement = (idToken: 'a.b.c', nonce: 'n');

  @override
  Future<Statement?> ask(String clientId) async => statement;
}

class PretendKeyBox implements KeyBox {
  PretendKeyBox([this.kept]);

  String? kept;

  @override
  Future<String?> read() async => kept;

  @override
  Future<void> write(String? text) async => kept = text;
}
