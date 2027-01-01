import 'package:connectivity_plus/connectivity_plus.dart';

/// How the phone reaches the world. Mobile data may cost money.
enum Way { none, mobile, wifi }

abstract interface class Network {
  Future<Way> now();
  Stream<Way> get changes;
}

class RealNetwork implements Network {
  final _phone = Connectivity();

  static Way _of(List<ConnectivityResult> ways) => switch (ways) {
    _
        when ways.contains(ConnectivityResult.wifi) ||
            ways.contains(ConnectivityResult.ethernet) =>
      Way.wifi,
    _ when ways.every((w) => w == ConnectivityResult.none) => Way.none,
    _ => Way.mobile,
  };

  @override
  Future<Way> now() async => _of(await _phone.checkConnectivity());

  @override
  Stream<Way> get changes => _phone.onConnectivityChanged.map(_of).distinct();
}
