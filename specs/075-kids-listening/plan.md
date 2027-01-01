# Plan 075

| Part | Files |
| --- | --- |
| Rules and tables | `Core/Kids/Voices.cs`, `Infrastructure/Kids/VoiceService.cs`, migration `KidsVoices` (new tables and optional columns only) |
| Studio | pages `/books/kids/{book}/voices`, `/books/kids/music`, `/books/kids/settings`; `bookStudio.sound` in `app.js` |
| For phones | `voices` and `music` in `/books/{id}`, `voice` in `/books`, sounds from `/files/{hash}` in parts, `phoneVoice` in `/config` |
| App | `lib/listen/`: `listening.dart` (what is heard now), `teller.dart` (recorded voice, phone's voice), `ears.dart` (lock screen, calls, music), `listen_screen.dart` |
| Real Android | `mobile/integration_test/phone_test.dart`, run by the job `phone` in `mobile.yml` on an emulator |

## Simpler than the first design

- A voice belongs to one book. There are no tables of narrators and narrations, and no clips by sentence.
- A voice needs no approval of its own: it only goes out with a copy of the book, which the owner publishes.

## New packages in the app

`just_audio` (plays sounds), `audio_service` (lock screen, screen off), `audio_session` (calls, headphones), `flutter_tts` (the phone's own voice). All MIT or BSD, free, and they send nothing anywhere. `integration_test` comes with Flutter and is only for tests.

## Going back

Only new tables and optional fields, so the version before still works after it.
