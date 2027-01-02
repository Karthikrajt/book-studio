# Book Studio

Book Studio is a private web app that turns a one-line idea into a sale-ready children's book. It makes colouring books first, then picture story books and story collections. A human (the owner) approves every book at three gates before anything is published. One person uses it, mostly from a phone.

## What the app does

1. **Idea** – the owner types an idea or picks an AI suggestion (type, theme, age range, series, page count).
2. **Gate 1: idea approval** – the owner sees a sample page, the page list and the estimated AI cost, then chooses Approve, Redo (with a note) or Reject.
3. **Generation** – overnight jobs write the text, make the images, run the quality checks and lay out the files.
4. **Gate 2: draft review** – the owner goes through the book page by page. They can redo one page with a note, edit text or lock a page. Flagged pages are highlighted.
5. **Gate 3: listing approval** – cover, description, 7 keywords, categories, prices per store, AI-disclosure answers and the publish slot.
6. **Publishing** – KDP has no API: the app builds a "KDP upload pack" (copy-ready fields plus files) and the owner pastes it into KDP. Etsy listings are made through the Etsy Open API v3 and Gumroad products through the Gumroad API v2 (only when Gumroad is connected): as drafts, or live in their slot when the owner turned on automatic release for that store and approved that at Gate 3.
7. **Tracking** – sales, AI cost per book, the publishing calendar and the spending guards.

## Tech stack

- .NET 10 (LTS), C#, nullable enabled, warnings as errors.
- **Web**: ASP.NET Core with Blazor (interactive server). Mobile-first, plus a desktop layout with a side menu.
- **Worker**: a .NET worker service running Hangfire, with Hangfire's storage in PostgreSQL.
- **Database**: PostgreSQL with EF Core (Npgsql). Migrations live in Infrastructure.
- **Files**: the local disk on the VPS under `/var/bookstudio/files`, behind an `IFileStore` interface.
- **PDF**: QuestPDF. **Images**: StbImageSharp to read images plus the app's own PNG writer and line-art clean-up (ImageSharp's current versions need a paid licence key). **EPUB**: a small EPUB writer or Pandoc. Check each library's licence before adding it.
- **Auth**: ASP.NET Core Identity with at most two accounts (the owner first, who is the admin; `Auth__MaxUsers`) and a required TOTP authenticator code. There is no public sign-up.
- **Hosting**: one Square Brothers VPS (Ubuntu 24.04, India) running Nginx as a reverse proxy, HTTPS from Let's Encrypt, and two systemd services (web and worker). The domain is `dhiruvs.in`:
  the gift shop is at `https://dhiruvs.in` and Book Studio at `https://dhiruvs.in/studio` (`SiteAddress`, `specs/039-shop-address`).
  `https://<server IP>` keeps working beside it.
- **CI/CD**: GitHub Actions builds and tests every pull request, and a merge to `main` deploys over SSH.

## Solution layout

```
src/BookStudio.Core            domain entities, enums, interfaces, rules (no outside dependencies)
src/BookStudio.Infrastructure  EF Core, AI clients, file store, PDF/EPUB/image code, store clients
src/BookStudio.Web             Blazor UI, API endpoints, auth
src/BookStudio.Worker          Hangfire jobs: generate, check, layout, publish, import sales, backup
tests/BookStudio.Tests         xUnit tests; uses fakes, never real AI or store calls
data/character-library          3,500+ classic characters: source lines, build script and the files it makes
data/story-library              1,446 old and true stories, most of them free to retell: source lines, build script and stories.json
data/thing-library              1,300 real things to draw or put in a story: animals, plants, places, countries, flags, great people of the past
ecommerce/                     the owner's online shop: customers' pages and the admin portal (React), served at the main address and /admin.
                               Its server side is in the Shop folders of Core, Infrastructure and Web (docs/ecommerce)
mobile/                         the children's phone app (Flutter, Android first): its own checks and build in mobile.yml
deploy/                        VPS setup script, systemd units, nginx config
.github/workflows/             ci.yml (PR build and test), deploy.yml (main → VPS)
```

## Domain model

- **Book**: Id, Type (Colouring, HowToDraw, Activity, ColourByExample, PictureStory, StoryCollection, Comic), Title, Subtitle, SeriesId, SeriesNumber, AgeRange, Language, PenName, Status, CreatedAt.
- **Book status** moves only along these paths, enforced by `BookStatusRules` in Core and covered by tests:
  - Main path: `Idea → IdeaApproved → Generating → DraftReady → DraftApproved → ListingReady → ListingApproved → Queued → Publishing → InStoreReview → Live → Retired`.
  - Loops: `Generating → ChecksFailed → Generating` when automatic checks fail; `DraftReady → Generating` when the owner asks for redos.
  - Update (`specs/088-update-books`): the owner can open an approved book (`ListingReady` up to `Live`) again. It goes back to `DraftReady`,
    remembers where it was (`Book.UpdatingFrom`) and passes Gates 2 and 3 once more. Meanwhile the shop and the kids' app keep the approved version.
  - Rejection: the owner can reject at `Idea`, `DraftReady` or `ListingReady`, and a store can reject at `InStoreReview`. Each of these moves the book to `Rejected`, which can only move on to `Retired`.
  - Nothing reaches `Queued` without passing all three approvals.
- **Deleted books** (`Book.ArchivedAt`, `specs/089-book-archive`): deleting moves a book to the archive (Books > Archive), never out of the database. It keeps its
  status; until the owner brings it back it can't move, work, spend or publish. A new list of books must leave out the ones with `ArchivedAt`.
- **BookVersion**: every regeneration or edit creates a new version. Old versions are never overwritten.
  A story's version also keeps its outline and AI rewrite counts (`StoryPlanJson`) and its review (`StoryReviewJson`).
  A history story also keeps its real people and facts, with their sources and the owner's ticks (`StoryPart.HistoryJson`).
  `LookRevision` says which look its files have: raise `BookLook.Current` with every layout change that finished books should get too.
- **Page**: number, text, image asset, a Locked flag and check results.
- **Colouring with example** (ColourByExample): one AI colour picture per page, printed small at the top; the large drawing to
  colour is traced from its black outlines and the colour guide is read from its colours, both by the app (`ColourTrace`,
  `ColourGuide`).
- **Learning book** (an Activity book with `StoryKind` `Learning:letters,numbers,words`, rules in `LearningRules`): trace A–Z, 1–20 and first words. The app
  draws every letter, number and word; the AI only draws the small pictures, 12 on a sheet, and the cover. English only, printed on both sides, 110 pages at most.
- **Books for adults** (`GrownUps`; the owner's decision of 2026-12-28): a book with the age range Adults that isn't a story or comic has
  a grown-up style and words, and only its own characters, never Dishu and Ruva, on its pages and cover. The logo stays.
- **Sky Kite Squad** (`Book.KiteSquad`, rules in `KiteSquad`): the brand's own anime-style team, for colouring books, colouring
  with example and comics. It stars without Dishu and Ruva; its names and looks are the owner's characters in that series.
- **Anime style** (`Book.AnimeStyle`, rules in `AnimeStyle`): the owner's tick for a colouring book, colouring with example or comic about an old
  tale from the libraries. Only the tale's own characters star, without Dishu and Ruva. Not for adults.
- **Dishu and Ruva's friends** (`Book.FriendsLook`, rules in `Friends`): Prithvik, Prithviksha and a little boy, who join a book
  when the owner ticks it. They are drawn from the owner's own pictures, which any character can use instead of AI ones.
- **Characters of old tales** (`Book.LibraryCharacterIds`, rules in `LibraryStars`): up to four ready characters of the character
  library, chosen by the owner, who star in a picture story book or comic; up to 30 in a colouring or how to draw book, one on
  each page (or one character on every page).
- **Stories of the story library** (`Book.LibraryStoryIds`, rules in `StoryLibrary`): one old story for a picture story, comic or colouring book,
  or up to 15 for a story collection, only those marked free to use. True stories go into history books only.
- **Gods** (`Gods`, `specs/087-god-library`): the page Ideas > Gods groups the gods of the character library with their stories. A colouring book about
  one god may take up to 15 stories, when that god is in all of them. In how to draw books every step shows
  the whole figure, and children's books draw them child-like (the owner's decision of 2027-01-02). Never with weapons.
- **Things of the thing library** (`Book.LibraryThingIds`, rules in `ThingRules`): animals, plants, places, countries and more. Up to 5 get a part
  in a picture story or comic; up to 30, together with characters, get their own pages in a colouring or how to draw book. A flag page
  is made by the app from fixed artwork (`FlagPicture`), never by the AI. Flags and real people go into colouring books only.
- **Printable PDF** (`specs/086-printable-look`): every book's is laid out like the owner's tiger sample: a welcome page, a certificate and a goodbye page, and black only inside (stories and comics in colour). A book's own
  words for them are in `BookVersion.PrintableWordsJson`; the sources of facts are only ever typed by the owner, never by the AI.
- **Asset**: kind (illustration, line art, cover, spine), file path, prompt, model, seed, size, DPI.
- **Character**: reference image and description, reused across a series.
- **Approval**: gate (1, 2 or 3), decision, note, who and when.
- **HumanEdit**: before, after and seconds spent. This is evidence of human creative input.
- **Listing**: per store: price, currency, description, keywords, categories, AI-disclosure answers.
- **PublishJob** and **PlatformQuota**: the scheduled slot, the status, and the weekly cap used.
- **BookProposal**: a book the income planner or the daily topic search suggests (Waiting, Made or Skipped). It is not a book until the owner chooses it.
- **TrendRun**: one daily topic search: the day, what came of it and its cost.
- **PictureOrder**: one page picture ordered at half price, drawn within a day (`Book.HalfPricePictures`, the owner's choice at Gate 1).
- **Online shop**: products, stock, orders, payments, parcels and its own accounts, in the database schema `shop` (`ShopDbContext`,
  `docs/ecommerce/ECOMMERCE_DATABASE_DESIGN.md`). It only reads Book Studio's tables, and only takes books past all three gates.
- **Kids' app** (`docs/kids-app`, `specs/072-kids-base`): a children's phone app, in the making. Its server side is in the Kids folders of Core,
  Infrastructure and Web, its tables in the schema `kids` (`KidsDbContext`), its API under `/api/mobile/v1` (no cookies; the list is page E, and a test
  checks it). Nobody needs an account, and it only ever serves books past all three gates, as a fixed copy (`Release`) that the owner published on the page Kids app.
- **Who draws** (`Book.DrawingService`, `DrawingServices`): empty for the AI service in Settings (OpenAI), or Google (Nano Banana). The owner's
  choice until Gate 1; one book has one drawing service, and the app never changes it by itself. Words and checks stay with OpenAI.
- **Alert** (Today) and the shop's **AdminNotice**: news for the owner. The worker also sends each one to the phones and computers that
  asked for it (**PushDevice**, `specs/049-notifications`), so new news only needs a new alert or notice.
- **Sale** and **Cost**: imported sales, plus the AI cost of every call, linked to its book.

## Hard rules (never break these)

1. **Nothing is published without the owner's approval at all three gates.** No code path may skip a gate.
2. **Spending guards** are checked before every paid AI call:
   - Monthly AI limit (default ₹9,500): paid generation stops at the limit and alerts the owner.
   - Limit per book (default ₹150 for colouring, ₹300 for story books and for colouring books with a coloured example): above it, the book waits for the owner's OK.
   - At most 3 redos per page, and at most 3 AI rewrites of a page's words.
   - Every paid call writes a **Cost** row before the result is used.
3. **Store rules are configuration, not code.** For example, the KDP cap of 2 new titles per format per week resets Sunday 00:00 UTC. The scheduler must never exceed a cap.
4. **AI disclosure** answers are stored for each book and format, and are always included in the listing and the KDP pack.
5. **Children's content safety**: no violence, scary or romantic content; no known characters, brands, logos or real people. Text and images are checked before Gate 2. A story that fails its safety check can't be approved, whatever its score.
   One exception (the owner's decision of 2026-12-25): a **history book** (a story collection of the kind History) may tell of real people
   who died more than 60 years ago, when the owner approved each name and ticked the facts at Gate 1. They are never on the cover, and
   names in the Emblems and Names Act (Gandhi, Nehru, Shivaji) are never used. A story is held until its words match the ticked facts or the owner confirms them.
   A second exception (the owner's decision of 2026-12-26): a story book, comic or (from 2026-12-28) colouring (also with example) or how to draw book may star **characters of old tales** from the character
   library (`data/character-library`), only those marked ready to use. Folk-tale heroes who were real people (Birbal, Tenali Raman) are allowed.
   The other figures of the same tale, such as Ganesha's parents and brother, may be in it beside them (2027-01-02).
   Every drawing is a new design, never a copy of a film's or studio's look.
   A third exception (the owner's wish of 2026-12-28): a **colouring book** (also with example) may show **great people of the past** from the thing
   library (`data/thing-library`), only those who died more than 60 years ago. Never on the cover, never in stories or how to draw books. The Indian
   flag, Gandhi, Nehru and Shivaji stay out (Emblems and Names Act).
6. **Secrets** (API keys, connection strings) come from environment variables or GitHub secrets. The exceptions are the AI service key, the Google AI Studio key and the stores' keys and tokens (Etsy, Gumroad), which the owner may also enter in Settings, and the online shop's connections (Razorpay, Google, couriers, email), entered in its admin portal: they are stored encrypted with ASP.NET Core data protection and never shown again. Never commit secrets, never log them.
7. **AI behind interfaces**: `ITextModel`, `IImageModel` and `IVisionModel` in Core, with real implementations in Infrastructure and fakes in tests. Tests never call real AI services or stores.
8. **Prompts are versioned data** stored in the database, not string literals scattered in code. Each Asset records the prompt version that made it.

## UI design

The approved designs are mobile (390 px wide) and desktop (sidebar layout, 1280 px and wider).

- **Design system** (full reference in `docs/DESIGN-SYSTEM.md`; the look is `specs/046-studio-look`): tokens at the top of
  `wwwroot/app.css`, shared components in `Components/Shared` (`Icon`, `PageHeader`, `EmptyState`, `Skeleton`,
  `ConfirmButton`, `Notice`). Use them instead of new one-off styles.
- **Same style as the shop's admin portal, other colours** (the owner's wish of 2026-12-28), so the two are never mixed up. The studio is plum,
  lavender, violet and mint; the shop is navy, sky, blue and yellow. Never give one the other's main colours.
- **Colours**: background `#F1EBFB`, surface `#FFFFFF`, sidebar `#34185F`, text `#2A1650`, muted text `#5B4B7C`, primary `#6B3CC4` (hover
  `#51299C`), chosen menu entry mint `#86E0C8`. Each part has its own colour (`data-area`): Today mint, Ideas orange, Books violet, Calendar pink,
  Money green, Settings blue.
- **Logo**: the Dhi-Ruv's Adventure logo, never redrawn: wide logo in the menus and on the sign-in screens, app icon in the browser tab and the
  tablet's rail (`wwwroot/brand`), full emblem on books (`Branding`).
- **Status colours** (background / text): In review `#FFECB8 / #6B4300`, Listing `#E3D6FA / #51299C`, Live `#DFF3E4 / #1A5C31`, Making `#DCEBFA / #184F8C`, Rejected `#FDE3DF / #9A261B`.
- **Fonts**: Fredoka for titles, buttons, labels and menus, Nunito for text, on screens as in the printed books (embedded there, SIL OFL).
- **Shape**: flat white cards with a 20 px radius; buttons like toy blocks (16 px radius, a 4 px edge below); buttons and inputs at least 46 px
  high (48 px on touch screens); primary actions sit at the bottom of the phone screen. Books are shown by their covers wherever possible.
- **States**: never a blank screen: `Skeleton` while loading, `EmptyState` with a next action, busy buttons (`aria-busy`), `ConfirmButton` before anything destructive.
- **Phone navigation** (under 768 px): a top bar with the logo, the word "Studio", Calendar and Settings, and a full-width bottom bar with
  Today, Ideas, a "New book" button, Books and Money. The pages of Ideas are buttons at the top.
- **Tablet navigation** (768–1023 px): a plum rail of tiles with every section, and a top bar with the logo and the AI-spend pill.
- **Desktop navigation** (1024 px and up): a plum left sidebar with a "New book" button, a coloured tile for each section (the pages of Ideas
  under it), and the AI-spend meter.
- **Two apps** (`specs/047-install-as-apps`): Book Studio (purple icon) and the shop's admin (blue icon) can each be installed on a phone or
  computer. Their app files are `wwwroot/app.webmanifest` and `ecommerce/web/public/admin/app.webmanifest`. The shop itself is not an app.
- **Screens**:
  - Sign in (with TOTP)
  - Today
  - New idea
  - Income planner (books to make next)
  - Daily ideas (books from rising topics)
  - Story library (old and true stories, search and filters, several ticked for one collection) and the page of one story
  - Gods (by group, search, several ticked for one colouring book) and the page of one god with its stories
  - Character library (characters of old tales, search and filters) and the page of one character
  - Things (animals, plants, places, countries, flags and more, search and filters, several ticked for one book) and the page of one thing
  - Gate 1 idea
  - Gate 2 draft review (colouring): a grid of the cover and every page
  - Gate 2 page editor: redraw one page with the owner's prompt, upload their own drawing, lock it
  - Gate 2 cover editor: title, subtitle, back text, colour, cover picture
  - Gate 2 story page
  - Gate 3 listing
  - KDP upload pack
  - Books list
  - Kids app (under Books): finished books and their state in the kids' app; the page of one book: look at every page, publish, take out; places to touch on a page; voices and music; games and the form of one game; the app's settings
  - Book detail
  - Publishing calendar
  - Money
  - Settings: a tile for each part, one part open at a time (including the company logo that goes on every cover)
- **Accessibility**: real `<button>`, `<a>`, `<label>` and `<input>` elements; text contrast at least 4.5:1; `aria-label` on every icon-only button.

## How to work in this repo

- Keep each change small enough to review on a phone: one task, one pull request.
- Before opening a pull request, run `dotnet build` and `dotnet test`. Both must pass.
- Add or update tests for every rule and status transition you touch.
- Write a pull request description in plain words: what changed, how to test it on the phone, and anything left open.
- Don't add a new package, service or paid API without saying why in the pull request.
- If something in this file is unclear or conflicts with the task, ask in the pull request instead of guessing.
- This file and the constitution win over any Claude plugin or skill, such as Ponytail. "Write less code" advice never
  removes a test, a check, an approval gate or anything else these rules ask for.

## Spec Kit process (from December 2026)

- The rules for all new work are in `.specify/memory/constitution.md`. This file must agree with it.
- Work follows `docs/IMPLEMENTATION-ROADMAP.md` one phase at a time (two side by side when the owner approved both,
  see `docs/NEW-BOOK-TYPES.md`). Each phase has `specs/NNN-name/spec.md`,
  `plan.md` and `tasks.md` (Spec Kit; the `/speckit-*` skills are in `.claude/skills/`).
- Never start a phase, or the next phase, without the owner's explicit approval in the project thread.
- The owner's vision is in `docs/VISION.md`. Run the `vision-check` skill before planning a phase and before opening a
  pull request, and put its verdict in the spec or the pull request. When it says OFF COURSE, stop and ask the owner.
- After a phase, update the roadmap and the docs under `docs/`.
