# G. Admin work

State: **proposed**. Everything is a new part, "Kids app", in Book Studio at `/studio/kids`, with the studio's sign-in (password and authenticator code). Made for the phone first.

What exists already and stays where it is: making books, editing words, redrawing or uploading a page's picture, covers, languages, the three gates. The kids part only **adds** to finished books.

## Screens

| Screen | Address | What the owner does |
| --- | --- | --- |
| Overview | `/kids` | What waits: ready to approve, stopped voices, withdrawn books, use of the last 7 days |
| Books | `/kids/books` | Finished books not in the app yet ("Add"), and those in it with their state |
| One book | `/kids/books/{id}` | Steps: Details, Pages, Voice, Games, Look, Publish |
| Spots | `/kids/books/{id}/pages/{n}` | Tap the picture to place a spot, choose what happens |
| Voices | `/kids/voices` | People and AI voices, with their consent |
| Sounds | `/kids/sounds` | Music and effects with source and licence |
| Games | `/kids/games`, `/kids/games/{id}` | Make one from a form, try it, publish |
| Categories | `/kids/categories` | Name in both languages, icon, order |
| App settings | `/kids/settings` | Ads, sign-in rule, home rows, smallest version |

## From a finished book to the app

| # | Step | Who | What is checked |
| --- | --- | --- | --- |
| 1 | The book passes Gate 3 as always | Owner | Exists |
| 2 | It appears under Books as "Ready for the app" | App | `HasPassedAllGates`, no unsafe page |
| 3 | Details: kind, category, ages, blurb. Filled in from the book | Owner | Ages and language set |
| 4 | Pages: layout, spots, matching colouring page. All optional; without them the book is a plain good story | Owner | Spots inside the picture |
| 5 | Voice: upload, or make with AI after seeing the cost | Owner | See below |
| 6 | Games linked or made | Owner | Each can be solved |
| 7 | **Prepare**: the worker makes the fixed copy, sizes, lines and areas | App | Everything there |
| 8 | **Look**: the phone preview, page by page, with sound | Owner | |
| 9 | **Approve**, then publish now or at a time | Owner | Name and time kept |
| 10 | In the app within 5 minutes | App | |

Steps 3, 7, 8 and 9 are enough for a simple book: about eight taps.

**Changing something later** starts at the step concerned and ends in release 2. Children keep release 1 until then. **Unpublish** is one confirmed button and works at once.

**If the book itself changes** (rejected by a store, retired), the app takes it down and raises an alert, as the shop does.

## Voice

- **Recorded**: choose the person. Without the tick "this person agreed, on this day" nothing can be uploaded. One file for each page. Listen, mark sentences if wanted, approve.
- **AI**: choose voice, style and speed; try one page first (about ₹1); see the cost of the whole; make; listen; redo a page at most 3 times; approve.
- A page whose words changed after that shows "Words changed" and blocks Prepare until its clip is made or uploaded again.

## Games

The form asks only what the kind needs ([list](C-TECHNICAL-ARCHITECTURE.md#10-playing-a-game)). "Fill from the library" makes a first version: pairs from a sticker sheet, questions from the thing library, a maze from a number. It costs nothing. The owner checks and changes. "Try it" plays it in the studio. A game goes through the same states as a book.

Questions from the library still need the owner's eye: a fact may be true and yet too hard for a 4 year old.

## Preview

The preview shows the release's own page list in a phone frame on the studio's page. It uses the same layout rules, written once as a table of sizes and places (`layouts.json`), read by both the app and the preview. It isn't the real app: page movement and sound mixing can differ. So the first few books should also be looked at in the app itself right after publishing; unpublishing works at once.

## Who may do what

The studio's at most two accounts may do everything here, as today. The shop's team and customers can't reach it. Every publish, withdrawal and settings change is written down with name and time.
