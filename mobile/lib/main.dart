import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';
import 'package:path_provider/path_provider.dart';

import 'ads/ads.dart';
import 'ads/google_ads.dart';
import 'app.dart';
import 'data/badges.dart';
import 'data/database.dart';
import 'data/downloads.dart';
import 'data/library.dart';
import 'data/my_shelf.dart';
import 'data/network.dart';
import 'data/pictures.dart';
import 'data/remote_settings.dart';
import 'data/server.dart';
import 'data/session.dart';
import 'data/space.dart';
import 'draw/artworks.dart';
import 'listen/ears.dart';
import 'listen/listening.dart';
import 'play/my_games.dart';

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
  final artworks = Artworks(database, getApplicationSupportDirectory)..start();
  final shelf = MyShelf(database, server)..start();
  final games = MyGames(database)..start();
  final network = RealNetwork();
  final downloads = Downloads(
    database,
    library,
    network,
    Space(database, getApplicationSupportDirectory, artworks.drawings),
  )..start();
  runApp(
    KidsApp(
      settings: settings,
      session: session,
      library: library,
      shelf: shelf,
      artworks: artworks,
      games: games,
      badges: Badges(database, settings, shelf, artworks, games)..start(),
      downloads: downloads,
      network: network,
      ads: Ads(GoogleAds()),
      player: ListenPlayer(
        database,
        library,
        shelf,
        RealEars(library.pictures),
      ),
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
