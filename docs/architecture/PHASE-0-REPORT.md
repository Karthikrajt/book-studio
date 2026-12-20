# Phase 0 report: how Book Studio works today

Written 20 December 2026 from `main` at commit `2b3459b` (after PR #13). No application code was changed.
CI and the deploy on that commit are green. The suite has 139 xUnit test cases (96 test methods); they need PostgreSQL.

Status words used below: **Done** (fully implemented), **Partial**, **Planned** (in the domain model or a disabled
option, but no working flow), **Missing**, **Improve** (works, but needs improvement).

---

## A. Repository structure

| Path | What is there |
| --- | --- |
| `BookStudio.slnx`, `Directory.Build.props` | One solution, .NET 10, nullable on, warnings as errors |
| `src/BookStudio.Core` | Entities, enums, rules, interfaces. No package references |
| `src/BookStudio.Infrastructure` | EF Core + migrations, AI clients, prompts, generator, layout (QuestPDF), imaging, publishing, settings, backup, DI (`DependencyInjection.cs`) |
| `src/BookStudio.Web` | Blazor (interactive server) pages, sign-in, file endpoint, Hangfire dashboard at `/jobs` |
| `src/BookStudio.Worker` | Hangfire server (2 workers) and the recurring jobs. The job code itself lives in `Infrastructure/Jobs/BookJobs.cs` |
| `src/bookstudio.json` | Shared settings: AI models, spending defaults, store caps, Etsy, backup |
| `tests/BookStudio.Tests` | xUnit tests with fake AI and a throw-away PostgreSQL database |
| `deploy/` | `setup-vps.sh`, `bookstudio-deploy.sh` (deploy with health check and rollback), nginx, systemd units |
| `.github/workflows/` | `ci.yml` (build, test, shellcheck), `deploy.yml` (main → VPS over SSH) |
| `docs/` | `PROJECT-NOTES.md` (decisions), `AI-AND-STORES.md`, `DEPLOY.md`, `BACKUP.md` |

Packages (Infrastructure): Npgsql EF Core, Identity EF Core, DataProtection, Hangfire (+PostgreSql), QuestPDF
(Community licence), StbImageSharp (ImageSharp was avoided because of its licence key), QRCoder. Web: Hangfire.AspNetCore, QRCoder.

**Documents that are out of date** (fix in Phase 1): `README.md` still calls Infrastructure "added in later tasks"
and the Worker "a placeholder"; `CLAUDE.md` says "Images: ImageSharp" (the code uses StbImageSharp and its own
`PngWriter`) and "a single owner account" (the code allows 2 accounts, `Auth__MaxUsers`).

## B. Architecture

```
            Phone / desktop browser
                     │ HTTPS (nginx, Let's Encrypt IP certificate)
                     ▼
 ┌─────────────── BookStudio.Web (Blazor server) ───────────────┐
 │ Pages: Today, Ideas, Gate 1/2/3, page + cover editors,        │
 │ KDP pack, Books, Calendar, Money, Settings                    │
 │ Auth: Identity + TOTP (fallback policy needs MFA)             │
 │ /files/** (owner only), /jobs (Hangfire dashboard)            │
 │ Applies EF migrations at start-up; only QUEUES jobs           │
 └───────────────┬───────────────────────────────────────────────┘
                 │ BookWorkflow / DraftEditor (Infrastructure)
                 ▼
     PostgreSQL ◄──── Hangfire queue (schema "hangfire") ────► BookStudio.Worker
     (books, versions, pages,                                   runs BookJobs:
      assets, costs, prompts,                                   PrepareIdea, Generate,
      settings, alerts, identity)                               RedoPages, DrawCoverOption,
                 ▲                                              BuildListing, PublishDue,
                 │                                              backup, summaries
                 │                                                   │
                 │            AiGateway (spending guard + Cost row) ◄┘
                 │                 │
                 │      ITextModel / IImageModel / IVisionModel (Core)
                 │        ├─ OpenAiClient (OpenAI-compatible HTTP)
                 │        └─ Fake*Model (default until a key is saved)
                 │
     IFileStore → LocalFileStore (/var/bookstudio/files): raw art, cleaned pages, cover art, PDFs, logo
     Layout: ColouringBookLayout (QuestPDF) → interior.pdf, cover.pdf, printable.pdf, cover PNGs
     Stores: EtsyClient (IStoreClient, drafts only); KDP = upload pack page
```

Dependency direction is clean: Web and Worker → Infrastructure → Core. Core has no outside dependencies.
There is no separate "application services" project; the services (`BookWorkflow`, `ColouringGenerator`,
`DraftEditor`, `ListingBuilder`, `Publisher`) live in Infrastructure. That is a reasonable fit for one owner and
should be kept (no new layer).

## C. Feature inventory

| # | Feature (from the brief) | Status | Where |
| --- | --- | --- | --- |
| 1 | Book creation | Done (colouring only) | `Books/BookWorkflow.CreateIdeaAsync`, `Pages/Ideas/NewIdea.razor` |
| 2 | Idea generation | Done | prompt `ideas.suggest`, `NewIdea.razor` |
| 3 | Concept validation (Gate 1) | Done | `GateIdea.razor`, `BookWorkflow.ApproveIdeaAsync/RedoIdeaAsync`, `CostEstimator.EstimateBookInr` |
| 4 | Outline / page plan | Done (colouring) | `ColouringGenerator.PrepareIdeaAsync`, prompt `colouring.page-list`, `ParsePageList` |
| 5 | Story and page text | Planned | `Page.Text` exists; story types are disabled options in `NewIdea.razor` |
| 6 | Visual identity (visual bible) | Partial | Only one text line: `BookVersion.Hero`, or the brand heroes from `BookDefaults.Heroes`. No style, palette or rules record |
| 7 | Character references | Planned | `Character` and `Series.Characters` tables and `AssetKind.CharacterReference` exist but nothing uses them; `IImageModel` takes no reference images |
| 8 | Page illustrations | Done (line art) | `ColouringGenerator.DrawPageAsync`, `LineArtProcessor`, prompt `colouring.line-art` |
| 9 | Front cover | Done | `PaintCoverAsync` (AI art, `colouring.cover-art`), up to 3 extra options (`DrawCoverOptionAsync`), text drawn by code in `ColouringBookLayout.Front/FullFront` |
| 10 | Back cover | Done | `ColouringBookLayout.Back/FullBack`: blurb, "This Book Helps Kids", QR code, barcode area kept clear |
| 11 | Spine | Done | `PrintSpec.SpineWidth`, spine text from 79 pages |
| 12 | Book layout | Done (colouring, 8.5 × 11 in) | `ColouringBookLayout.Interior/Cover/Printable` |
| 13 | Automated quality checks | Partial | Deterministic picture checks (`PageChecker.CheckImage`), vision check (`colouring.vision-check`), word-list text check (`ContentSafety`), repeat subjects; one automatic redraw. No duplicate-picture, character-consistency or PDF checks |
| 14 | Human review and approval | Done | Gate 2 grid, page editor (redraw with prompt, upload own drawing, lock), cover editor; `Approval`, `HumanEdit` |
| 15 | Print-ready PDF | Done (one trim size) | `ColouringBookLayout`; fonts embedded; sizes are constants in `PrintSpec` |
| 16 | Publishing metadata | Done | `ListingBuilder.BuildAsync`, prompt `listing.write`, `GateListing.razor` |
| 17 | KDP preparation | Done | `KdpPack.razor`, `CoverRules.Check` |
| 18 | Etsy preparation | Partial | `EtsyClient.CreateDraftAsync` works, but the shop is not connected (refresh token by env file only, no OAuth screen) |
| 19 | Publishing schedule | Done | `PublishScheduler.NextSlot`, `StoreRule` from config, `Publisher`, `Calendar.razor` |
| 20 | AI usage and cost | Done, Improve | `AiGateway`, `Cost`, `SpendRules`, `Money.razor`, weekly summary. Image costs are estimates; no link from cost to asset |
| 21 | Book performance (sales) | Planned | `Sale` table exists; no import |
| – | Multiple languages (Tamil) | Missing | `Language` is always "English" (`BookWorkflow.cs:30`); fonts have no Tamil glyphs |
| – | Activity / educational books | Planned | `BookType.Activity` only |
| – | Settings for everything | Done | `BookDefaults` (key `Books:Defaults`), prompts with history, AI service with encrypted key, logo |

## D. Database (EF Core, PostgreSQL)

`Infrastructure/Data/BookStudioDbContext.cs`, 7 migrations from `AddSignIn` to `AddHelpsKids`. Enums are stored as
text; decimals as (12,4); lists of checks and the AI disclosure as `jsonb`.

```
Series 1─* Character ─? Asset (ReferenceAssetId)          [Character unused today]
Series 1─* Book
Book 1─* BookVersion 1─* Page ─? Asset (ImageAssetId)
BookVersion ─? Asset (CoverArtAssetId, no FK)
Book 1─* Approval      (Gate 1..3 check constraint, VersionNumber)
Book 1─* Listing 1─* PublishJob        Listing: unique (BookId, Store, Format)
Book ·─* HumanEdit (BookId, BookVersionId, PageId; no FKs)
Book ·─* Asset (BookId, no FK)   Book ·─* Cost (BookId, no FK)   Book ·─* Sale
PlatformQuota (Store, Format, WeekStart unique)
PromptTemplate (Key, Version unique; Active flag)
Setting (Key → JSON value: Books:Defaults, Ai:Service, spending, logo, Etsy token)
Alert, Identity tables (AppUser)
```

Notes: `Asset`, `Cost` and `HumanEdit` point at books by id without foreign keys (fine, keeps history if a book is
deleted). Versions copy pages (`BookVersion.CopyAsNext`), and pages share asset rows until redrawn, so old versions
stay intact.

## E. AI integration

- Interfaces (Core `Ai/AiModels.cs`): `ITextModel.CompleteAsync`, `IImageModel.GenerateAsync`,
  `IVisionModel.ReviewAsync`, each with `EstimateCostUsd`. Requests carry the prompt key.
- Gateway: `AiGateway.TextAsync/ImageAsync/VisionAsync` checks `SpendRules.Check` (monthly, per book with the
  owner's over-budget OK) and writes a `Cost` row after each call. This is the one place for paid calls; keep it.
- Provider: `OpenAiClient` (chat completions, `images/generations`, vision through chat with an image). Chosen and
  keyed in Settings (`AiServiceStore`, key encrypted, refreshed every 30 s by `AiServiceRefresher`). Fakes are the
  default. Models today: text `gpt-6.1-terra`, image `gpt-image-2.6-flare`.
- Errors: any refusal, timeout or bad answer becomes `AiServiceException`; the book stops with the provider's reason
  and an alert. There is **no retry for short-lived errors** (rate limit 429, 5xx, timeouts).
- Prompts: 11 seeded from `Prompts/default-prompts.json` into `PromptTemplate`; `{name}` fill-ins; edit, history and
  restore in Settings; older built-in wordings upgraded at start-up (`PromptLibrary.SeedAsync`). Assets record
  `PromptKey` and `PromptVersion`. Missing: categories, system/user split, model settings per prompt, an expected
  output schema and checking answers against it, a "try this prompt" screen and side-by-side comparison.
- Reference images: not supported anywhere (no input images in `ImageRequest`; the OpenAI edits endpoint is not used).

## F. Business workflow

```
New idea ─► PrepareIdea job (page list, title, hero, blurb; optional sample drawing)
  Gate 1 ─ Approve ─► Generate job: draw every page → colour cover picture + check → checks
          │                        → auto-redraw failed pages once → layout PDFs → DraftReady
          ├ Redo (note) ─► new page list          └ Reject ─► Rejected
  Gate 2 ─ page editor / cover editor (each change = new version + HumanEdit)
          ├ Redo marked pages ─► RedoPages job ─► DraftReady
          ├ Approve ─► BuildListing job ─► ListingReady
          └ Reject
  Gate 3 ─ Approve ─► Queued ─► Publisher.ScheduleAsync (weekly caps) ─► PublishDue every 15 min
          │            KDP: upload pack, owner marks submitted / live;  Etsy: draft listing
          ├ Redo (note) ─► listing rewritten          └ Reject
```

Guards in code: `Book.MoveTo` + `BookStatusRules` (tests in `BookStatusRulesTests`), `HasPassedAllGates` before
`Queued`, spending in `AiGateway`, 3 redraws per page (`Page.CanRedo`), 3 extra covers (`CoverRules`).

## G. Technical risks

| Risk | Why it matters | Where |
| --- | --- | --- |
| No retry for short-lived AI errors | One 429 or 503 stops a whole book; the owner must restart it | `OpenAiClient.SendAsync`, `ColouringGenerator.StopAsync` |
| `[DisableConcurrentExecution]` locks the job method, not the book | Two books' `Generate` jobs wait for each other (up to 1 hour), then fail with a lock timeout and retry | `Jobs/BookJobs.cs` |
| Spending check and cost row are not one step | Two jobs running at once can both pass the guard and overshoot a limit slightly; a crash after a paid call loses its cost row | `AiGateway.GuardAsync/RecordAsync` |
| Image cost is an estimate | The provider's real image cost is never read | `OpenAiClient.GenerateAsync` |
| Jobs are queued after the save, not in it | If queuing fails, a book can sit in a status with no job | `BookWorkflow` |
| Migrations run at web start-up; rollback restores code only | A non-additive migration would break the rolled-back release | `Program.cs:104`, `deploy/bookstudio-deploy.sh` |
| Drawings and PDFs are not in the nightly backup, nor are data-protection keys | Losing the disk loses books; restoring without keys loses the saved AI key and sign-ins | `DatabaseBackup`, `docs/BACKUP.md` |
| `ColouringGenerator` (619 lines) and `ColouringBookLayout` (836 lines) hold everything for colouring books | Story books and new features will grow them further | Infrastructure |
| Print sizes are constants | Only 8.5 × 11 in white paper; the brief asks for configurable trim and paper | `PrintSpec` |
| Character consistency depends on one text sentence | Pages can draw the heroes differently | `DrawPageAsync` |
| Tamil not possible yet | No language choice, no Tamil font | `BookWorkflow`, `Layout/Fonts` |
| Logs only go to journald; no error tracking | Failures are found only through alerts or the `/jobs` page | Web, Worker |

## H. Improvement recommendations

1. Keep the architecture. Extend `AiGateway`, `PromptLibrary`, `PromptTemplate`, `Asset`, `Character`,
   `BookVersion` and `ColouringBookLayout` instead of adding parallel services.
2. Make AI calls resilient first (Phase 1): retry short-lived errors, lock per book, reserve the cost before a call.
3. Give prompts structure (Phase 2): category, system and user parts, model settings, output schema and a validator.
   This is what the visual bible and characters need.
4. Store the visual bible and characters as versioned, approvable data (Phases 3–4), reusing `Character` and
   `AssetKind.CharacterReference`.
5. Add reference images to `ImageRequest` as an optional field, so providers that can't use them still work.
6. Move print sizes into configuration and add a Tamil font (OFL) before Tamil books (Phases 6–7).
7. Do UI work inside each phase, using the existing storybook design, instead of one big redesign at the end.

## I. Proposed roadmap

See [`docs/IMPLEMENTATION-ROADMAP.md`](../IMPLEMENTATION-ROADMAP.md) for phase status, order, complexity and
dependencies. Each phase is a Spec Kit folder under `specs/`; the first one is
[`specs/001-architecture-foundation`](../../specs/001-architecture-foundation/spec.md).

---

## Summary for the owner

1. **Working now:** the whole colouring-book path from idea to KDP pack: idea suggestions, page list, three gates,
   line-art drawing with clean-up, checks, page and cover editors, brand covers with code-drawn text and QR code,
   print PDFs, listings, weekly-cap scheduling, spending guards, AI settings with an encrypted key, sign-in with
   an authenticator code, nightly database backup, deploy with rollback.
2. **Partial:** visual identity (one hero sentence), quality checks (no consistency or PDF checks), Etsy (not
   connected), cost tracking (image costs estimated, no per-asset link).
3. **Needs improvement:** AI error retries, per-book job locking, cost reservation, structured prompts, configurable
   print sizes, file backups, out-of-date docs.
4. **Should not change:** the four projects, `BookStatusRules` and the three gates, `AiGateway` as the only paid-call
   path, the three AI interfaces, `IFileStore`, `PromptTemplate` versioning, `BookDefaults` in Settings, the
   storybook UI design, code-drawn cover text, the deploy and rollback scripts.
5. **Main risks:** see section G.
6. **Order:** 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8 → 9, with 10 and 12 items pulled forward where cheap, and 11 spread
   across phases. Details in the roadmap.
7. **Complexity:** in the roadmap table.
8. **Files likely in Phase 1:** listed in `specs/001-architecture-foundation/plan.md`.
9. **Dependencies:** in the roadmap.
10. **Start with:** Phase 1, "AI calls that don't stop a book for a passing error".
