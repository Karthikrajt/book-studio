# Plan 074

| Part | Files |
| --- | --- |
| What the owner adds | `Core/Kids/PageExtras.cs` (rules), `TitleService.SaveExtrasAsync`, `ReleaseBuilder`, page `/books/kids/{book}/pages/{number}` |
| Progress, hearts, sums | `Core/Kids/Progress.cs` (rules of merging), `Web/Kids/SyncApi.cs`, migration `KidsReading` (only new tables) |
| Library | `q` in `/books`, row `popular` in `/home` |
| App | `data/my_shelf.dart`, `books/page_picture.dart`, `books/reader_settings.dart`, `books/reader_screen.dart`, `books/books_screen.dart` |

## Simpler than the first design

- **No outbox and no list of lines already counted.** Every rule of merging gives the same end however often and in whichever order news comes, so the phone sends what it knows and gets back what is true. The phone's table `outbox`, which nothing used yet, goes.
- **No `/me/state`**: `/sync` without news answers the same.
- **Layouts**: only "picture only" is stored. "Interactive" and "animated" follow from what a page has.
- **What is on a phone joins the account** that signs in, and stays on the phone after signing out.

## Going back

Only new tables and optional fields, so the version before still works after it.
