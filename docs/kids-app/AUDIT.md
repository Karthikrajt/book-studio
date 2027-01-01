# Audit of Book Studio, for the kids' app

Read on 2027-01-01 at commit `0d0a931`. Only reading: no code, setting or database was changed. The last checks on `main` (build, tests, whole shop,
deploy) were green on GitHub; they weren't run again for this audit. The live server's contents (how many books are finished, free disk) can't be
seen from here and are marked as open.

## 1. Summary

Book Studio is a good base. About half of what the app needs on the server already exists in some form: finished books with an unbroken approval
trail, versions that are never overwritten, AI behind interfaces with spending guards, a job queue, a file store, and, since December, **customer accounts
with Google sign-in and a public JSON API** built for the online shop.

Five things are missing: a phone app, a way to publish a fixed copy of a book to it, anything to do with sound, puzzles you can touch (today they
are printed pictures), and anything that keeps a child's progress or drawings.

**One wish can't be built as written**: required Gmail login. See below.

## The one conflict that can stop the app

The brief says Gmail login is mandatory. Google's own rules say otherwise:

| Rule | What it says | Source |
| --- | --- | --- |
| Google API Services User Data Policy | An app directed primarily at children "should not use Google Sign-In". An app for children and adults "shouldn't require users to sign in to a Google Account" and must work without it | [Google](https://developers.google.com/terms/api-services-user-data-policy) |
| Play Store Families policy | Apps only for children may not contain such a service. Apps for children and adults may, behind a neutral age question, but must not require it to reach content | [Google Play](https://support.google.com/googleplay/android-developer/answer/9893335?hl=en) |

There is also a practical side: a 4 to 8 year old rarely has a Google account of their own.

| Choice | What happens | Store risk |
| --- | --- | --- |
| **Optional, for grown-ups (recommended)** | Everything opens at once and is saved on the phone. A grown-up can add Gmail to keep artwork online and on several phones | Medium: Google may still call the app "primarily for children". A server switch then turns sign-in off without a new app |
| Required, as written | Everyone has an account | High: likely refused |
| No Gmail at first | Artwork stays on one phone | Lowest |

**Decided by the owner on 2027-01-01: optional, for grown-ups.** This replaces "Gmail login is mandatory" in the brief. One server setting, `AccountRule`
(`Optional`, `Required` or `Off`), keeps the other two possible without a new app. There are no parent or child accounts, as the brief asks.

## 2. Existing architecture (verified)

```mermaid
flowchart LR
  O[Owner's phone] -->|/studio| W[Web app<br/>Blazor + JSON API]
  C[Shop customers] -->|/ and /api/v1| W
  W --> DB[(PostgreSQL<br/>public, shop, hangfire)]
  W --> F[(Files on disk<br/>/var/bookstudio/files)]
  K[Worker<br/>Hangfire] --> DB
  K --> F
  K --> AI[OpenAI]
  K --> S[Etsy, Gumroad]
```

| Area | What is there | Where |
| --- | --- | --- |
| Solution | Core (rules, no packages), Infrastructure, Web, Worker, one test project | `BookStudio.slnx` |
| Framework | .NET 10, nullable on, warnings are errors | `Directory.Build.props` |
| Database | PostgreSQL, EF Core. Two contexts: `BookStudioDbContext` and `ShopDbContext` (schema `shop`). 41 migrations, applied by the web app at start, only ever adding | `Data/Migrations`, `Shop/Migrations` |
| Patterns | Services injected into endpoints and pages, EF Core used directly (no repository layer), plain minimal-API endpoints | `DependencyInjection.cs` |
| Studio sign-in | At most two accounts, password plus authenticator code; every address needs both unless it says otherwise | `Web/Program.cs`, `Web/Auth` |
| Customer sign-in | `ShopUser` with password or Google; cookies; locked after 5 wrong tries; blocking counts at once | `Web/Shop/ShopAccess.cs`, `GoogleSignIn.cs` |
| Permissions | Named permissions on roles for the shop's team | `Core/Shop/Business.cs` |
| API | `/api/v1`, JSON, RFC 9457 errors, paging, rate limits, OpenAPI for the team | `Web/Shop/ShopApi.cs` |
| Jobs | Hangfire in PostgreSQL. Two workers for books, one for the shop's own queue | `Worker/Program.cs` |
| AI | `ITextModel`, `IImageModel`, `IVisionModel`; every call goes through `AiGateway`, which checks limits and writes a `Cost` first | `Core/Ai`, `Infrastructure/Ai` |
| Files | `IFileStore` on local disk; paths by book and version | `LocalFileStore.cs`, `BookFiles.cs` |
| Logging and errors | Framework logging to the system journal; a failed job raises an alert and a phone notification | `FailedJobAlertFilter.cs`, `Push/` |
| Tests | 842 test methods in one xUnit project, with a real throw-away PostgreSQL and stand-in AI and stores | `tests/BookStudio.Tests` |
| Deployment | A merge to `main` builds, tests and deploys; goes back by itself if the health check fails | `.github/workflows/deploy.yml` |
| Server | One in India: 2 processors, 4 GB memory, 50 GB disk | `docs/PROJECT-NOTES.md` |

## 3. Existing functionality (verified)

- **Seven kinds of book**: colouring, colouring with example, picture story, story collection, comic, activity (also learning), how to draw.
- **Three approvals**, enforced in one place (`BookStatusRules`), and `Book.HasPassedAllGates()`.
- **Two languages**: English and Tamil. A translated edition points to its original (`Book.EditionOfId`) and reuses its pictures.
- **Uploads**: the owner can already replace any page's drawing with their own (`DraftEditor`).
- **Libraries**: 3,339 old-tale characters, 1,369 stories, 1,305 things with a checked fact each, 154 flags as fixed artwork.
- **18 kinds of printed activity**, with the puzzle and its answer worked out by the app.
- **The shop's list of finished books** (`BookSync`): watches books that passed Gate 3, waits for a second yes, and takes them down when they are withdrawn.

## 4. What can be reused

| The app needs | Already there | Reuse |
| --- | --- | --- |
| Finished books, text and pictures | `Book`, `BookVersion`, `Page`, `Asset`, `StoryPart` | **As it is**, read only |
| "Only approved books" | `HasPassedAllGates()`, `BookSync.Finished` | **As it is** |
| Pick a finished book for a second place | `BookSync`, `BookOffer` | **Same pattern**, own table |
| Google identity check | `GoogleSignIn.ValidateAsync` (signature, issuer, audience, time, nonce) | **Extend**: also accept the statement an Android app gets |
| Accounts, blocking, Google link, deletion | `ShopUser`, `UserManager<ShopUser>` | **As it is**: one person, one account for shop and app |
| API errors, paging, limits | `ShopAccess.Problem`, `Paging`, `ShopAccess` limits | **Extend**: see section 8 |
| Small web pictures | `ShopImages` (WebP through QuestPDF) | **Extend**: more sizes, name from content |
| Sound made by AI | `AiGateway`, `Cost` (`Service` is free text), `SpendRules`, `PromptTemplate` | **Extend** with a fourth interface |
| Background work, alerts, notifications | Hangfire, `Alert`, `PushNews` | **As it is**, own queue |
| Puzzles | `Maze`, `WordSearch`, `Sudoku`, `SmallPuzzles` keep their grid and answer in Core; the same seed makes the same puzzle | **As it is**: send the grid instead of a picture |
| Small pictures for matching and memory | `StickerSheet.Cut` cuts 12 pictures from one sheet; flags; character pictures | **As it is** |
| Areas to fill by tapping | `PicturePuzzles` already finds closed areas of a drawing | **Extend**: save them as a map |
| Quiz facts | `things.json`, `HistorySheet` | **As it is** |
| Admin screens | `PageHeader`, `ConfirmButton`, `DecisionBar`, `KeyFacts`, `.upload` | **As it is** |
| Fonts with Tamil | Fredoka, Nunito, Noto Sans Tamil (free licence, files in the repository) | **As it is**, packed in the app |
| Store release and its AI statement | `Listing.AiDisclosure` | Copied into each release |

## 5. What is missing

| Gap | Size | Note |
| --- | --- | --- |
| The phone app | Very large | No Flutter or Dart anywhere in the repository |
| A fixed, published copy of a book for phones | Medium | `CurrentVersion` is simply the newest version, which may still be in review. The app must never read it directly |
| Sign-in for an app (tokens) | Medium | Everything today uses browser cookies |
| Anything with sound: files, voices, an AI voice, a player | Large | The word "audio" isn't in the code |
| Touchable activities and their editor | Large | The printed activities are finished pictures; positions of hidden things aren't known |
| Places to tap on a story page | Medium | No positions are stored on a page |
| Categories, "featured", search for books | Small | `StoryKind` and `Theme` are free text |
| Progress, favourites, badges, artwork, syncing | Large | New |
| Ads and remote settings | Medium | New |
| Store signing, app build in GitHub Actions | Small | New |

## 6. Architecture recommendations

1. **Stay in one system.** Same web app, worker and database. New code in `Kids` folders beside the `Shop` folders, the app itself in `mobile/`.
2. **Publish copies, not live books.** A release is a list of pages plus files named after their contents. It never changes. An update is release 2.
3. **The phone is the first home of everything a child makes.** The server is a copy. That makes offline use and "no sign-in" the same design.
4. **Colouring is data, not a bitmap.** The server works out the closed areas once. The phone stores "area 14 is red" plus pen strokes: small, quick, easy to undo, and the original drawing can't be damaged.
5. **Every game is a rule set plus a list of settings** the owner fills in.
6. **Serve files with Nginx**, not through .NET, so reading pictures doesn't slow the studio.

Details: [C, technical architecture](C-TECHNICAL-ARCHITECTURE.md).

## 7. Database recommendations

A third schema, `kids`, with its own `KidsDbContext`, exactly as the shop did. It reads Book Studio's tables and never writes them. No existing table
changes. Of the 31 tables named in the brief, 8 exist already, 12 are new, 7 need no table of their own, and the 4 subscription tables wait. See [D](D-DATABASE-DESIGN.md).

## 8. API recommendations

`/api/mobile/v1`, as asked. Three things in today's code would block a phone and need a small, careful change:

| Today | Why it blocks | Change |
| --- | --- | --- |
| `UseShopApi` refuses every change without the header `X-Requested-With: shop` | It protects browser cookies; an app has none | Skip it under `/api/mobile`, which never reads a cookie |
| The same code sends `Cache-Control: no-store` on all of `/api` | Every picture would be fetched again | Book lists may be kept for minutes, files for ever |
| The limit counts per internet address, 12 or 60 a minute | Indian mobile networks put many families behind one address | Count per session when signed in; a much higher limit per address otherwise |

Also: the shop's "closed until opening" rule must not close the app.

## 9. Skills found

Checked by listing them, not from memory.

| Asked for | Found | Used in this phase |
| --- | --- | --- |
| Frontend Design | Yes, `.claude/skills/frontend-design` | **Used** for the first look and page F |
| UI UX Pro Max | Yes, `.claude/skills/ui-ux-pro-max` | **Used**: touch sizes and a check of its kids palettes (not taken: they are the usual blue and orange) |
| Accessibility design | Partly: a general accessibility review skill, and `impeccable` with its audit pass | Not yet. Planned for Phases 2, 4, 6 and 11 |
| Animation and interaction | Only for web pages (`gsap`, `threejs`) | Not useful for Flutter |
| Flutter, Dart, canvas, audio, games | **None installed** | General knowledge plus the packages' current documents |
| Backend, database, security | None as such. `security-review` and `code-review` exist | Planned for each code phase |
| Project's own | `vision-check`, `speckit-*`, `graphify`, `unslop` | **Used**: `vision-check` (verdict in the [README](README.md)) |

The full table by phase is in [H](H-IMPLEMENTATION-ROADMAP.md#skills-by-phase).

## 10. Look and feel

**A box of crayons.** The five parts of the app are five crayons at the bottom of the screen. The chosen one stands up out of the box. Each has one
colour that fills its own screens, so a child who can't read yet knows where they are. The pictures are the brand's own children, from the owner's artwork.
It doesn't share the studio's plum or the shop's navy. See [F](F-UI-UX-SPECIFICATION.md).

## 11. Risks

| # | Risk | Chance | Harm | What we do |
| --- | --- | --- | --- | --- |
| R1 | Google refuses the app because of sign-in | Medium | Stops the release | Decided: optional (D1); a switch on the server |
| R2 | Children's data law in India: from 13 May 2027 no tracking or targeted ads for anyone under 18, and a parent's provable consent is needed ([report](https://bestmediainfo.com/mediainfo/mediainfo-digital/dpdp-rules-targeted-ads-children-under-18-may-2027-brands-12916938), [law firm](https://ksandk.com/data-protection-and-data-privacy/childrens-data-protection-under-indias-dpdp-rules/)) | Certain | Fines up to ₹200 crore | Without an account nothing personal leaves the phone to us; counts without names; accounts only for adults; a lawyer checks (D7) |
| R3 | The app opens nearly empty | Medium | People delete it | At least 10 stories, 10 colouring books and 30 activities before launch. How many finished books exist isn't known here |
| R4 | The server is small: 4 GB memory and 50 GB disk shared with the studio and shop | Medium | The studio and shop slow down | Nginx serves files; limits per account; storage service before launch (D6) |
| R5 | Weekly backups copy all files twice on the same disk | High once artwork arrives | Full disk, everything stops | Artwork in its own folder with its own daily copy off the server |
| R6 | A child loses a drawing | Medium | Trust gone | Saved on the phone within 2 seconds; never overwritten; both copies kept on a conflict |
| R7 | Ads earn little | High | No income | AdMob itself warns of [fewer ads for children](https://support.google.com/admob/answer/6223431?hl=en). Treat ads as a trial, not a plan |
| R8 | OpenAI's simple speech models close on 6 January 2027 ([report](https://www.cartesia.ai/learn/openai-tts-pricing)) | Certain | Narration would break | Not used. Another service behind `IAudioModel` (D5) |
| R9 | A new personal Play account needs 12 testers for 14 days without a break ([Google](https://support.google.com/googleplay/android-developer/answer/14151465?hl=en-IN)) | Likely | Release waits | Find the testers during Phase 6 |
| R10 | Two accounts work in this repository at once | Medium | Clashing changes | New work stays in `Kids` folders and `mobile/`; one database migration at a time |
| R11 | The repository is public | Certain | Secrets or unreleased books leak | Signing keys only in GitHub secrets; no book content in the app's code |

This is a reading of published rules, not legal advice.

## 12. Roadmap in short

| Phase | Result |
| --- | --- |
| 0, 1 | This audit and specification |
| 2 | An app that opens, with its look, its local storage and sign-in |
| 3 | The owner publishes a book, the phone shows it |
| 4 | Stories can be read |
| 5 | Stories can be heard |
| 6 | Pictures can be coloured |
| 7 | Puzzles and games |
| 8 | My creative world |
| 9 | Full offline use and syncing |
| 10 | Ads |
| 11, 12 | Safety, quality, release |
| 13 | Subscriptions, later |

One thing is moved forward from the brief: the phone's storage and waiting list for changes are laid in Phase 2, not 9, because Phases 4 to 8 save into
them. Details and effort: [H](H-IMPLEMENTATION-ROADMAP.md).

## 13. Questions

The seven decisions with a recommended answer are in the [README](README.md#decisions-the-owner-makes). Smaller ones, with what we assume until told otherwise:

| Question | Assumed |
| --- | --- |
| Is there a Google Play developer account, personal or business? | No. One is needed before the first test outside GitHub |
| Ages the app is for | 3 to 10 |
| First languages of the app's own words | English and Tamil |
| Who records real voices? | The owner or family; nobody's voice is used without a written yes |
| How many books are finished on the live server, and are any story books? | Not known. To be read from Books before Phase 3 |
| Tablets | The app works on them; phone first |
