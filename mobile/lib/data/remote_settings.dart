import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_bloc/flutter_bloc.dart';

import '../shared/version.dart';
import 'badges.dart';
import 'database.dart';

/// What the owner can change without a new app (GET /config). The first start has no answer yet, so the defaults are the careful ones.
class RemoteSettings {
  const RemoteSettings({
    this.googleClientId,
    this.minAppVersion = '',
    this.features = const ['standard'],
    this.adPlaces = const [],
    this.adsApart = const Duration(seconds: 120),
    this.phoneVoice = true,
    this.badges = Badge.first,
  });

  factory RemoteSettings.fromJson(Map<String, dynamic> json) => RemoteSettings(
    googleClientId: json['accountRule'] == 'off'
        ? null
        : json['googleClientId'] as String?,
    minAppVersion: json['minAppVersion'] as String? ?? '',
    features: _texts(json['features']) ?? const ['standard'],
    adPlaces: switch (json['ads']) {
      {'on': true, 'places': final List<dynamic> places} => _texts(places)!,
      _ => const [],
    },
    adsApart: switch (json['ads']) {
      {'minSecondsBetween': final int seconds} => Duration(seconds: seconds),
      _ => const Duration(seconds: 120),
    },
    phoneVoice: json['phoneVoice'] != false,
    badges: switch (json['badges']) {
      final List<dynamic> badges when badges.isNotEmpty => Badge.list(badges),
      _ => Badge.first,
    },
  );

  /// Signing in is offered in Grown-ups when this is there. It is Google's public number of our website, no secret.
  final String? googleClientId;
  final String minAppVersion;

  /// The phone's own voice may read books nobody recorded.
  final bool phoneVoice;
  final List<String> features, adPlaces;

  /// The least time between two ads, in all places together.
  final Duration adsApart;

  /// All badges there are, in the order of the screen.
  final List<Badge> badges;

  bool get updateNeeded => isOlder(appVersion, minAppVersion);

  static List<String>? _texts(Object? list) =>
      list is List ? [...list.whereType<String>()] : null;
}

/// Starts with the last answer kept on the phone and asks the server behind it. Without a network nothing happens.
class SettingsCubit extends Cubit<RemoteSettings> {
  SettingsCubit(this._database, this._server) : super(const RemoteSettings());

  static const _key = 'remote-settings';
  final KidsDatabase _database;
  final Dio _server;
  DateTime? _askedAt;

  Future<void> start() async {
    if (await _database.read(_key) case final kept?) _show(kept);
    await refresh();
  }

  /// Asks again, at most once an hour: at the start and whenever the app comes back to the front.
  Future<void> refresh() async {
    final now = DateTime.now();
    if (_askedAt case final last? when now.difference(last).inMinutes < 60) {
      return;
    }
    try {
      final answer = await _server.get<String>(
        '/config',
        options: Options(responseType: ResponseType.plain),
      );
      final text = answer.data ?? '';
      if (_show(text)) {
        _askedAt = now;
        await _database.write(_key, text);
      }
    } on DioException {
      // No network, or the server is down. What is on the phone counts.
    }
  }

  bool _show(String text) {
    try {
      if (jsonDecode(text) case final Map<String, dynamic> json) {
        if (!isClosed) emit(RemoteSettings.fromJson(json));
        return true;
      }
    } on FormatException {
      // Some networks answer with their own sign-in page.
    } on TypeError {
      // An answer of another shape.
    }
    return false;
  }
}
