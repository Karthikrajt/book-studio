# J. Task tracker

States: **Not Started**, **In Progress**, **Blocked**, **Under Review**, **Completed**. A task is completed only when its "accepted when" was seen to be true and its pull request is merged.
The tracker is updated in the same pull request as the work. On 2027-01-01: 28 Under Review, 1 In Progress, 14 Not Started, 2 Blocked, 45 in all. K2 is built; it waits for a try on a real phone and, for Gmail, an Android client in Google Cloud.

Effort: S, M, L (one pull request each; an L may become two). Paths starting with `Core`, `Infrastructure`, `Web` or `Components` are below `src/BookStudio.…`; `…/games` is below `mobile/lib/features`. New names are proposals.
D2 is answered, and the owner approved all phases up to K12 on 2027-01-01 ("Do all the phase. do not wait for me"). Numbers such as STO-1 are in [B](B-SOFTWARE-REQUIREMENTS.md), journeys in [I](I-TESTING-AND-RELEASE.md#the-nine-journeys).

## At a glance

| Task | | Effort | Needs | State |
| --- | --- | --- | --- | --- |
| [K0-01](#k0-01) | Audit of Book Studio and the 13 answers | S | None | Under Review |
| [K1-01](#k1-01) | Specification pages A to J, 13 diagrams, first look | M | K0-01 | Under Review |
| [K1-02](#k1-02) | Decisions D2 to D7 | S | K1-01 | In Progress |
| [K2-01](#k2-01) | Kids part of the server, with settings | M | K1-02, approval of K2 | Under Review |
| [K2-02](#k2-02) | Gmail sessions on the server | M | K2-01 | Under Review |
| [K2-03](#k2-03) | App project, look and GitHub checks | M | K1-02, approval of K2 | Under Review |
| [K2-04](#k2-04) | Phone storage, outbox, settings, home and states | M | K2-01, K2-03 | Under Review |
| [K2-05](#k2-05) | Grown-ups: sign-in, sign out, delete account, privacy text | M | K2-02, K2-04 | Under Review |
| [K3-01](#k3-01) | Titles, categories and releases | M | K2-01, D3 | Under Review |
| [K3-02](#k3-02) | Prepare: fixed copy, sizes and files | M | K3-01 | Under Review |
| [K3-03](#k3-03) | Library addresses | M | K3-02 | Under Review |
| [K3-04](#k3-04) | Studio: Kids app part | L | K3-02 | Under Review |
| [K3-05](#k3-05) | Library in the app, updates, taken-down books | M | K3-03, K2-04 | Under Review |
| [K4-01](#k4-01) | Reader with all layouts | L | K3-05 | Under Review |
| [K4-02](#k4-02) | Spots: studio editor and app | M | K4-01, K3-04 | Under Review |
| [K4-03](#k4-03) | Progress, favourites and syncing of both | M | K4-01, K2-02 | Under Review |
| [K4-04](#k4-04) | Story home: rows, search, history, the end | M | K4-03 | Under Review |
| [K5-01](#k5-01) | Voices and sounds in the studio | M | K3-04 | Under Review |
| [K5-02](#k5-02) | AI voice | L | K5-01, D5 | Blocked |
| [K5-03](#k5-03) | Player and lit words | L | K5-01, K4-01 | Under Review |
| [K5-04](#k5-04) | Listen library, sleep timer, carry on | S | K5-03 | Under Review |
| [K6-01](#k6-01) | Try the canvas on a cheap phone | S | K2-03, a test phone | Blocked |
| [K6-02](#k6-02) | Lines and area map | M | K6-01, K3-02 | Under Review |
| [K6-03](#k6-03) | Canvas | L | K6-02 | Under Review |
| [K6-04](#k6-04) | Saving, colouring library, picture to the gallery | M | K6-03 | Under Review |
| [K7-01](#k7-01) | Games on the server and in the studio | L | K3-04 | Under Review |
| [K7-02](#k7-02) | Game engine in the app | M | K7-01, K4-03 | Under Review |
| [K7-03](#k7-03) | Pairs: pictures, words, memory | M | K7-02 | Under Review |
| [K7-04](#k7-04) | Choose: quiz, counting, numbers, letters, shapes, colours | M | K7-02 | Under Review |
| [K7-05](#k7-05) | Jigsaw and drag and drop | M | K7-02 | Under Review |
| [K7-06](#k7-06) | Hidden things, mazes, challenges | M | K7-02 | Under Review |
| [K8-01](#k8-01) | Gallery and bin | M | K6-04 | Under Review |
| [K8-02](#k8-02) | Free drawing, badges and stars | M | K8-01, K7-02, K4-03 | Under Review |
| [K8-03](#k8-03) | Artwork online | L | K8-01, K2-02 | Under Review |
| [K9-01](#k9-01) | Downloads | M | K8-02, D6 | Under Review |
| [K9-02](#k9-02) | Space | S | K9-01 | Under Review |
| [K9-03](#k9-03) | Syncing in the background and hardening | M | K9-01, K8-03 | Under Review |
| [K10-01](#k10-01) | Ad places and switch | S | K4-04 | Not Started |
| [K10-02](#k10-02) | AdMob account and real check | S | K10-01, D4, the owner's AdMob account | Not Started |
| [K11-01](#k11-01) | Security and privacy check | M | K5 to K10 | Not Started |
| [K11-02](#k11-02) | Speed, access, Tamil | M | K5 to K10 | Not Started |
| [K11-03](#k11-03) | Law and store rules | M | D7, K11-01 | Not Started |
| [K12-01](#k12-01) | Tests with real people | M | K11, D4, Play account, 12 testers (looked for from K6 on) | Not Started |
| [K12-02](#k12-02) | Release and watching | S | K12-01, the owner's yes | Not Started |
| [K13-01](#k13-01) | Subscriptions | L | K12 and a decision of the owner | Not Started |

## K0: Audit

<a id="k0-01"></a>

### K0-01 Audit of Book Studio and the 13 answers

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `docs/kids-app/AUDIT.md`, `docs/kids-app/README.md` |
| Database | None |
| API | None |
| Needs | None |
| Effort | S |
| How | Read the code, docs, open pull requests and outside rules; name the file for every claim |
| Tests | Named files exist; numbers counted from the code |
| Accepted when | The owner has read it |
| State | Under Review |

## K1: Specification

<a id="k1-01"></a>

### K1-01 Specification pages A to J, 13 diagrams, first look

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `docs/IMPLEMENTATION-ROADMAP.md` |
| New files | `docs/kids-app/A-…` to `J-…`, `docs/kids-app/first-look.png` |
| Database | None |
| API | None |
| Needs | K0-01 |
| Effort | M |
| How | Everything marked as verified, proposed, assumed or later |
| Tests | Links, file names and diagrams checked by a script |
| Accepted when | The owner has read and accepted them |
| State | Under Review |

<a id="k1-02"></a>

### K1-02 Decisions D2 to D7

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `docs/VISION.md` (after D2) |
| New files | None |
| Database | None |
| API | None |
| Needs | K1-01 |
| Effort | S |
| How | D2 is answered, D3 before K3, D4 before the first upload, D5 before K5, D6 before K9, D7 before K11 |
| Tests | Each answer is written in the README with its date |
| Accepted when | Each is answered before the phase that needs it |
| State | In Progress |

## K2: Base and sign-in

<a id="k2-01"></a>

### K2-01 Kids part of the server, with settings

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `src/BookStudio.Infrastructure/DependencyInjection.cs`, `src/BookStudio.Web/Program.cs`, `src/BookStudio.Web/Shop/ShopAccess.cs` |
| New files | `Core/Kids/`, `Infrastructure/Kids/KidsDbContext.cs`, `Web/Kids/KidsApi.cs` |
| Database | New schema `kids`: `Settings` |
| API | `GET /config`, error form, limits |
| Needs | K1-02, approval of K2 |
| Effort | M |
| How | Own pipeline for `/api/mobile`; no cookies; migration at start |
| Tests | Address list test; limits; shop and studio tests unchanged |
| Accepted when | `/config` answers on the server; nothing else changed |
| State | Under Review |

<a id="k2-02"></a>

### K2-02 Gmail sessions on the server

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `src/BookStudio.Web/Shop/GoogleSignIn.cs` |
| New files | `Web/Kids/KidsAuth.cs`, `Infrastructure/Kids/SessionService.cs` |
| Database | `Accounts`, `Sessions` |
| API | `/auth/*`, `GET /me`, `PUT /me/preferences` |
| Needs | K2-01 |
| Effort | M |
| How | Shared check of Google's statement, one-time number, 15-minute bearer token, renewal key swapped each time, three account rules |
| Tests | Wrong signature, audience, time, number; key used twice; blocked; account with a shop password |
| Accepted when | AUTH-1 to 3, 5, 7, 9 on the server |
| State | Under Review |

<a id="k2-03"></a>

### K2-03 App project, look and GitHub checks

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `.github/workflows/ci.yml` (only which paths start it) |
| New files | `mobile/`, `.github/workflows/mobile.yml` |
| Database | None |
| API | None |
| Needs | K1-02, approval of K2 |
| Effort | M |
| How | Flutter project, colours, fonts, English and Tamil words, crayon box, routes, log without names |
| Tests | Analyse, unit, widget and picture comparison; contrast table |
| Accepted when | GitHub builds an Android file that opens on a phone |
| State | Under Review |

<a id="k2-04"></a>

### K2-04 Phone storage, outbox, settings, home and states

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/data/`, `mobile/lib/features/home/` |
| Database | On the phone only |
| API | Uses `/config` |
| Needs | K2-01, K2-03 |
| Effort | M |
| How | Drift tables with `owner`, outbox, settings kept for offline, empty, offline and "update" screens, `EntitlementService` with the free answer |
| Tests | First start without network; old server; phone database from version 1 |
| Accepted when | REL-1 for home; journey J1 |
| State | Under Review |

<a id="k2-05"></a>

### K2-05 Grown-ups: sign-in, sign out, delete account, privacy text

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `src/BookStudio.Web/Shop/ShopAccounts.cs` (deleting also clears the kids part) |
| New files | `mobile/lib/grownups/`, `mobile/lib/data/session.dart`, `ecommerce/web/public/kids/` (privacy and delete-account pages, drafts for the owner) |
| Database | None |
| API | `DELETE /me` |
| Needs | K2-02, K2-04 |
| Effort | M |
| How | Year of birth not saved, Google's own button, protected storage, every failure with its sentence |
| Tests | Journey J2; the year is in no log; account with and without orders |
| Accepted when | AUTH-4, 6, 8 on a real phone |
| State | Under Review |

## K3: Content and studio

The plan of this phase is [`specs/073-kids-library`](../../specs/073-kids-library/plan.md). Where it differs from the lines below, it wins.

<a id="k3-01"></a>

### K3-01 Titles, categories and releases

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `Core/Kids/ReleaseRules.cs`, `Infrastructure/Kids/TitleService.cs` |
| Database | `Titles`, `Categories`, `TitleCategories`, `PageExtras`, `Releases`, `ReleaseFiles` |
| API | None |
| Needs | K2-01, D3 |
| Effort | M |
| How | States from C 4, only books with all gates passed, trigger that protects published rows |
| Tests | Every allowed and refused state change; a book without Gate 3; a changed published row |
| Accepted when | CON-1, CON-2 on the server |
| State | Under Review |

<a id="k3-02"></a>

### K3-02 Prepare: fixed copy, sizes and files

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `src/BookStudio.Worker/Program.cs`, `deploy/nginx/bookstudio.conf` |
| New files | `Infrastructure/Kids/ReleaseBuilder.cs` |
| Database | None |
| API | `/kids-files/{hash}` |
| Needs | K3-01 |
| Effort | M |
| How | Sizes made once; named by SHA-256; manifest and its fingerprint; cleaning unused files after 30 days |
| Tests | Same book twice gives the same files; missing picture; space check |
| Accepted when | A 16-page book is ready in under 2 minutes on the server |
| State | Under Review |

<a id="k3-03"></a>

### K3-03 Library addresses

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `Web/Kids/LibraryApi.cs` |
| Database | None |
| API | `/home`, `/categories`, `/books`, `/books/{id}`, `/books/{id}/releases/{n}` |
| Needs | K3-02 |
| Effort | M |
| How | Filters, pages, `ETag`, rules of the home rows |
| Tests | 500 books under 300 ms; draft, withdrawn, made-up: 404; no studio field in an answer |
| Accepted when | CON-1, CON-5 |
| State | Under Review |

<a id="k3-04"></a>

### K3-04 Studio: Kids app part

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `src/BookStudio.Web/Components/Layout/NavItem.cs`, `docs/DESIGN-SYSTEM.md` |
| New files | `Components/Pages/Kids/` |
| Database | None |
| API | None |
| Needs | K3-02 |
| Effort | L |
| How | Overview, Books, One book, Categories, App settings, preview, publish, plan, unpublish |
| Tests | Steps of G at 390 and 1280 px; who and when are kept |
| Accepted when | ADM-1 to ADM-4 |
| State | Under Review |

<a id="k3-05"></a>

### K3-05 Library in the app, updates, taken-down books

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/features/library/`, `Infrastructure/Kids/BookWatch.cs` |
| Database | None |
| API | Uses K3-03 |
| Needs | K3-03, K2-04 |
| Effort | M |
| How | Covers kept on the phone; new release beside the old one; a retired book is withdrawn with an alert |
| Tests | Cut network in the middle; book retired; two phones |
| Accepted when | CON-3, 4, 6; journey J8 |
| State | Under Review |

## K4: Story books

<a id="k4-01"></a>

### K4-01 Reader with all layouts

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/features/reader/` |
| Database | None |
| API | Uses `/books/{id}` |
| Needs | K3-05 |
| Effort | L |
| How | Eight layouts, page turning by swipe and button, calm version, text size, language, pages loaded ahead |
| Tests | Longest Tamil page; missing picture; 60 pictures a second; TalkBack |
| Accepted when | STO-2 to STO-5 |
| State | Under Review |

<a id="k4-02"></a>

### K4-02 Spots: studio editor and app

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `Components/Pages/Kids/Spots.razor`, `mobile/lib/features/reader/spots/` |
| Database | Uses `PageExtras` |
| API | None |
| Needs | K4-01, K3-04 |
| Effort | M |
| How | Place by tapping the picture; speak, sound, move, find, go to; music and effects with licence come in K5-01 |
| Tests | Spot outside the picture; 20 spots; tablet and phone; unknown kind |
| Accepted when | STO-6 without an app update |
| State | Under Review |

<a id="k4-03"></a>

### K4-03 Progress, favourites and syncing of both

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `Core/Kids/MergeRules.cs`, `Web/Kids/SyncApi.cs` |
| Database | `ReadingProgress`, `Favourites`, `SyncedLines` |
| API | `/sync`, `/me/state` |
| Needs | K4-01, K2-02 |
| Effort | M |
| How | Rules from C 11; each line has an id and counts once; joins this phone's work on sign-in |
| Tests | Sent twice; wrong clock; two phones; removed favourite |
| Accepted when | STO-7; journey J3 |
| State | Under Review |

<a id="k4-04"></a>

### K4-04 Story home: rows, search, history, the end

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/features/stories/` |
| Database | `DailyCounts` |
| API | `/counts` |
| Needs | K4-03 |
| Effort | M |
| How | Featured, popular, new, carry on, favourites, history, "you may like" by theme and age; day sums without an id |
| Tests | Empty rows; each row's rule; what is sent holds no id |
| Accepted when | STO-1; end of K4 checklist |
| State | Under Review |

## K5: Listening

<a id="k5-01"></a>

### K5-01 Voices and sounds in the studio

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `src/BookStudio.Infrastructure/Books/DraftEditor.cs` (pattern only, no change) |
| New files | `Infrastructure/Kids/NarrationService.cs`, `Components/Pages/Kids/Voices.razor`, `Sounds.razor` |
| Database | `Narrators`, `Narrations`, `NarrationClips`, `Sounds` |
| API | None |
| Needs | K3-04 |
| Effort | M |
| How | Upload for each page, consent, licence, marks, approval, fingerprint of the words |
| Tests | No consent; wrong file type; words changed |
| Accepted when | AUD-8; no voice without approval |
| State | Under Review |

<a id="k5-02"></a>

### K5-02 AI voice

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `src/BookStudio.Core/Ai/AiModels.cs`, `src/BookStudio.Infrastructure/Ai/AiGateway.cs`, `src/BookStudio.Infrastructure/Ai/AiService.cs`, `docs/AI-AND-STORES.md` |
| New files | `Infrastructure/Ai/` client of the chosen service, `FakeAudioModel.cs` |
| Database | Uses `Costs` |
| API | None |
| Needs | K5-01, D5 |
| Effort | L |
| How | `IAudioModel`; sentence by sentence; limits and cost row before use; 3 redos; estimate first |
| Tests | With the stand-in: limit reached, refusal, busy, stopped halfway; Cost row for every call |
| Accepted when | AUD-7 |
| State | Blocked: the owner chooses a voice service (D5) |

<a id="k5-03"></a>

### K5-03 Player and lit words

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/features/listen/` |
| Database | None |
| API | Voices in `/books/{id}` |
| Needs | K5-01, K4-01 |
| Effort | L |
| How | Clips without a gap, page follows voice, speed, two volumes, lock screen, calls |
| Tests | Jump, call, headphones out, screen off |
| Accepted when | AUD-1, 2, 3, 5, 6 |
| State | Under Review |

<a id="k5-04"></a>

### K5-04 Listen library, sleep timer, carry on

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/features/listen/library/` |
| Database | `ReadingProgress` (voice place) |
| API | `/sync` |
| Needs | K5-03 |
| Effort | S |
| How | 10, 20, 30 minutes or end of story, fading |
| Tests | Timer with the screen off; carry on after killing |
| Accepted when | AUD-4; journey J4 |
| State | Under Review |

## K6: Colouring

<a id="k6-01"></a>

### K6-01 Try the canvas on a cheap phone

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/` test screen, short report in the phase's `specs/` folder |
| Database | None |
| API | None |
| Needs | K2-03, a test phone |
| Effort | S |
| How | Fill by area map, strokes, zoom, flattening, undo; measure |
| Tests | Fill time, memory over 30 minutes |
| Accepted when | Under 50 ms and 250 MB; otherwise the design changes first |
| State | Blocked: needs a cheap phone in the hand; the canvas is built and measured on an emulator |

<a id="k6-02"></a>

### K6-02 Lines and area map

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `Infrastructure/Kids/AreaMap.cs` |
| Database | None |
| API | `lines`, `map` in `/books/{id}` |
| Needs | K6-01, K3-02 |
| Effort | M |
| How | Done in Prepare; tiny areas join a neighbour; small gaps are closed; warning in the studio when one area is most of the page |
| Tests | Ten real pages; gaps; tiny areas |
| Accepted when | COL-2, COL-3 on real drawings |
| State | Under Review |

<a id="k6-03"></a>

### K6-03 Canvas

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/features/canvas/` |
| Database | None |
| API | None |
| Needs | K6-02 |
| Effort | L |
| How | Tools, colours, sizes, undo, redo, zoom, start again, list of steps |
| Tests | 50 steps back and forth; second finger; speed |
| Accepted when | COL-1 to 5, 8 |
| State | Under Review |

<a id="k6-04"></a>

### K6-04 Saving, colouring library, picture to the gallery

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/features/colouring/` |
| Database | On the phone only |
| API | None |
| Needs | K6-03 |
| Effort | M |
| How | New file then swap; carry on; save after the grown-up check |
| Tests | Killed at each step of saving; phone full |
| Accepted when | COL-6, 7; journey J5 on one phone |
| State | Under Review |

## K7: Games

<a id="k7-01"></a>

### K7-01 Games on the server and in the studio

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `src/BookStudio.Core/Activities/Maze.cs` and `SmallPuzzles.cs` (used, not changed) |
| New files | `Core/Kids/Activities/`, `Components/Pages/Kids/Games.razor` |
| Database | `Activities` |
| API | `/activities`, `/activities/{id}` |
| Needs | K3-04 |
| Effort | L |
| How | Settings with checks for each kind; forms; fill from the library; same release states |
| Tests | Broken settings; every kind once |
| Accepted when | ACT-3 |
| State | Under Review |

<a id="k7-02"></a>

### K7-02 Game engine in the app

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/features/games/engine/` |
| Database | `ActivityProgress` |
| API | `/sync` (activity) |
| Needs | K7-01, K4-03 |
| Effort | M |
| How | Load, rules, hints, stars, sounds, finish; unknown kind hidden |
| Tests | Made-up kind; finish sent twice |
| Accepted when | ACT-1, 4, 5 |
| State | Under Review |

<a id="k7-03"></a>

### K7-03 Pairs: pictures, words, memory

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `…/games/pairs/` |
| Database | None |
| API | None |
| Needs | K7-02 |
| Effort | M |
| How | One rule set, three looks; drawn lines or taps |
| Tests | 2 to 10 pairs; TalkBack |
| Accepted when | Three kinds playable |
| State | Under Review |

<a id="k7-04"></a>

### K7-04 Choose: quiz, counting, numbers, letters, shapes, colours

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `…/games/choose/` |
| Database | None |
| API | None |
| Needs | K7-02 |
| Effort | M |
| How | One rule set, question read aloud |
| Tests | Each of six kinds; Tamil letters |
| Accepted when | Six kinds playable |
| State | Under Review |

<a id="k7-05"></a>

### K7-05 Jigsaw and drag and drop

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `…/games/pieces/`, `…/games/put/` |
| Database | None |
| API | None |
| Needs | K7-02 |
| Effort | M |
| How | Pieces cut on the phone from a page; tap way beside dragging |
| Tests | 2 × 2 to 6 × 6; small screen |
| Accepted when | Two kinds playable |
| State | Under Review |

<a id="k7-06"></a>

### K7-06 Hidden things, mazes, challenges

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `…/games/find/`, `path/`, `challenge/` |
| Database | None |
| API | None |
| Needs | K7-02 |
| Effort | M |
| How | Spots set by the owner; maze from a number; a challenge is a row of games |
| Tests | Every maze can be solved |
| Accepted when | ACT-2; journey J6 |
| State | Under Review |

## K8: My creative world

<a id="k8-01"></a>

### K8-01 Gallery and bin

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/mine/` |
| Database | On the phone only |
| API | None |
| Needs | K6-04 |
| Effort | M |
| How | Carry on, names from a list, favourite, bin for 30 days, save as picture |
| Tests | 200 pictures; bring back |
| Accepted when | WOR-1 |
| State | Under Review |

<a id="k8-02"></a>

### K8-02 Free drawing, badges and stars

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/draw/`, `Core/Kids/Badges.cs` |
| Database | `Achievements` |
| API | `/sync` (badges) |
| Needs | K8-01, K7-02, K4-03 |
| Effort | M |
| How | Grounds, stickers, stamps, templates from our own pictures; badges from the settings list |
| Tests | Each badge once; offline; two phones |
| Accepted when | WOR-2, 3 |
| State | Under Review |

<a id="k8-03"></a>

### K8-03 Artwork online

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `src/BookStudio.Infrastructure/Backup/FilesBackup.cs`, `docs/BACKUP.md` |
| New files | `Infrastructure/Kids/ArtworkService.cs`, `Web/Kids/ArtworkApi.cs` |
| Database | `Artworks`, `ArtworkVersions` |
| API | `/artworks/*` |
| Needs | K8-01, K2-02 |
| Effort | L |
| How | Version check, both kept, 200 pictures and 200 MB, private files, own copy |
| Tests | The hard cases in I; someone else's picture; harmful file |
| Accepted when | WOR-4, AUTH-10; journey J5 on two phones |
| State | Under Review |

## K9: Offline and sync

<a id="k9-01"></a>

### K9-01 Downloads

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/data/downloads.dart` |
| Database | None |
| API | File list in `/books/{id}` |
| Needs | K8-02, D6 |
| Effort | M |
| How | Queue, carries on, fingerprint, Wi-Fi only choice |
| Tests | Cut 100 times; damaged file; restart |
| Accepted when | OFF-1 to 3 |
| State | Under Review |

<a id="k9-02"></a>

### K9-02 Space

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/data/space.dart`, `grownups/downloads_screen.dart` |
| Database | On the phone only |
| API | None |
| Needs | K9-01 |
| Effort | S |
| How | 1 GB at first, oldest unused goes, artwork never |
| Tests | Limit reached; phone full |
| Accepted when | OFF-4 |
| State | Under Review |

<a id="k9-03"></a>

### K9-03 Syncing in the background and hardening

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `docs/architecture/RELIABILITY.md` |
| New files | `mobile/lib/data/syncer.dart` |
| Database | None |
| API | `/sync` |
| Needs | K9-01, K8-03 |
| Effort | M |
| How | When the network returns and now and then; waits longer after each failure |
| Tests | All hard cases in I; server off |
| Accepted when | OFF-5; journey J7 |
| State | Under Review |

## K10: Ads

<a id="k10-01"></a>

### K10-01 Ad places and switch

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | `mobile/lib/features/ads/` |
| Database | `Settings` |
| API | `ads` in `/config` |
| Needs | K4-04 |
| Effort | S |
| How | Child treatment, rating G, two places, no gap; with Google's test ads |
| Tests | Every other screen has none; switched off; offline |
| Accepted when | ADS-1 to 4 with test ads |
| State | Not Started |

<a id="k10-02"></a>

### K10-02 AdMob account and real check

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `ecommerce/web/public/` (`app-ads.txt`) |
| New files | `ecommerce/web/public/app-ads.txt` |
| Database | None |
| API | None |
| Needs | K10-01, D4, the owner's AdMob account |
| Effort | S |
| How | The owner makes the account; ids aren't secret but come from the build settings |
| Tests | Request looked at on a test phone |
| Accepted when | ADS-1 seen in a real request |
| State | Not Started |

## K11: Safety and quality

<a id="k11-01"></a>

### K11-01 Security and privacy check

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `docs/ecommerce/ECOMMERCE_SECURITY_CHECKLIST.md` (pattern) |
| New files | Report in the phase's folder |
| Database | None |
| API | All |
| Needs | K5 to K10 |
| Effort | M |
| How | Security review of server and app, traffic read without an account, built app searched for keys |
| Tests | SEC-1, 2; PRI-1, 2 |
| Accepted when | No open serious finding |
| State | Not Started |

<a id="k11-02"></a>

### K11-02 Speed, access, Tamil

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | Report in the phase's folder |
| Database | None |
| API | None |
| Needs | K5 to K10 |
| Effort | M |
| How | Cheap phone, tablet, TalkBack, double text size, owner reads all Tamil words |
| Tests | PER-1 to 3, ACC-1, LAN-1 |
| Accepted when | Every screen ticked |
| State | Not Started |

<a id="k11-03"></a>

### K11-03 Law and store rules

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | Final privacy text, answers for the store forms |
| Database | None |
| API | None |
| Needs | D7, K11-01 |
| Effort | M |
| How | The open questions in I go to a qualified person; the answers are built in |
| Tests | `AccountRule` Off tried, in case Google asks for it |
| Accepted when | D7 answered in writing |
| State | Not Started |

## K12: Release

<a id="k12-01"></a>

### K12-01 Tests with real people

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | None |
| New files | Signing in `mobile.yml` through GitHub secrets, store page |
| Database | None |
| API | None |
| Needs | K11, D4, Play account, 12 testers (looked for from K6 on) |
| Effort | M |
| How | Internal, then closed test for 14 days; faults repaired |
| Tests | Update over an older version; the nine journeys by hand |
| Accepted when | Google allows production |
| State | Not Started |

<a id="k12-02"></a>

### K12-02 Release and watching

| | |
| --- | --- |
| Priority | Must |
| Existing files affected | `.github/workflows/uptime.yml` |
| New files | `docs/kids-app/RUNNING.md` |
| Database | None |
| API | None |
| Needs | K12-01, the owner's yes |
| Effort | S |
| How | India first, 10, 50, 100%; alerts; a trial of bringing a copy back |
| Tests | Stop a rollout; withdraw a book; ads off |
| Accepted when | In the Play Store, two quiet days at 100% |
| State | Not Started |

## K13: Subscriptions

<a id="k13-01"></a>

### K13-01 Subscriptions

| | |
| --- | --- |
| Priority | Later |
| Existing files affected | To be seen then |
| New files | To be seen then |
| Database | Later |
| API | Later |
| Needs | K12 and a decision of the owner |
| Effort | L |
| How | Only the plan in C 13 |
| Tests | Journey J9 in the first release |
| Accepted when | Its own specification |
| State | Not Started |
