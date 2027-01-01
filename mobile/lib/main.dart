import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import 'app.dart';
import 'data/database.dart';
import 'data/remote_settings.dart';
import 'data/server.dart';
import 'data/session.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  LicenseRegistry.addLicense(_fontLicences);
  // Not waited for: the first screen never depends on the server or the database.
  final server = kidsServer();
  final settings = SettingsCubit(KidsDatabase(), server)..start();
  final session = SessionCubit(server, RealGoogleDoor(), RealKeyBox())..start();
  runApp(KidsApp(settings: settings, session: session));
}

/// The fonts are free (SIL OFL) as long as their licence travels with them.
Stream<LicenseEntry> _fontLicences() async* {
  for (final font in ['Fredoka', 'Nunito', 'NotoSansTamil']) {
    yield LicenseEntryWithLineBreaks([
      font,
    ], await rootBundle.loadString('assets/fonts/OFL-$font.txt'));
  }
}
