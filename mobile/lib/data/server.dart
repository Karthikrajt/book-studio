import 'package:dio/dio.dart';

import '../shared/version.dart';

/// The server's address can be changed while building, for trying out: --dart-define=SERVER=http://10.0.2.2:5000
const _server = String.fromEnvironment(
  'SERVER',
  defaultValue: 'https://dhiruvs.in',
);

/// How the app talks to Book Studio. No cookies, and nothing is written to a log.
Dio kidsServer() => Dio(
  BaseOptions(
    baseUrl: '$_server/api/mobile/v1',
    connectTimeout: const Duration(seconds: 10),
    receiveTimeout: const Duration(seconds: 20),
    headers: {'App-Version': appVersion},
  ),
);
