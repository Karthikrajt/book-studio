# Implementation Plan: Page illustration engine (Phase 5)

**Feature folder**: `specs/005-page-engine` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Status**: Approved 2026-12-20 ("finish all the remaining phases"), built.

## Summary

Most of the page engine already exists, so this phase adds what Gate 2 is missing:

- **Earlier drawings** of a page, with a side-by-side view and "Use this drawing". This is free.
- **Select mode** on the Gate 2 grid, to redraw or lock many pages at once, with the cost shown first.
- **A progress bar** while a book is drawn.
- **A redraw counter** that says which redraws were automatic.

There is one additive migration (a nullable `Assets.Origin` column). No new table, service, interface or package.

## Technical Context

**Language/Version**: C# on .NET 10 (nullable, warnings as errors)
**Primary Dependencies**: ASP.NET Core Blazor, EF Core + Npgsql (already used)
**Storage**: PostgreSQL; one additive migration (`Assets.Origin`, nullable `varchar(20)`)
**Testing**: xUnit with fakes and a throw-away PostgreSQL (`TEST_DATABASE`)
**Constraints**: the owner reviews on a phone; merging to `main` deploys; no paid calls in tests; the previous release
must still run against the migrated database

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Drawing pages | `ColouringGenerator.DrawPageAsync`, `RedoPagesAsync`, `GenerateAsync` | set `Asset.Origin` (first, automatic, owner); no other change |
| Page history | older `BookVersion.Pages` with the same number, and `Assets` of the book | `DraftEditor.PageHistoryAsync` reads them; no new table |
| Bringing one back | `DraftEditor.NextVersion`, `Edit`, `LayoutAsync` (as `ReplaceDrawingAsync` does) | `DraftEditor.UseEarlierDrawingAsync` |
| Group redraw | `Page.RedoRequested`/`RedoNote`, `BookWorkflow.RedoDraftAsync`, job `RedoPages` | `DraftEditor.RedrawPagesAsync` marks many, then the same job |
| Group lock | `Page.Locked` (page editor checkbox) | `DraftEditor.LockPagesAsync` |
| Cost first | `CostEstimator`, `CharacterReferences.CountAsync` | `CostEstimator.EstimateRedrawInr(pages, references)` |
| Progress | `Book.Status`, `StatusNote`, current version's pages | `Core/Books/DrawingProgress` (pure function), shown by a small `ProgressBar.razor` |
| Redraw counter | `Page.RedoCount` | label from the drawings' `Origin` |
| Screens | `GateDraft.razor`, `PageEditor.razor`, `BookDetail.razor` | select mode and confirm sheet; earlier-drawings strip and compare; progress bar |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Extends `DraftEditor`, `CostEstimator` and the Gate 2 screens; the redraw job is reused |
| II. Three gates | No status rule changes; every page change stays at Gate 2 (`DraftReady`) |
| III. Spending | Bringing back a drawing is free; group redraws go through the same job and guards, with an estimate first; the 3-redraw cap is unchanged |
| IV. Prompts are data | No prompt changes |
| V. Content | Group notes pass the same safety check as a single page note |
| VI. Configuration | Nothing new to configure |
| VII. Secrets | Not touched |

## Files

**Modified**

- `src/BookStudio.Core/Books/Asset.cs` (`Origin`)
- `src/BookStudio.Infrastructure/Data/BookStudioDbContext.cs` (+ migration `AddAssetOrigin`)
- `src/BookStudio.Infrastructure/Colouring/ColouringGenerator.cs` (set `Origin`)
- `src/BookStudio.Infrastructure/Books/DraftEditor.cs`
- `src/BookStudio.Infrastructure/Ai/CostEstimator.cs`
- `src/BookStudio.Web/Components/Pages/Books/GateDraft.razor`, `PageEditor.razor`, `BookDetail.razor`,
  `wwwroot/app.css`
- `docs/IMPLEMENTATION-ROADMAP.md`, `docs/PROJECT-NOTES.md`

**Created**

- `src/BookStudio.Core/Books/DrawingProgress.cs`
- `src/BookStudio.Web/Components/Shared/ProgressBar.razor`, `EarlierDrawings.razor`
- Tests: `tests/BookStudio.Tests/Books/PageHistoryTests.cs`, `GroupRedrawTests.cs`, `DrawingProgressTests.cs`

**Deleted**: none.

## Database, API and UI changes

- **Database**: `Assets.Origin`, nullable, set on new drawings only. Old drawings are labelled from what they already
  record (model "owner upload" means an upload; otherwise "drawing"). The previous release ignores the column.
- **API**: none.
- **UI**:
  - Page editor: an "Earlier drawings" strip; tapping one shows it next to the current drawing with **Use this
    drawing**; the counter names automatic redraws.
  - Gate 2 grid: a **Select** button; in select mode, tiles show a tick box, and a bottom sheet offers "Tick flagged",
    "Tick all unlocked", **Lock** and **Redraw…** (a note and the cost, then **Redraw N pages**).
  - Book page and Gate 2: a progress bar while drawing.

## Parts (one pull request each)

1. **Earlier drawings** (US1): `Origin`, migration, `PageHistoryAsync`, `UseEarlierDrawingAsync`, page editor strip.
2. **Select mode** (US2): `RedrawPagesAsync`, `LockPagesAsync`, `EstimateRedrawInr`, Gate 2 select mode and confirm.
3. **Progress and counter** (US3), then the docs.

## Backward-compatibility risks

| Risk | Mitigation |
| --- | --- |
| A restored drawing skips its checks | It takes the check results it had on its old page; the deterministic checks run again |
| Old drawings have no `Origin` | They are labelled from their model and prompt; nothing is backfilled |
| A group redraw passes the book limit | The same job and spending guards; the estimate is shown first |
| Select mode makes taps on tiles do something else | Only after pressing **Select**, with a clear "Done" to leave it |

## Complexity Tracking

None. There are no exceptions to the constitution.
