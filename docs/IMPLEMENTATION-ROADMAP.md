# Implementation roadmap

How Book Studio grows from today's colouring-book app into the full publishing platform, one approved phase at a
time. The rules for this process are in [`.specify/memory/constitution.md`](../.specify/memory/constitution.md).

## How a phase runs (Spec Kit)

1. **Spec** – `specs/NNN-name/spec.md`: what the owner gets and why, with acceptance criteria (`/speckit-specify`).
   It includes a vision check against [`VISION.md`](VISION.md) (`/vision-check`).
2. **Clarify** (optional) – open questions answered by the owner (`/speckit-clarify`).
3. **Plan** – `plan.md`: what is reused, exact files, database, API and UI changes, compatibility risks, the
   constitution check, and the expected AI cost (`/speckit-plan`).
4. **Tasks** – `tasks.md`: small ordered tasks, tests first for rules (`/speckit-tasks`).
5. **Owner approval** – the owner says "approve Phase N" in the project thread. Nothing is built before this.
6. **Implement** – one or more small pull requests (`/speckit-implement`); build and tests must pass.
7. **Verify and record** – update this file and `docs/`; recommend the next phase. Never start the next phase
   without a new approval.

The `/speckit-*` commands are installed for Claude Code in `.claude/skills/`. They can also be followed by hand.

## Status

| Phase | Name | Status | Spec folder | Complexity |
| --- | --- | --- | --- | --- |
| 0 | Project understanding | **Done** (approved 2026-12-20) | [report](architecture/PHASE-0-REPORT.md) | – |
| 1 | Architecture and technical foundation | **Done** (merged in PR #14) | [`specs/001-architecture-foundation`](../specs/001-architecture-foundation/spec.md) | M |
| 2 | Centralised prompt management | **Done** (PRs #17, #18 and #19) | [`specs/002-prompt-management`](../specs/002-prompt-management/spec.md) | M |
| 3 | Visual bible | **Done** (PRs #21, #22 and #23) | [`specs/003-visual-bible`](../specs/003-visual-bible/spec.md) | M |
| 4 | Character references | **Built** (PR #25 and the two after it); the owner locks Dishu and Ruva | [`specs/004-character-references`](../specs/004-character-references/spec.md) | L |
| 5 | Page illustration engine | **Built** (compact, PR after #28) | [`specs/005-page-engine`](../specs/005-page-engine/spec.md) | M |
| 6 | Front and back cover generation | **Built** (compact: Tamil font) | [`specs/006-covers`](../specs/006-covers/spec.md) | L |
| 7 | Book composition and PDF engine | **Built** (compact: paper, print checks) | [`specs/007-pdf-engine`](../specs/007-pdf-engine/spec.md) | L |
| 8 | Quality validation engine | **Built** (compact) | [`specs/008-quality-report`](../specs/008-quality-report/spec.md) | M |
| 9 | Publishing engine | **Built** (compact; Etsy connection added in 19) | [`specs/009-publishing`](../specs/009-publishing/spec.md) | M |
| 10 | AI cost and usage management | **Built** (compact) | [`specs/010-ai-cost`](../specs/010-ai-cost/spec.md) | S–M |
| 11 | UI/UX improvements | **Built** (compact: version changes) | [`specs/011-ui-pass`](../specs/011-ui-pass/spec.md) | M |
| 12 | Production readiness | **Built** (compact) | [`specs/012-production-readiness`](../specs/012-production-readiness/spec.md) | M |
| 13 | Complete UI/UX redesign (8 sub-phases) | **Done** (2026-12-20, PRs #31–#38) | [`specs/013-ui-redesign`](../specs/013-ui-redesign/spec.md) | L |
| 14 | Picture story books | **Built** (2026-12-21, PR #40; Tamil edition, story quick prompts and Letter/A4 printables added later) | [`specs/014-picture-story-books`](../specs/014-picture-story-books/spec.md) | L |
| 15 | Story collection books, story by story (bedtime, festivals, values…) | **Built** (2026-12-21, PR #47; reopen one story at Gate 2 and right-hand story starts added later) | [`specs/015-story-collections`](../specs/015-story-collections/spec.md) | M |
| 16 | Where Dishu and Ruva appear (every page / cover and a few pages / cover only) | **Done** (2026-12-21, PR #43) | [`specs/016-hero-presence`](../specs/016-hero-presence/spec.md) | S |
| 17 | Superhero books (Super Dishu and Captain Ruva, original outfits) | **Done** (2026-12-21, PR #44) | [`specs/017-superhero-books`](../specs/017-superhero-books/spec.md) | S |
| 18 | "How to draw" books (numbered steps, "Now you try!" box, dotted trace for young children) | **Built** (2026-12-21) | [`specs/018-how-to-draw`](../specs/018-how-to-draw/spec.md) | M |
| 19 | Etsy shop connection from Settings, real drafts, daily sales import | **Built** (2026-12-21, PR #50) | [`specs/019-etsy-connection`](../specs/019-etsy-connection/spec.md) | S |
| 20 | Uptime check and browser walk-through | **Built** (2026-12-21) | [`specs/020-uptime-check`](../specs/020-uptime-check/spec.md) | S |
| 21 | Activity books (mazes, dot-to-dot, spot the difference, word search…; most puzzles made free by the app) | **Built** (2026-12-21, PR #49) | [`specs/021-activity-books`](../specs/021-activity-books/spec.md) | M |
| 22 | Comic story books (3–4 panels a page, bubbles lettered by the app; Dishu and Ruva or own characters) | **Done** (PR #52) | [`specs/022-comic-story-books`](../specs/022-comic-story-books/spec.md) | M |
| 23 | Story intelligence (planned, checked and scored stories; improve one page's words) | **Built** (2026-12-23, PRs #54–#60 and the last one after them; no before-and-after proof, the owner skipped the baseline) | [`specs/023-story-intelligence`](../specs/023-story-intelligence/spec.md) | L |
| 24 | Superhero stories and comics (Super Dishu and Captain Ruva in picture stories, comics and collections) | **Built** (2026-12-23) | [`specs/024-superhero-stories`](../specs/024-superhero-stories/spec.md) | S |
| 25 | Illustration intelligence (same characters on every page, planned scenes, better checks and redraws; the owner's brief calls it Phase 24) | **Done** (approved 2026-12-23; all 8 steps live; the new pictures won 17 of 20 blind pairs; the check that failed good pictures is corrected: the picture test, real picture costs, the look of the book, character profiles, planned scenes, picture checks, exact redraws, blind comparison) | [`specs/025-illustration-intelligence`](../specs/025-illustration-intelligence/spec.md) | L |
| 26 | Automatic release (Etsy listings go live by themselves after Gate 3; KDP prepared for the owner, who presses Publish) | **Built** (approved and built 2026-12-25; the owner still connects Etsy and checks a first release) | [`specs/026-automatic-release`](../specs/026-automatic-release/spec.md) | M |
| 27 | Income planner (books to make next every Monday, profit per copy at Gates 1 and 3, advice from sales) | **Built** (approved and built 2026-12-25) | [`specs/027-income-planner`](../specs/027-income-planner/spec.md) | M |
| 28 | Gumroad: finished PDFs uploaded and put on sale by the app | **Built** (approved and built 2026-12-25; the owner still connects Gumroad, runs the test upload and checks a first book) | [`specs/028-gumroad`](../specs/028-gumroad/spec.md) | M |
| 30 | Daily trend books (one rising topic a day becomes a book idea at Gate 1) | **In progress** (approved 2026-12-25; part 1 of 3 built) | [`specs/030-daily-trends`](../specs/030-daily-trends/spec.md) | M |
| 33 | Colouring books with a coloured example (small finished picture and colour guide at the top of each page, the same picture large below it to colour) | **Built** (approved and built 2026-12-25; not tried with the real AI) | [`specs/033-colouring-with-example`](../specs/033-colouring-with-example/spec.md) | M |
| 34 | History stories told by Grandpa and Grandma (real people of the past, facts ticked at Gate 1) | **Built** (approved and built 2026-12-25) | [`specs/034-history-stories`](../specs/034-history-stories/spec.md) | M |
| 35 | Sky Kite Squad: an anime-style team for comics and colouring books | **Built** (approved and built 2026-12-25) | [`specs/035-anime-team`](../specs/035-anime-team/spec.md) | S |
| 36 | Half-price pictures (a choice for each book: the pages are drawn within 24 hours at half price) | **Built** (approved and built 2026-12-26; not tried with real orders) | [`specs/036-half-price-pictures`](../specs/036-half-price-pictures/spec.md) | S |
| 37 | Classic character library (characters of old tales, with their sources, to star in story books and comics) | **Built** (approved and built 2026-12-26; not tried with a real book) | [`specs/037-character-library`](../specs/037-character-library/spec.md) | M |
| 38 | Kids' gift shop (books, return gifts, toys) in `ecommerce/`, landing page first | **Phase A built** (landing page); selling not approved | [`specs/038-gift-shop`](../specs/038-gift-shop/spec.md) | L |
| 39 | The shop at the main address, Book Studio at `/studio` | **Built** | [`specs/039-shop-address`](../specs/039-shop-address/spec.md) | S |
| 40 | Gift shop redesigned: storybook shop with blue doors, three cards, cart, return gift finder | **Live** (2026-12-27, PR #102); kids look with all four children, 2026-12-27, PR #103 | [`specs/040-shop-redesign`](../specs/040-shop-redesign/spec.md) | M |
| 41 | The whole shop as a demo, from the owner's requirements document 1.3: product pages, gift pack builder, demo checkout, requests, owner's pages, smart pricing; no database | **Built as a demo** (approved 2026-12-27); live 2026-12-27, PR #104 | [`specs/041-shop-demo`](../specs/041-shop-demo/spec.md) | L |
| 42 | Dishu and Ruva's friends in the books, Grandpa and Grandma's pictures, and characters from the owner's own pictures | **Built** (asked for 2026-12-27); not tried with the real drawing service | [`specs/042-friends`](../specs/042-friends/spec.md) | S |
| 43 | Colouring and how to draw books with characters of old tales | **Built** (approved 2026-12-28), not tried with the real drawing service | [`specs/043-library-drawing-books`](../specs/043-library-drawing-books/spec.md) | S |
| 50 | Story library: 200 old and true stories, free to retell, that start a book | **Built** (approved 2026-12-28), not tried with the real AI | [`specs/050-story-library`](../specs/050-story-library/spec.md) | S |
| 51 | New Year 2027 in the gift shop: countdown, celebration, admin page | **Built** (asked for 2026-12-28) | [`specs/051-new-year`](../specs/051-new-year/spec.md) | S |
| 53 | 1,083 more characters, and a thing library: 1,305 animals, plants, places, countries, flags and more | **Built** (asked for 2026-12-28), not tried with the real AI | [`specs/053-thing-library`](../specs/053-thing-library/spec.md) | M |
| 52 | Many more stories (1,369), each a story book or a colouring book in one tap | **Built** (asked for 2026-12-28), not tried with the real AI | [`specs/052-more-stories`](../specs/052-more-stories/spec.md) | S |
| 55 | Kids learning books (trace A–Z, numbers 1–20 and first words; letters drawn by the app) | **Built** 2026-12-31 | [`specs/055-learning-books`](../specs/055-learning-books/spec.md) | M |
| 56 | Puzzle books (word search, 9 × 9 sudoku, mazes; large print for adults or ages 8 to 12) | **Approved** 2026-12-31, for the owner's second account | [`specs/056-puzzle-books`](../specs/056-puzzle-books/spec.md) | M |
| 57 | Kids' journals and trackers (happy days, reading, week, travel) | **Planned**, advised for later | [`specs/057-kids-journals`](../specs/057-kids-journals/spec.md) | S |
| 58 | Story videos (a short upright video from a finished story book; Wan 2.2 clips as an extra) | **Planned** 2027-01-01, waits for approval | [`specs/058-story-videos`](../specs/058-story-videos/spec.md) | M |
| 59 | Cheaper pictures: Nano Banana 2.1 as a second drawing service, words still from OpenAI | **Built** 2027-01-02; the owner still enters the Google key and compares a first book | [`specs/059-cheaper-pictures`](../specs/059-cheaper-pictures/spec.md) | S |
| 60 | The shop's gift lists and product page redesigned (first page of the website redesign) | **Built** (approved 2027-01-01) | [`specs/060-shop-product-pages`](../specs/060-shop-product-pages/spec.md) | S |
| 61 | Book Studio's Today page redesigned: waiting books first (second page of the website redesign) | **Built** (approved 2027-01-01) | [`specs/061-today-page`](../specs/061-today-page/spec.md) | S |
| 62 | Book Studio's three approval pages redesigned: key facts first, "Change it" beside Approve (third page of the website redesign) | **Built** (approved 2027-01-01) | [`specs/062-approval-pages`](../specs/062-approval-pages/spec.md) | S |
| 63 | The shop admin's menu and Setup page redesigned: a short menu, settings in four groups (fourth page of the website redesign) | **Built** (approved 2027-01-01) | [`specs/063-admin-setup`](../specs/063-admin-setup/spec.md) | S |
| 64 | The shop admin's orders redesigned: one clear next step, five filters, a page for each customer (fifth page of the website redesign) | **Built** (approved 2027-01-01) | [`specs/064-admin-orders`](../specs/064-admin-orders/spec.md) | S |
| 65 | The shop's home page made shorter: small cards, four gifts, one button colour (sixth page of the website redesign) | **Built** (approved 2027-01-01) | [`specs/065-shop-home`](../specs/065-shop-home/spec.md) | S |
| 66 | The shop's checkout: on a phone the order and its total come first (seventh page of the website redesign) | **Built** (approved 2027-01-01) | [`specs/066-shop-checkout`](../specs/066-shop-checkout/spec.md) | S |
| 67 | Book Studio's New book: the kind of book is chosen from picture tiles (eighth page of the website redesign) | **Built** (approved 2027-01-01) | [`specs/067-new-book-tiles`](../specs/067-new-book-tiles/spec.md) | S |
| 68 | Book Studio's book page: the next step is the largest thing, the rest is folded (ninth page of the website redesign) | **Built** (approved 2027-01-02) | [`specs/068-book-page`](../specs/068-book-page/spec.md) | S |
| 69 | Book Studio's three libraries: every filter in sight and tighter rows (tenth page of the website redesign) | **Built** (approved 2027-01-02) | [`specs/069-library-pages`](../specs/069-library-pages/spec.md) | S |
| 84 | Book Studio's Money and Calendar: what is left first, and what waits for the owner first (eleventh page of the website redesign) | **Built** (approved 2027-01-02) | [`specs/084-money-calendar`](../specs/084-money-calendar/spec.md) | S |
| 85 | The shop's gift pack builder: named steps, and the price always in sight (twelfth and last page of the website redesign) | **Built** (approved 2027-01-02) | [`specs/085-gift-pack-builder`](../specs/085-gift-pack-builder/spec.md) | S |
| 86 | The printable PDF after the owner's tiger sample: clean cover, black-only pages, certificate, goodbye page | **Built** (asked for 2027-01-02), not tried with the real AI | [`specs/086-printable-look`](../specs/086-printable-look/spec.md) | S |
| 87 | A library of gods: each god with its stories, and story and colouring books from there | **Built** (approved 2027-01-02), not tried with the real AI | [`specs/087-god-library`](../specs/087-god-library/spec.md) | M |
| 88 | Update a book that is already made: the newest look for free, new words or a new cover for a few rupees | **Built** (asked for 2027-01-02), not tried with the real AI | [`specs/088-update-books`](../specs/088-update-books/spec.md) | M |
| 89 | Delete a book into the archive, and bring it back | **Built** (asked for 2027-01-02) | [`specs/089-book-archive`](../specs/089-book-archive/spec.md) | S |

Numbers 29 to 32 are kept for the ideas on the owner's progress page that are not approved yet.

S = a few days of small PRs, M = about a week, L = more than a week. Rough, for ordering only.

## Phase notes

### Phase 0 – Project understanding

- **Status:** Done. The owner approved the roadmap and Phase 1 on 2026-12-20.
- **Approved scope:** analysis only, no application code.
- **Completed:** repository analysis ([Phase 0 report](architecture/PHASE-0-REPORT.md)); Spec Kit 1.5.1 set up
  (`.specify/`, `.claude/skills/speckit-*`); constitution 1.0.0; this roadmap; Phase 1 spec, plan and tasks drafts.
- **Files:** `.specify/**`, `.claude/skills/speckit-*/**`, `docs/architecture/PHASE-0-REPORT.md`,
  `docs/IMPLEMENTATION-ROADMAP.md`, `specs/001-architecture-foundation/*`, a short "Spec Kit" section in `CLAUDE.md`.
- **Database changes:** none. **Tests:** none run (docs only); CI on `main` (2b3459b) is green.
- **Known issues:** see report section G.
- **Next:** Phase 1.

### Phase 1 – Architecture and technical foundation

- **Status:** Done. Approved 2026-12-20 (decision card), merged in PR #14.
- **Approved scope:** [`specs/001-architecture-foundation`](../specs/001-architecture-foundation/spec.md): retry
  short-lived AI errors, reserve the cost before each paid call, lock book jobs per book, log scopes, doc fixes.
- **Completed:** all tasks T001–T014 (see `tasks.md`). How it works: [`architecture/RELIABILITY.md`](architecture/RELIABILITY.md).
- **Files modified:** `Core/Ai/AiServiceException.cs`, `Infrastructure/Ai/AiOptions.cs`, `Ai/AiService.cs`,
  `Ai/OpenAi/OpenAiClient.cs`, `Ai/AiGateway.cs`, `Jobs/BookJobs.cs`, `DependencyInjection.cs`,
  `Colouring/ColouringGenerator.cs`, `Listings/ListingBuilder.cs`, `src/bookstudio.json`, `Worker/appsettings.json`,
  `README.md`, `CLAUDE.md`, `docs/AI-AND-STORES.md`. **Created:** `Infrastructure/Jobs/BookJobLock.cs`,
  `docs/architecture/RELIABILITY.md`, `tests/.../Jobs/BookJobLockTests.cs`.
- **Database changes:** none (no migration). Uses PostgreSQL advisory locks only.
- **Tests:** 139 → 166 test cases, all passing locally with PostgreSQL 16 (`dotnet build` and `dotnet test`,
  Release). New: retries and waits (`OpenAiClientTests`), busy stop note (`AiFailureTests`), reservation, parallel
  calls and release on failure (`AiGatewayTests`), per-book locks (`BookJobLockTests`).
- **Changes from the plan:** a failed call's reservation is removed rather than set to zero; stale reservations are
  kept as estimates (not cleared), because the provider may have charged them; `BuildListing` is locked too; the
  per-book lock is an advisory lock (`BookJobLock`) rather than Hangfire's attribute.
- **Known issues:** the Settings "Test" button now also retries busy errors, so it can take up to about 40 seconds
  when the service is busy. Jobs are still queued after the save, not inside it (low risk, left for Phase 12).
- **Next recommended phase:** Phase 2, centralised prompt management.

### Phase 2 – Centralised prompt management

- **Status:** done. Approved 2026-12-20 with both recommended answers (English only until the Tamil font; retry a bad
  answer once). Spec: [`specs/002-prompt-management`](../specs/002-prompt-management/spec.md).
- **Part 1 (built):** structured prompt fields (migration `AddPromptStructure`, 7 nullable columns), `{{Name}}`
  fill-ins, `JsonAnswerChecker`, `AiGateway.PromptJsonAsync` (check, retry once, stop with a clear note) used by
  the page list, the listing and idea suggestions; system part and temperature sent only when set; built-in
  categories, schemas and sample fill-ins (added as a new version only to prompts still on built-in wording).
  Tests: 166 → 194, all passing.
- **Part 2 (built):** Settings → AI prompts is grouped by category; text prompts have "More settings" (system part,
  temperature, longest answer, expected answer as JSON schema; a bad schema is refused). **Try it** (`PromptTrial`,
  `PromptTryPanel.razor`) runs the wording being edited, saved or not, with the prompt's sample fill-ins: it shows the
  most it can cost first, then the answer, picture (saved under `prompt-tests/`) or check result, whether a JSON answer
  matches, and the real cost. It goes through `AiGateway` (spending guard; cost row "prompt test: key" with no book)
  and never changes a book or the saved prompt. **Compare versions** (`WordDiff`, `PromptComparePanel.razor`) marks
  removed and added words, stacked on the phone and side by side on desktop, with the books and pictures each version
  made. No database change. Tests: `PromptTrialTests`, `WordDiffTests`.
- **Part 3 (built):** each book has a language (`NewIdea.Language` → the existing `Book.Language`; New idea offers
  `BookLanguages.Offered`, English only; any other language is refused). `colouring.page-list` and `listing.write`
  gain one `{{Language}}` sentence (old wordings under `replaces`), filled by the generator and the listing builder.
  For an English book the prompts read as before apart from that sentence. A prompt saved in Settings is never
  replaced by a new built-in wording, even when its words are an old built-in wording.
- **Files created:** `Core/Books/BookLanguages.cs`, `Infrastructure/Prompts/JsonAnswerChecker.cs`, `PromptTrial.cs`,
  `WordDiff.cs`, migration `AddPromptStructure`, `Web/Components/Shared/PromptTryPanel.razor`,
  `PromptComparePanel.razor`, tests `PromptTemplateTests`, `JsonAnswerCheckerTests`, `PromptJsonTests`,
  `PromptTrialTests`, `WordDiffTests`, `BookLanguageTests`. **Modified:** `PromptTemplate`, `AiModels`,
  `AiServiceException`, `AiGateway`, `OpenAiClient`, `PromptLibrary`, `default-prompts.json`, `ColouringGenerator`,
  `ListingBuilder`, `BookWorkflow`, `NewIdea.razor`, `SettingsPanels.razor`, `app.css`, `docs/AI-AND-STORES.md`.
- **Database changes:** one additive migration, `AddPromptStructure` (7 nullable columns on `PromptTemplates`).
  Existing prompts and books are unchanged; built-in prompts the owner never edited get their structure as a new
  version.
- **Tests:** 166 → 211, all passing locally with PostgreSQL 16 and in CI.
- **Changes from the plan:** Try it is a small `PromptTrial` service rather than a `PromptLibrary` method; Compare
  shows the two versions (stacked on the phone) with removed and added words marked, plus changed settings.
- **Known issues:** the new screens were checked by build and tests, not in a browser (sign-in needs the owner's
  authenticator code). Only picture prompts record their version on the book's assets, so "made N books" counts
  pictures only. Test pictures under `prompt-tests/` are never cleaned up (small; Phase 12).
- **Next recommended phase:** Phase 3, the visual bible. It needs the owner's approval before it starts.
- **Outside the roadmap:** a picture-story-books change was built on 2026-12-20 before this roadmap was seen, and is
  kept as a patch (not merged). Picture stories stay planned for after Phases 3–7, unless the owner asks otherwise.

Extend `PromptTemplate` (not a new prompt system): category, system and user text, model settings, output format and
a JSON schema, `{{Variable}}` fill-ins alongside today's `{name}` ones, an answer validator in `PromptLibrary`, a
"try this prompt" button using the fake or real model (with its cost shown), and side-by-side version comparison in
Settings. Adds a `{{Language}}` variable, the first step to Tamil. Existing books keep their recorded prompt versions.

### Phase 3 – Visual bible

- **Status:** done. Approved 2026-12-20 with both recommended answers (its own prompt; a series book reuses
  the series' approved bible). Spec: [`specs/003-visual-bible`](../specs/003-visual-bible/spec.md).
- **Part 1 (built):** `Core/Books/VisualBible.cs`; `BookVersion.VisualBibleJson` (migration `AddVisualBible`, one
  nullable column), copied to each new version; built-in prompt `book.visual-bible` (Planning, JSON schema) made
  through `AiGateway.PromptJsonAsync` in `PrepareIdeaAsync`, before anything is saved; brand heroes replace its
  characters; a series book copies the latest Gate-1-approved bible of its series (no call); the Gate 1 estimate
  counts the call. Tests: `VisualBibleTests`; 211 → 219.
- **Part 2 (built):** `colouring.line-art` and `colouring.cover-art` end with `{{VisualBible}}` (old wordings under
  `replaces`); pages get the style, lines, backgrounds, characters, rules and things to avoid; the cover also gets the
  colours and light. Books without a bible get exactly the old prompt. Tests: `VisualBiblePictureTests`.
- **Part 3 (built):** `VisualBibleCard.razor` on Gate 1 (view with colour swatches, safety word list, Edit, "New
  look" with a note); `BookWorkflow.SaveVisualBibleAsync` (new version + `HumanEdit` "Visual bible") and
  `RedoVisualBibleAsync` → job `RedoVisualBible` → `ColouringGenerator.RedoVisualBibleAsync` (bible only, new
  version). Only while the book is at `Idea`. The Gate 1 approval's `VersionNumber` names the approved bible.
  Tests: `VisualBibleGateTests`.
- **Database changes:** one additive migration, `AddVisualBible` (`BookVersions.VisualBibleJson`, nullable).
- **Tests:** 211 → 227, all passing locally.
- **Changes from the plan:** the safety word list is shown on the Gate 1 card instead of being stored; the approval
  note was left as it is because the approval already records the version.
- **Known issues:** the Gate 1 card was checked by build and tests, not in a browser. A page redrawn at Gate 2 uses
  the bible of the book's current version, which is the approved one, because the bible can't change after Gate 1.
- **Next recommended phase:** Phase 4, character references. It needs the owner's approval before it starts.

### Phase 4 – Character references (record)

- **Status:** built in three parts. Approved 2026-12-20 with both recommended answers (4 views per character;
  pictures with every page and the cover). On 2026-12-20 the owner chose **1 picture per character** with each page
  drawing (full body), after the real price was checked. Spec: [`specs/004-character-references`](../specs/004-character-references/spec.md).
- **Part 1:** `Character` gains versions (`LineageId`, `Version`), `State` (Draft, Locked, Archived), `IsBrand`,
  approval fields; `Asset` gains `CharacterId`, `View`, `RedoCount`, `ReferenceCharacterIds`. `CharacterStudio` and
  Settings → Characters. Dishu and Ruva seeded as drafts once. Tests: `CharacterStudioTests`.
- **Part 2:** prompts `character.sheet` and `character.sheet-check`; 4 views (front, side, full body, expressions),
  each checked, redrawn up to the redo limit, cost rows with no book; **Approve and lock** only when all 4 passed.
  Tests: `CharacterPictureTests`.
- **Part 3:** `ImageRequest.References`; `OpenAiClient` sends a request with references to `images/edits` (pictures
  as data URLs) and one without to `images/generations` exactly as before; `Ai__OpenAi__ImageReferenceUsd` (default
  $0.009, about 1,024 input tokens at $8 per million). `CharacterReferences` picks the book's characters (locked brand
  characters when Settings has brand heroes, plus the series' locked characters), fixes their versions on the book's
  first drawing, and adds their pictures and a "who is who" line (`{{References}}` at the end of `colouring.line-art`
  and `colouring.cover-art`). Settings → Books → "Character pictures sent with each page drawing": 0, 1 (default) or
  2; the cover always gets at least one. The Gate 1 estimate counts them. A book drawn before any character was
  locked keeps its look. Tests: `CharacterReferenceDrawingTests`, `OpenAiClientTests`.
- **Database changes:** one additive migration, `AddCharacterReferences`.
- **Tests:** 227 → 247, all passing locally.
- **Cost:** about ₹18 per character, once (4 pictures and checks). Each reference picture adds about ₹0.8 to a
  drawing, so a brand book with Dishu and Ruva pays about ₹1.6 more per page and cover: about ₹50–65 more for a
  30-page book with redraws. The plan's first guess (₹0.5–1.5 per page) was low.
- **Known issues:** checked by build and tests, not in a browser or against the real image service. The owner still
  has to make and lock Dishu's and Ruva's pictures on the phone; until then books are drawn as before.
- **Next recommended phase:** Phase 5, the page illustration engine. It needs the owner's approval before it starts.

### Phases 5–12 – compact build

- **Status:** Built in one pull request on branch `claude/project-thread-52jlzw` (one commit per phase), waiting for
  the owner's review and merge. Approved 2026-12-20: the owner asked to "finish all the remaining phases, in short".
- **Approved scope:** each phase in a compact form; each `specs/NNN-*/spec.md` says what was left out and why.
- **Completed:**
  - **5** Earlier drawings per page (use one again for free), group redraw of ticked or flagged pages with one note,
    lock or unlock many pages, redraw estimate, drawing progress bar. `Asset.Origin`.
  - **6** Noto Sans Tamil (OFL) embedded as the fallback font in every printed text style; Tamil offered next to
    English (English stays the default).
  - **7** Paper setting (white or cream) drives the spine and cover size; `PdfInspector` and `PrintCheck` read the
    finished PDFs (page count, size, embedded fonts, pictures, cover size); results in the KDP pack.
  - **8** Quality report at Gate 2 (Pass, Warning, Failed): missing pages, same picture twice (file hash), same
    subject twice, sharpness, page checks, print files. The owner can accept a failed check with a note (logged as
    a HumanEdit), never a safety check.
  - **9** Store listing limits in `bookstudio.json` (title, keyword count and length, description, price) checked
    at Gate 3 save and approval; keywords fitted to the store; "Download everything (zip)" after Gate 3; publishing
    history in the KDP pack.
  - **10** `Cost.EstimateUsd`, redraw marks on drawing costs, AI cost report on Money (by step, by model, estimate
    against actual, redraws, per published book), one warning a month at 80% of the monthly limit.
  - **11** The book page says what changed in each version and links to older interior PDFs.
  - **12** Weekly zip of book files and data-protection keys, alert when a job fails for good, backup copy and
    restore steps in `docs/BACKUP.md`, [production readiness report](deployment/PRODUCTION-READINESS.md).
- **Database changes:** two additive migrations: `AddAssetOrigin` (Assets.Origin) and `AddCostEstimate`
  (Costs.EstimateUsd). Override fields live in the existing page-check JSON.
- **Tests:** 247 → 285, all passing locally (`dotnet build` 0 warnings).
- **Cost:** nothing new; the reports and checks make no AI calls.
- **Known issues:** checked by build and tests, not in a browser or against the real AI and stores. Still open:
  Etsy shop connection (OAuth) and sales import, automatic off-server backup copy, an uptime check, layouts for
  picture story books (story books aren't built yet).
- **Next:** the owner reviews and merges the pull request; story books are the next big piece of work.

A versioned, approvable visual bible per book (style, palette, lighting, backgrounds, characters, rules, things to
avoid), generated as validated JSON from the book's details. Likely stored on `BookVersion` (JSON column) or a small
`VisualBible` table: the plan decides by the smallest schema change. It grows today's `BookVersion.Hero` and the
brand heroes in `BookDefaults.Heroes`. Shown at Gate 1, so the owner approves it with the idea. Cost: one text call.

### Phase 4 – Character references

Use the existing `Character` and `Series.Characters` tables and `AssetKind.CharacterReference`: description,
versions, approval, lock, and reference sheets (front, side, full body, expressions). Extend `ImageRequest` with
optional reference images and use them where the provider supports it (to verify against the provider's current
API). Dishu and Ruva become the first locked brand characters. Cost: about 3–5 pictures per character, once.

### Phase 5 – Page illustration engine

Build on `ColouringGenerator.DrawPageAsync`: pages drawn from the visual bible and character references, generate one,
all, failed or selected pages, keep every earlier drawing, compare versions, approve and lock pages, progress on the
book page. No regeneration of pages that passed.

### Phase 6 – Front and back covers

Build on `PaintCoverAsync` and `ColouringBookLayout`: separate front and back art versions, cover approval, more
editing (author, positions, colours, style), and the visual bible plus character references in cover prompts. Text
stays code-drawn (already true). Adds a Tamil-capable font (for example Noto Sans Tamil or Mukta Malar, both OFL) and
checks QuestPDF's shaping of Tamil text.

### Phase 7 – Book composition and PDF engine

Move `PrintSpec` sizes into configuration (trim sizes, paper types, bleed, spine per page, per store). Layout for
picture storybooks and activity books next to colouring books, wraparound cover from the same numbers, and a PDF check
(page count, sizes, fonts embedded, images present). Old versions keep their PDFs.

### Phase 8 – Quality validation engine

One quality report per version with Pass, Warning and Failed: deterministic checks first (missing or duplicate pages,
duplicate pictures by image hash, resolution, print boundaries, PDF checks), then AI checks (character consistency
against references, style, objects, text). Manual override with an audit record. Regenerate affected items from the
report.

### Phase 9 – Publishing engine

Package downloads (KDP and Etsy) with a platform checklist, platform rules as configuration, Etsy shop connection
screen (OAuth), publishing history. Nothing is uploaded without the owner's approval.

### Phase 10 – AI cost and usage

Link costs to assets and operations, read real image costs where the provider reports them, show estimate versus
actual, cost per published book, retry costs, provider and model comparison, and an "approve this expensive step"
prompt above a set amount. Parts may move earlier (cost reservation is in Phase 1).

### Phase 11 – UI/UX

Each phase adds its own screens in the current storybook design. This phase is a final pass: progress indicators,
version comparison, background job status and error messages made consistent. Working screens are kept.

### Phase 12 – Production readiness

Backups of drawings, PDFs and data-protection keys (off the server), restore test, monitoring and error alerts,
duplicate-job prevention review, rate-limit handling review, migration safety checklist, secrets review, and a
production-readiness report.

### Phase 13 – Complete UI/UX redesign

- **Status:** done. The owner approved all eight sub-phases on 2026-12-20 and asked for each to be merged
  after green CI without waiting. Shipped in PRs #31 (analysis), #32 (design system), #33 (app shell), #34 (main
  screens), #35 (journey stepper, stage tracking, live gallery), #36 (cover designer), #37 (polish) and #38 (testing
  and docs). 316 tests pass; every screen was checked at 390, 820 and 1280 px with no sideways scrolling. Analysis: [UI-REDESIGN-ANALYSIS.md](architecture/UI-REDESIGN-ANALYSIS.md).
- **Sub-phases:** 1 analysis · 2 design system · 3 app shell · 4 main screens · 5 generation workflow, stage
  tracking and image gallery · 6 cover studio · 7 polish · 8 testing.
- **Database changes:** none. **AI cost:** none.

### Phase 16 – Where Dishu and Ruva appear

- **Status:** built 2026-12-21 (approved in the project thread: "All in order... Do not wait for me").
- Each book chooses Every page, Cover and a few pages, or Cover only (suggested from the theme; Settings default).
  Theme pages are drawn and checked with no people and no hero pictures; the cover always has the boys. Gate 1 can
  change the choice and single pages.
- **Database changes:** `Books.HeroPresence`, `Pages.WithHeroes`. **AI cost:** none added (slightly less per theme page).

### Phase 17 – Superhero books

- **Status:** built 2026-12-21 (same approval). Original outfits only; known superheroes are never drawn and the
  checks fail look-alikes. Superhero books join the "Super Dishu & Captain Ruva" series; outfit reference pictures
  are drawn only when the owner taps "Make reference pictures" in Settings → Characters.
- **Database changes:** `Books.Superheroes`; `BookVersions.Hero` up to 1200 characters. **AI cost:** none added.

### Phase 18 – "How to draw" books

- **Status:** built 2026-12-21 (same approval). A new book type: each page is one AI step sheet (4 steps for ages 5
  and under, 6 for older) that the app cuts into numbered steps, with a "Now you try!" box and, for young children,
  dotted lines to trace. Same gates, checks and stores as colouring books.
- **Database changes:** none (book type stored as text). **AI cost:** one picture per page, as a colouring page.

### Phase 19 – Etsy shop connection and sales import

- **Status:** built 2026-12-21 (the owner said "1 ok"). Settings → Etsy shop takes the app's keystring and shared
  secret (encrypted, owner only) and connects the shop with Etsy's OAuth sign-in (PKCE). Approved books then become
  real Etsy drafts; paid orders are imported to Money every morning and on demand, each order line once.
- **Database changes:** `Sales.StoreLineId` with a unique index. **AI cost:** none.
- **Open:** whether Etsy accepts a callback on the server's IP address (no domain); tried when the owner connects.

### Phase 20 – Uptime check and browser walk-through

- **Status:** built 2026-12-21 ("other tech things"). `.github/workflows/uptime.yml` checks `/health`,
  `/health/ready` (database and worker heartbeat) and the HTTPS certificate every 15 minutes, three tries a minute
  apart; a problem opens an issue "Book Studio is down" assigned to the owner (GitHub email and phone app), closed
  automatically when the site is back. The server address stays in the `VPS_HOST` secret, never in logs or issues.
- **Browser walk-through:** every screen and all four book types (colouring, how to draw, picture story, story
  collection) were taken through all three gates in headless Chromium with the stand-in AI, at 390, 820 and 1280 px:
  no console errors, no server errors, no sideways scroll ([report](architecture/BROWSER-WALKTHROUGH.md)).
- **Database changes:** none. **AI cost:** none.
### Phase 21 – Activity books

- **Status:** built 2026-12-21 (owner approved all 12 activities on a decision card), PR #49.
- Switches on `BookType.Activity`: 12 activities, of which 7 are made by the app for free and 5 are built on one AI
  picture each; one sticker sheet per book is cut up and reused; every puzzle is proved solvable; answers at the back.
- **Database changes:** none (activity data in `Pages.Text`, one activity in `Books.StoryKind`, new asset kind
  `StickerSheet` stored as text). **AI cost:** about ₹85–100 for 30 mixed pages; about ₹15 for a book of only
  free puzzles. Flow: [`architecture/activity-book-flow.png`](architecture/activity-book-flow.png).

### Phase 22 – Comic story books

- **Status:** done (PR #52, 2026-12-21). Follow-up PR (2026-12-22): layout switching at Gate 2 (free re-fit or
  redraw) and comic word limits in Settings.
- A new book type `Comic`: the owner approves the whole comic script (pages, panels, bubbles) at Gate 1, then the
  story picture chart; one AI picture per page is cut by the app into 3 or 4 panels in rounded frames; every
  bubble, narration box and sound word is lettered by the app (English or Tamil). Cast per book: Dishu and Ruva
  or the story's own original characters. 8.5 × 11 in premium colour for KDP, Letter/A4 printables for Etsy.
- **Database changes:** none planned (`HeroPresence.None` added). **AI cost:** about ₹7 a page; about ₹170 a
  16-page book with Dishu and Ruva, about ₹140 with own characters. Flow:
  [`architecture/comic-book-flow.png`](architecture/comic-book-flow.png).

### Phase 23 – Story intelligence

- **Status:** built 2026-12-23. The owner chose to go live without the five baseline stories, so nothing here claims
  that stories improved. Not measured with the real AI yet.
- **PR 1:** ages 5-7, 7-9 and 9-12; stories with missing or extra pages are refused; a retry tells the AI what was
  wrong; accepted checks survive edits to other pages; heroes must be named in the words; story jobs can be stopped;
  estimates leave room for the gateway's hold; each story records its prompts and model.
- **PR 2 (T011–T018):** editable writing styles for four age groups; story kinds for picture stories and comics; an
  outline is planned before the words and shown at Gate 1; a stopped job does not pay for the same answer twice. One
  more text call for each story (about ₹2).
- **PR 3 (T019–T022):** free checks for repeats, page order, names, places, sentence length and reading level.
- **Additions (T043–T046):** timed-out calls stay in the costs; Gate 1 shows the rewrites and their price; longer pages
  and stories for ages 9-12; the exact answer format is sent to the AI service.
- **PR 4 (T023–T029):** AI safety check that can hold a story, a review in eight parts with a score and reasons, and one
  automatic improvement of weak pages.
- **PR 5 (T030–T035):** improve one page's words, before and after, and earlier words back for free.
- **PR 6 (T039–T042):** every kind of book tested from idea to KDP package; documents.
- **Database changes:** `AddStoryPlanAndReview` adds nullable `StoryPlanJson` and `StoryReviewJson` to `BookVersions`.
- **AI cost (estimates):** about ₹12 more for a picture story or comic and ₹75 more for ten collection stories; about
  ₹3 for one improved page.

### Phase 24 – Superhero stories and comics

- **Status:** built 2026-12-23 (the owner chose it on a decision card). The superhero choice of Phase 17 now works for
  picture stories, story collections and comics that star Dishu and Ruva. The outfits are on the chart, every page and
  the cover; the checks fail look-alikes; the planner and writers get the superhero rules and new story rules
  (Settings → Book defaults).
- **Also changed:** outfit pictures are used in any series; without them the everyday pictures give only faces and hair.
  A colour story no longer copies the look of a black-and-white book in its series.
- **Fixed on the way:** with locked characters, story pages were asked for as line art; they are now asked for in colour.
- **Database changes:** `WidenHero`: `BookVersions.Hero` up to 2000 characters. **AI cost:** no extra call for a page.
- **Known issues:** not tried with the real AI; the chart shows the outfits before any page is paid for.

### Phase 26 – Automatic release

- **Status:** built 2026-12-25 in four parts (PRs 79, 81, 82 and the KDP steps). Story books can reach Live. A failed
  Etsy upload carries on with the same listing. After Gate 3 an Etsy listing goes live by itself when the owner turned
  that on, and can be held or taken off. The KDP page is a list of steps that remembers what is done.
- **Database changes:** `AddReleaseSteps`: three columns on `PublishJobs`. **AI cost:** none. Etsy charges $0.20 a listing.
- **Known issues:** not tried with the real Etsy; the owner must connect the shop and check the first release. "How to
  draw" books stay Etsy drafts. KDP has no upload API, so the owner pastes and presses Publish.

### Phase 27 – Income planner

- **Status:** built 2026-12-25 (the owner chose "Income planner, then Gumroad" on a decision card). Ideas → Income
  planner proposes books every Monday at 8:00 AM India time until two are waiting. Each proposal says who buys the book,
  why, the risk and what the judgement rests on. Gates 1 and 3 show what one copy earns in each store.
- **Database changes:** `AddBookProposals`: one new table. **AI cost:** one text call a week, two at most.
- **Known issues:** not tried with the real AI. Demand is a guess until books sell. KDP sales count only when they are
  typed in on Money. Story collections are not proposed. Store fees are configuration and must be updated by hand.

### Phase 28 – Gumroad

- **Status:** built 2026-12-25 in three parts (PR 85 and the two after it). Settings → Gumroad takes the owner's token and
  tries an upload. After Gate 3 a book goes on sale on Gumroad by itself when the owner turned that on, which needs a test
  that worked. "Sell on Gumroad too" adds a book that already passed the gates. Sales come in every morning.
- **Database changes:** `AddStoreUrl`: one column on `Listings`. **AI cost:** none. Listing on Gumroad is free.
- **Known issues:** not tried with the real Gumroad; some of its answers are known only from other developers' notes.
  Gumroad's marketplace shows a book only after $100 of sales, a category and a first sale, so links must bring the first
  buyers. The app doesn't set Gumroad's category.

### Phase 30 – Daily trend books

- **Status:** approved 2026-12-25; part 1 of 3 built. Ideas → Daily ideas → "Find one now" searches the web for a rising
  topic. The app keeps only pages the search really opened, needs two different websites, and refuses topics that end too
  soon, repeat an earlier one or earn too little. It suggests a book and starts none. Part 2 makes it run each morning.
- **Database changes:** `AddTrends`: two columns on `BookProposals` and the table `TrendRuns`. **AI cost:** about ₹6 a search,
  ₹11 at most, twice that if asked again.
- **Known issues:** not tried with the real AI. No store lets the app read rival books, so the owner looks with one tap.

### Phase 33 – Colouring books with a coloured example

- **Status:** built 2026-12-25. New book → "Colouring with example". The AI draws one flat-colour picture with black
  outlines for each page; the app traces the drawing to colour from it and reads the colour guide from its colours. The
  colour picture is small at the top and the drawing fills the rest (the owner's change on the same day). Gate 1 always shows
  one real page. New, original characters, or (since 2026-12-28) characters of old tales from the character library.
  Since the same day the colour picture stands at the top right, and Gates 1 and 2 show the page as it is printed.
  After the owner's first real book (also 2026-12-28): every page has its own scene, view and colours, outlines are bold, and
  books for adults have a grown-up style and only their own characters.
- **Database changes:** none. **AI cost:** about ₹196 for 30 pictures (limit ₹300), the same as 30 normal drawings.
- **Known issues:** the owner's first book (30 pages) traced cleanly with the real AI; the different views and colours are not
  tried with it yet. The income planner doesn't suggest this kind yet.

### Phase 34 – History stories

- **Status:** built 2026-12-25 (the owner chose "Yes, with real people from the past" on a decision card). A story
  collection of the kind History: the owner approves each name and ticks each fact at Gate 1, a grandparent tells the
  story, the words are held until they match the facts, and each story ends with "What is true in this story".
- **Rule change:** constitution 1.3.0, Principle V: real people of the past, in history books only.
- **Database changes:** `AddStoryHistory`: nullable `StoryParts.HistoryJson`. **AI cost (estimate):** about ₹217 for 6 stories.
- **Known issues:** not tried with the real AI. The owner still makes and locks Grandpa's and Grandma's pictures.
  Characters from novels are not approved and not built.

### Phase 35 – Sky Kite Squad, an anime-style team

- **Status:** built 2026-12-25 (the owner chose "Yes, the new team stars alone" on a decision card). Five original children
  with kites and a squirrel, for colouring books, colouring with example and comics. Added in Settings → Characters, ticked in New
  book. Dishu and Ruva are not in these books; the logo stays on the cover.
- **Database changes:** `AddKiteSquad`: `Books.KiteSquad`. **AI cost (estimate):** ₹90 to ₹120 once for the team's pictures.
- **Known issues:** not tried with the real AI. The name needs a trademark check before the first cover. The income planner
  doesn't suggest the team yet.

### Phase 36 – Half-price pictures

- **Status:** built 2026-12-26. A box at Gate 1, off at first, for every kind of book except story collections. The pages are
  ordered through OpenAI's Batch API; the book waits and goes on by itself. If OpenAI refuses, the pages are drawn at the normal price
  and the owner is told.
- **Database changes:** `AddHalfPricePictures`: `Books.HalfPricePictures`, table `PictureOrders`. **AI cost:** half for page pictures.
- **Known issues:** not tried with real orders. OpenAI's own pages disagree on whether 2.6 Flare is covered.

### Phase 37 – Classic character library

- **Status:** built 2026-12-26 in three pull requests: the character files and the safety rule, the library page, and
  "Make a story" for picture story books and comics.
- **Database changes:** `AddLibraryCharacters`: `Books.LibraryCharacterIds`. **AI cost:** none for the library; the rules add
  well under ₹1 to a book (estimate).
- **Known issues:** see [`data/character-library/README.md`](../data/character-library/README.md) for what was checked and what was not.

### Phase 38 – Kids' gift shop

- **Status:** Phase A approved and built (2026-12-27). A separate shop for customers in the same repository (`ecommerce/`), to be linked to
  Book Studio. Phase A is a static landing page: the owner's four children in a short film, then three 3D doors that open to books, toys and return gifts. Selling is not approved yet.

### Phase 39 – The shop at the main address, Book Studio at /studio

- **Status:** approved and built 2026-12-27. Old Book Studio links are sent on. **Database changes:** none. **AI cost:** none.
- **Known issues:** both sites share one address, so the shop should get its own domain before it takes orders.

### Phase 40 – Gift shop redesigned

- **Status:** live 2026-12-27 (PR #102). The finalized landing screen (same day) is a private preview until the owner says yes.
  **Database changes:** none. **AI cost:** none.
- **Known issues:** sample products only; contact, delivery of toys, ways to pay, returns and terms are left out until the owner gives them;
  ordering is not built.

### Phase 44 – The real online shop

- **Status:** built 2026-12-28 on the owner's word, all 14 parts of the brief; live when the owner merges. Accounts, admin portal at `/admin`, books
  from Book Studio, stock, Razorpay, parcels, orders, GST, emails, reports. Spec: `specs/044-online-shop`, documents: `docs/ecommerce`.
- **Database changes:** `OnlineShop`: 50 new tables in the schema `shop`. **AI cost:** none.
- **Known issues:** no real Razorpay, courier, Google or mail account was tried. The owner's list is in
  [`ECOMMERCE_IMPLEMENTATION_PROGRESS.md`](ecommerce/ECOMMERCE_IMPLEMENTATION_PROGRESS.md).

## Dependencies

```
1 ─► 2 ─► 3 ─► 4 ─► 5 ─┬─► 8 ─► 9
               │       └─► 7
               └──────────► 6 ─► 7
10: any time after 1 (needs 5 for per-asset costs)
11: inside every phase; final pass after 9
12: any time after 1; file backups are worth doing early
```

- Phase 2 before 3: the visual bible needs structured, validated JSON answers.
- Phase 4 needs reference-image support in `IImageModel`; the provider's API decides how much is possible.
- Story books and Tamil are not separate phases in the brief. Tamil starts in Phase 2 (language variable) and is
  completed in Phases 6–7 (fonts, layout). Picture story books need Phases 3–7; their spec is Phase 14
  ([`specs/014-picture-story-books`](../specs/014-picture-story-books/spec.md), flow diagram in
  [`architecture/picture-story-flow.png`](architecture/picture-story-flow.png)).

## Owner decisions (20 December 2026)

1. **Phase order:** approved as listed above.
2. **Dishu and Ruva:** (since 25 December 2026 not in Sky Kite Squad books) locked brand characters in every book (Phase 4 makes them the first locked characters;
   Phase 3's visual bible always includes them).
3. **Language:** English is the default for every book. The owner can choose another language (Tamil first) for a
   book when needed. Phase 2 adds the language choice and `{{Language}}` prompt variable; Phases 6–7 add the Tamil font
   and layout.

### Phase 45 – New look for the shop's admin portal

- The owner asked for a complete redesign on 2026-12-28. Look and layout only: no server change. Spec: `specs/045-shop-admin-look`.
- Follow-up the same day, asked by the owner: suppliers and purchase orders are hidden, because the products are the shop's own. A tick in
  Store details shows them.

### Phase 46 – Book Studio in the look of the shop's admin

- The owner asked for it on 2026-12-28, with its own colours so that the two are not mixed up. Look and layout only. Spec:
  `specs/046-studio-look`.

### Phase 47 – Book Studio and the shop's admin as two apps

- The owner asked on 2026-12-28 to install the studio and use it like an app, and chose two apps. Spec: `specs/047-install-as-apps`.

### Phase 48 – Searchable dropdowns and a master list of places in the shop's admin

- The owner asked for it on 2026-12-28. Every dropdown can be searched; states, towns and areas with PIN codes are kept under Setup.
  Spec: `specs/048-shop-places`.
- Follow-up the same day, asked by the owner: a WhatsApp button in the shop. It shows once a number is saved in Store details, and opens a chat
  with a first message. No messages are sent by the app itself.

### Phase 49 – Notifications on the owner's phone and computer

- The owner asked for it on 2026-12-28, low stock included. Both installed apps send their news. Spec: `specs/049-notifications`.

### Phase 50 – Story library

- The owner asked for the 200 stories on 2026-12-28 and approved the plan the same day. Ideas has a page Stories: pick one story, or tick several
  small ones for a collection, and New book opens filled in. True stories open as a history book. Spec: `specs/050-story-library`.

### Phase 51 – New Year 2027 in the gift shop

- The owner asked for it on 2026-12-28 and said to put it live. A countdown to midnight in India on the shop's first screen, then a celebration for
  72 hours, set up under Setup, New Year in the shop's admin. No database change, no new package. Spec: `specs/051-new-year`.
- Since 2026-12-29 the shop is closed for visitors: they see only the countdown, then the New Year wish, until the owner opens it. The team sees the shop.

### Phase 52 – Many more stories

- The owner asked for as many stories as possible on 2026-12-28, for story books and colouring books, and said to put it live. The library has 1,369
  stories (1,309 free to use), and a story's page has the buttons Story book and Colouring book. Spec: `specs/052-more-stories`.

### Phase 53 – More characters, and a thing library

- The owner asked on 2026-12-28 for as many characters as possible, then animals, flowers, national leaders, flags, countries and other useful
  things for stories and colouring books, and said to put it live. Ideas has a page Things. Spec: `specs/053-thing-library`.

### Phase 54 – Old tales in an anime style

- The owner approved the plan and going live on 2026-12-29. A tick in New book draws an old tale, such as The Jungle Book, in an anime style of our
  own. Spec: `specs/054-anime-old-tales`.

### Phase 55 – Kids learning books

- The owner asked for the plan on 2026-12-31 and chose "Build the full book" on a decision card the same day. Spec: `specs/055-learning-books`.
- The step shared with Phases 56 and 57 is built (`MadeBook`). No database change, no AI cost.
- Pull request 135 brought the letter shapes and the pages; the next one the book itself: New book, words, picture sheets, Gates 1 and 2, price and wording.
- Left for the owner: make one real book, order one printed proof and try it with a child.

### Phases 56 and 57 – Puzzle books, and kids' journals

- The owner asked on 2026-12-31 to plan the other book types too, for two accounts working at the same time. Phase 56 was approved the
  same day (decision card: "Yes, side by side"); Phase 57 is not approved. Who does what,
  and the shared first step: [`NEW-BOOK-TYPES.md`](NEW-BOOK-TYPES.md).

### Phase 58 – Story videos

- The owner asked on 2027-01-01 whether Wan 2.2 can be used, and then for this plan. Nothing is built. Spec: `specs/058-story-videos`.

### Phase 59 – Cheaper pictures

- The owner asked on 2027-01-01 to use free, open-source AI as much as possible. The laptop's 4 GB graphics card is too small for it, so the plan is a cheaper
  online service, which the owner had also asked about. The owner approved building it at once on 2027-01-02, with the Google key in Settings. Spec: `specs/059-cheaper-pictures`.

### Phase 60 – The shop's gift lists and product page

- The owner asked on 2027-01-01 for a design audit of the whole website and a redesign one page at a time, with a yes before each page. This is the
  first page. No server or database change, no new package. Spec: `specs/060-shop-product-pages`.

### Phase 61 – Book Studio's Today page

- The second page of the website redesign, chosen by the owner on 2027-01-01. No change to books, gates or the database. Spec: `specs/061-today-page`.

### Phase 62 – The three approval pages

- The third page of the website redesign, chosen by the owner on 2027-01-01. No change to books, gates, checks or the database. Spec: `specs/062-approval-pages`.

### Phase 63 – The shop admin's menu and Setup page

- The fourth page of the website redesign, chosen by the owner on 2027-01-01. Addresses, permissions and the server stay as they are. Spec: `specs/063-admin-setup`.

### Phase 64 – The shop admin's orders

- The fifth page of the website redesign, chosen by the owner on 2027-01-01. The steps an order can take, permissions and the server stay as they are. Spec: `specs/064-admin-orders`.

### Phase 65 – The shop's home page

- The sixth page of the website redesign, chosen by the owner on 2027-01-01 after seeing a sketch. Every part stays and can still be moved or hidden. Spec: `specs/065-shop-home`.

### Phase 66 – The shop's checkout

- The seventh page of the website redesign, chosen by the owner on 2027-01-01. Only the look of the page changes: prices, payment and the server stay as they were. Spec: `specs/066-shop-checkout`.

### Phase 67 – New book with picture tiles

- The eighth page of the website redesign, chosen by the owner on 2027-01-01. The same eight kinds and the same steps; only the way to choose changes. Spec: `specs/067-new-book-tiles`.

### Phase 68 – The book page

- The ninth page of the website redesign, chosen by the owner on 2027-01-02. Nothing is removed; files, costs, approvals and versions open with a tap. Spec: `specs/068-book-page`.

### Phase 69 – The library pages

- The tenth page of the website redesign, chosen by the owner on 2027-01-02: stories, characters and things. The same filters and lists. Spec: `specs/069-library-pages`.

### Phase 84 – Money and the Calendar

- The eleventh page of the website redesign, chosen by the owner on 2027-01-02. The same figures, form and schedule in a better order. Spec: `specs/084-money-calendar`.

### Phase 85 – The gift pack builder

- The twelfth and last page of the website redesign, chosen by the owner on 2027-01-02. The same steps, rules and enquiry. Spec: `specs/085-gift-pack-builder`.

### Phases 70 to 83 – Book Studio Kids, the children's phone app (first building phase approved)

- The owner asked on 2027-01-01 for an audit and a full specification of a children's app (stories, colouring, listening, games, own pictures), with no code yet.
  Everything is in [`kids-app/`](kids-app/README.md); its phases K0 to K13 are 70 to 83 here. The owner chose that signing in with Gmail is optional, for grown-ups.
- On 2027-01-01 the owner chose "Add it and start" on a decision card: the app is part V8 of the vision, and phase 72 (K2, base and sign-in) may be built.
  It is built (pull requests 146 and the one after it) and waits for a try on a real phone. Spec: `specs/072-kids-base`. Every later phase needs its own approval.
- Phase 73 (K3, books in the app) is in `specs/073-kids-library`, approved on 2027-01-01.
- Phase 74 (K4, story books) is in `specs/074-kids-stories`: places to touch, carrying on, hearts, search, two phones.
- Phase 75 (K5, listening) is in `specs/075-kids-listening`: recording voices in the studio, music, the player, the phone's own voice. AI voices wait for the owner's choice of a service (D5).
- Phase 76 (K6, colouring) is in `specs/076-kids-colouring`: maps of areas made in the studio, the canvas, saving on the phone.
- Phase 77 (K7, games) is in `specs/077-kids-games`: 14 kinds, made in the studio from pages of books in the app.
- Phase 78 (K8, my creative world) is in `specs/078-kids-world`: free drawing, gallery, badges, and the pictures of an account on all its phones.
- Phase 79 (K9, without a network) is in `specs/079-kids-offline`: books kept on the phone, room for them, trying again.
- Phase 80 (K10, ads) is in `specs/080-kids-ads`: two places, child treatment, off until the owner turns them on, Google's test ads.
- Phase 81 (K11, safety and quality) is in `specs/081-kids-check`: the report, privacy pages, drafts for the store's forms, and checks that run at every change.
- Phase 82 (K12, release) is prepared in `specs/082-kids-release`: the signed build, the store's texts and the steps in `docs/kids-app/RUNNING.md`. The upload waits for the owner's accounts.
- Where the work stopped, and what to know before going on: `docs/kids-app/HANDOVER.md`.
- The same evening the owner wrote "Do all the phase. do not wait for me": phases 73 to 82 (K3 to K12) may be built and merged one after another without a new question. Accounts, payments, the law and the first store upload stay the owner's.
