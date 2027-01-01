# Plan 079

Only the phone changes; the server already gives sizes and fingerprints.

| Part | Files in `mobile/lib` |
| --- | --- |
| The queue | `data/downloads.dart`, table `downloads` (schema 6) |
| Room | `data/space.dart` |
| Wi-Fi, mobile data or nothing | `data/network.dart` |
| Again, and later after each failure | `data/syncer.dart` (`Again`) |
| Screens | `grownups/downloads_screen.dart`, button in `books/book_screen.dart`, row in `parts/home_screen.dart` |

## Choices

- **Files, not parts of files.** A book is some forty files of well under 1 MB, so carrying on with the next file is enough, and no half file is ever seen.
- **What a book needs is read out of its kept answer.** There is no second list that could go wrong: every fingerprint in it is a file.
- **Whatever was looked at is kept too**, as before, and goes first when the room gets short.
- **New package `connectivity_plus`** (BSD licence, by the Flutter community): the only way to know Wi-Fi from mobile data and to hear that the network is back. It needs the permission to see the state of the network, which Android gives without asking.

## Going back

One table on the phone. Without it, books stay as they were: kept after the first look.
