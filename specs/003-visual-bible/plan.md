# Implementation Plan: Visual bible (Phase 3)

**Feature folder**: `specs/003-visual-bible` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Status**: Approved 2026-12-20.

## Summary

The bible is stored as one nullable JSON column on the existing `BookVersion`. That is the smallest schema change, and
it makes the bible versioned like everything else in a book. It is made by one new built-in prompt through
`AiGateway.PromptJsonAsync` (Phase 2: checked answer, one retry, a clear stop). It is sent to the picture prompts by a
`{{VisualBible}}` fill-in, and shown, edited or redone on the existing Gate 1 page. There is one small Core record to
read and write the JSON. There is no new table, service, interface or package.

## Technical Context

**Language/Version**: C# on .NET 10 (nullable, warnings as errors)
**Primary Dependencies**: ASP.NET Core Blazor, EF Core + Npgsql, System.Text.Json (already used)
**Storage**: PostgreSQL; one additive migration (`BookVersions.VisualBibleJson`, nullable text)
**Testing**: xUnit with fakes and a throw-away PostgreSQL (`TEST_DATABASE`)
**Constraints**: the owner reviews on a phone; a merge to `main` deploys; no paid calls in tests; the previous release
must still run against the migrated database

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Storage and versions | `BookVersion` and `CopyAsNext` | nullable `VisualBibleJson`, copied to the next version |
| Shape | `System.Text.Json` | `Core/Books/VisualBible.cs`: a record, `Parse`/`ToJson`, `PromptText(bool forCover)` |
| Making it | `AiGateway.PromptJsonAsync`, `PromptLibrary`, `default-prompts.json` | new seed prompt `book.visual-bible` (Planning, JSON, schema, samples, `{{Language}}`-free) |
| When it is made | `ColouringGenerator.PrepareIdeaAsync` | after the page list is saved and before the optional sample page, so the sample already uses it; a series book copies the last approved bible instead |
| Characters | `BookVersion.Hero`, `BookDefaults.Heroes` | brand heroes overwrite the bible's characters word for word; `Hero` is unchanged |
| Using it | `DrawPageAsync`, `PaintCoverAsync`, `colouring.line-art`, `colouring.cover-art` | `["VisualBible"]` value; prompts gain `{{VisualBible}}` (old wordings under `replaces`) |
| Safety | `ContentSafety` word list (as used on the page list) | run over the bible text; problems become a Gate 1 check line |
| Gate 1 | `GateIdea.razor`, `BookWorkflow.RedoIdeaAsync`, `ApproveIdeaAsync` | "Look of the book" card; `BookWorkflow.SaveVisualBibleAsync` (new version + `HumanEdit`); `RedoVisualBibleAsync` (job: bible only); the approval's existing `VersionNumber` names the version holding the bible |
| Jobs | `BookJobs` and `BookJobLock` (Phase 1) | `RedoVisualBible(bookId, note)` under the book's lock |
| Estimate | `CostEstimator.EstimateBookInr` | add one `book.visual-bible` text call |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Extends `BookVersion`, `ColouringGenerator`, `BookWorkflow`, the Gate 1 page and the prompt seeds; one small Core record; no table, service, interface or package |
| II. Three gates | No status rule changes; the bible is approved with Gate 1; a redo or edit is only allowed while the book is at `Idea` |
| III. Spending | One guarded text call per book, stated in the spec; redo goes through `AiGateway`; the estimate includes it |
| IV. Prompts are data, answers validated | New prompt row with a schema; checked before use; assets keep recording their prompt version |
| V. Content | The bible text is checked with the existing word list; "things to avoid" always includes the children's-content rules |
| VI. Configuration | Brand heroes still come from Settings |
| VII. Secrets | Not touched |

## Files

**Modified**

- `src/BookStudio.Core/Books/BookVersion.cs` – `VisualBibleJson`, copied in `CopyAsNext`
- `src/BookStudio.Infrastructure/Data/BookStudioDbContext.cs` – column (text, nullable)
- `src/BookStudio.Infrastructure/Prompts/default-prompts.json` – `book.visual-bible`; `{{VisualBible}}` in
  `colouring.line-art` and `colouring.cover-art` (old wordings under `replaces`)
- `src/BookStudio.Infrastructure/Prompts/PromptLibrary.cs` – name and description for the new prompt
- `src/BookStudio.Infrastructure/Colouring/ColouringGenerator.cs` – make or copy the bible; pass it to page and
  cover prompts
- `src/BookStudio.Infrastructure/Books/BookWorkflow.cs` – save an edited bible, ask for a new one, approval note
- `src/BookStudio.Infrastructure/Jobs/BookJobs.cs` – `RedoVisualBible`
- `src/BookStudio.Infrastructure/Ai/CostEstimator.cs` – one more text call
- `src/BookStudio.Web/Components/Pages/Books/GateIdea.razor` – "Look of the book" card (view, edit, redo)
- `src/BookStudio.Web/wwwroot/app.css` – palette swatches
- `docs/IMPLEMENTATION-ROADMAP.md`, `docs/AI-AND-STORES.md` – phase record

**Created**

- `src/BookStudio.Core/Books/VisualBible.cs`
- `src/BookStudio.Infrastructure/Data/Migrations/<timestamp>_AddVisualBible.cs` (+ designer, snapshot)
- `src/BookStudio.Web/Components/Shared/VisualBibleCard.razor` – keeps `GateIdea.razor` readable
- Tests: `tests/BookStudio.Tests/Books/VisualBibleTests.cs` (shape, prompt text, brand heroes, series copy, edit makes
  a version, redo, the limit stops a redo, old books unchanged)

**Deleted**: none.

## Database, API and UI changes

- **Database**: one additive migration, adding the nullable `VisualBibleJson` column to `BookVersions`. No data is
  rewritten. The previous release ignores the column, so a rollback is safe.
- **API**: none.
- **UI**: Gate 1 gets a "Look of the book" card under the main character. It shows the style, palette swatches with
  names, characters, rules and things to avoid, plus **Edit** and **New look (with a note)**. It is one column on
  the phone and sits beside the idea card on desktop. Settings → AI prompts lists the new prompt under Planning.

## Backward-compatibility risks

| Risk | Mitigation |
| --- | --- |
| Longer picture prompts change today's drawings | Only about 80 words; reaches only built-in wording; the owner can compare and go back in Settings; old books render without it (tested) |
| A bad bible stops a new book | Phase 2 retry; the stop note says what was wrong; the owner can redo the idea as today |
| Series copy picks a rejected book's bible | Copy only from books whose Gate 1 approval exists |
| Bible edited while drawings run | Edit and redo are allowed only while the book is at `Idea`; the job takes the book's lock |

## Complexity Tracking

None. There are no exceptions to the constitution.
