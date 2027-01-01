# Plan 073

Design: [C](../../docs/kids-app/C-TECHNICAL-ARCHITECTURE.md) 4, [D](../../docs/kids-app/D-DATABASE-DESIGN.md) "Content", [E](../../docs/kids-app/E-API-SPECIFICATION.md), [G](../../docs/kids-app/G-ADMIN-WORKFLOW.md).

| Pull request | What the owner can see | What is built | Files |
| --- | --- | --- | --- |
| 1 | Nothing yet | Tables, and the rules for a release's states | `Core/Kids/ReleaseRules.cs`, `Infrastructure/Kids/TitleService.cs` |
| 2 | Nothing yet | Prepare: a job in the worker makes the small pictures, once each, named by their fingerprint | `Infrastructure/Kids/ReleaseBuilder.cs`, `Worker/Program.cs`, `Web/Kids` |
| 3 | The page Kids app under Books, with a phone-sized look, publish and take out | Studio page, watch on books that leave Gate 3 | `Components/Pages/Kids/`, `NavItem.cs`, `Infrastructure/Kids/BookWatch.cs` |
| 4 | Nothing yet | The addresses the app reads: home, lists, one book | `Web/Kids/LibraryApi.cs` |
| 5 | Books in the app, and the simple reader | Home rows, Stories, Colouring, book page, reader | `mobile/lib/parts`, `mobile/lib/data` |

## Database

Only new tables in the schema `kids`: `Titles`, `Releases`, `ReleaseFiles`. A trigger protects published releases. Categories were planned here and wait until there are enough books to need them.
`PageExtras` waits for K4 and `ActivityId` for K7, because nothing would use them yet. `Titles` gets `NotInKdpSelectAt`, `NotInKdpSelectBy`, the owner's tick.
No existing table changes, so the version before still runs after it.

## Choices that differ from the first design

- **Under Books, not an entry of its own in the menu**: the phone's bar is full, and this is work on finished books.
- **Files are served by the web app**, not directly by Nginx. It needs no change to the server's setup, and phones keep each file for ever. Nginx can take over when there are many users.
- **The simple reader comes now** instead of in K4. Otherwise the phase would end with covers that don't open.
- **The preview is a strip of the release's own pages** at phone size. The shared table of layouts comes with the layouts, in K4.

## Reused

`BookSync.Finished` and `HasPassedAllGates` (which books count as finished), `BookVersion.UnsafeReason`, `ShopImages` (WebP through QuestPDF; a 1,600 pixel try gave 114 KB in 0.2 seconds),
`IFileStore`, `Alert`, the studio's shared components, the kids' pipeline and limits of K2.

## Tests

- Every allowed and refused change of state; a book without Gate 3; an unsafe page; a changed published row; no tick for KDP Select.
- The same book prepared twice gives the same files; a missing picture stops with a sentence; a job that is run again doesn't make a second release.
- Draft, withdrawn and made-up books answer 404, also their files; no prompt, cost, path or email address in any answer; 500 books in under 300 ms.
- Studio at 390 and 1280 px. App: both languages, big text, no network, a book taken out while it is open.

## Constitution check

- I: extends what exists. II: the three gates stay; the app's approval comes after them. III, IV: no AI. V: only checked pages; AI use is shown; nobody is followed.
- VI: home rows and the smallest app version are settings. VII: no secrets involved.
- New packages: none on the server. In the app at most one for keeping pictures, named with its licence in its pull request.

## Going back

Every book can be taken out of the app at once. Each pull request can be reverted; the new tables may stay.
