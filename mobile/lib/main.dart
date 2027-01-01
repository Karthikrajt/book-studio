import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';
import 'package:path_provider/path_provider.dart';

import 'app.dart';
import 'data/database.dart';
import 'data/library.dart';
import 'data/my_shelf.dart';
import 'data/pictures.dart';
import 'data/remote_settings.dart';
import 'data/server.dart';
import 'data/session.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  LicenseRegistry.addLicense(_fontLicences);
  // Not waited for: the first screen never depends on the server or the database.
  final server = kidsServer();
  final database = KidsDatabase();
  final settings = SettingsCubit(database, server)..start();
  final session = SessionCubit(server, RealGoogleDoor(), RealKeyBox())..start();
  final library = Library(
    database,
    server,
    PictureBox(server, getApplicationSupportDirectory),
  );
  runApp(
    KidsApp(
      settings: settings,
      session: session,
      library: library,
      shelf: MyShelf(database, server)..start(),
    ),
  );
}

/// The fonts are free (SIL OFL) as long as their licence travels with them.
Stream<LicenseEntry> _fontLicences() async* {
  for (final font in ['Fredoka', 'Nunito', 'NotoSansTamil']) {
    yield LicenseEntryWithLineBreaks([
      font,
    ], await rootBundle.loadString('assets/fonts/OFL-$font.txt'));
  }
}
