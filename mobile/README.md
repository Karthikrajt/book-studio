# Book Studio Kids, the phone app

Children read, hear and colour the finished books, play games and keep their own pictures. Plan: [`docs/kids-app`](../docs/kids-app/README.md).

- `lib/look`: colours, letters, the crayon box. `lib/parts`: the children's screens. `lib/grownups`: the area behind the sum. `lib/l10n`: every word, in English and Tamil (`flutter pub get` writes `words*.dart` from them).
- Needs Flutter 3.50.4. `flutter pub get`, then `flutter test` and `flutter analyze`.
- GitHub builds the Android app for every pull request that touches this folder (`.github/workflows/mobile.yml`). It is signed with a throw-away key: remove an older one from the phone first.
- `lib/draw`: the canvas, and everything a picture is made of. `lib/mine`: the child's own corner. `lib/play`: the games. `lib/listen`: the player.
- The pictures are copies from the shop (`ecommerce/web/public/pictures`), the fonts from the printed books.
- `lib/data`: what the phone keeps (SQLite through Drift) and how it asks the server. After changing a table run `dart run build_runner build`; `database.g.dart` is kept in the repository.
- Packages, all free to use in the app: go_router, flutter_bloc, drift, dio, google_sign_in, flutter_secure_storage (BSD or MIT licences).
