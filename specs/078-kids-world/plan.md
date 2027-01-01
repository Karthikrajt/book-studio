# Plan 078

| Part | Files |
| --- | --- |
| Rules for pictures and badges | `Core/Kids/Artworks.cs`, `Badges.cs` |
| Pictures of accounts | `Infrastructure/Kids/ArtworkService.cs`, migration `KidsArtworks` (tables `Artworks`, `ArtworkVersions`, `Achievements`) |
| API | `Web/Kids/ArtworkApi.cs`: `/artworks`; badges in `/sync` and `/config` |
| Nightly cleaning | Hangfire job `kids-clean-artworks` |
| Copy for bad days | `FilesBackup` makes a file of its own for the pictures |
| Stickers, stamps, places | `mobile/lib/draw/art.dart`, `starters.dart`; three new kinds of `Step` |
| Screens | `mobile/lib/mine/` |
| Badges on the phone | `mobile/lib/data/badges.dart`, table `earned_badges` (schema 5) |
| Between phones | `mobile/lib/draw/artwork_sync.dart`, started by `data/syncer.dart` |

## Choices

- **The phone counts badges.** The server only has the list and joins what two phones earned, so a badge comes in a tunnel too.
- **A picture is its list of steps**, a few kilobytes, and not a photo. Another phone can go on with every step, and a picture of a later app simply leaves out what an old one doesn't know.
- **A version number, not a clock, decides** whether a picture may be replaced. Phones' clocks are often wrong.
- **The copy of a picture two phones changed is named by what is in it.** When the connection breaks in the middle, the next try finds the same copy and makes no third one.
- **On a free sheet, a fill or a place is the paper.** It lies below everything drawn, and the rubber brings it back.
- **Everything is drawn by the app** except the children of the brand, whose pictures were in it already. So the app grows by nothing.

## Going back

Three new tables and one folder that nothing else uses.
