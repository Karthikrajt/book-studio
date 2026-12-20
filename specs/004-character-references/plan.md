# Implementation Plan: Character references (Phase 4)

**Feature folder**: `specs/004-character-references` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Status**: Approved 2026-12-20.

## Summary

Bring the unused `Character` table and `AssetKind.CharacterReference` to life:

- **Characters** gain versions, a lock and a brand flag.
- **Reference pictures** are ordinary `Asset` rows tied to a character and a view.
- **Making them**: one new image prompt makes the four views through `AiGateway`.
- **Sending them**: `ImageRequest` gains optional reference pictures, which `OpenAiClient` sends to the provider's
  edit endpoint.
- **Using them**: the colouring generator adds the locked characters' pictures to page and cover drawings.
- **Settings** gets a Characters section.

There is one additive migration, and no new table, service, interface or package.

## Technical Context

**Language/Version**: C# on .NET 10 (nullable, warnings as errors)
**Primary Dependencies**: ASP.NET Core Blazor, EF Core + Npgsql, System.Text.Json (already used)
**Storage**: PostgreSQL; one additive migration (columns on `Characters` and `Assets`); pictures in the file store
under `characters/{lineage}/v{n}/{view}.png`
**Testing**: xUnit with fakes and a throw-away PostgreSQL (`TEST_DATABASE`)
**Constraints**: the owner reviews on a phone; merging to `main` deploys; no paid calls in tests; the previous release
must still run against the migrated database

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Character record | `Core/Books/Character` (table exists, unused) | `LineageId`, `Version`, `State`, `IsBrand`, `CreatedAt`, `ApprovedAt`, `ApprovedBy`; `ReferenceAssetId` stays (front view) |
| Series link | `Series.Characters` (FK exists) | unchanged; brand characters have no series |
| Reference pictures | `Asset` with `AssetKind.CharacterReference` | nullable `CharacterId`, `View`, `RedoCount`; page and cover assets get nullable `ReferenceCharacterIds` |
| Making pictures | `AiGateway.ImageAsync`, `PromptLibrary`, `default-prompts.json` | new image prompt `character.sheet` (category Drawing) |
| Checking pictures | the vision check pattern of `colouring.cover-check` | new vision prompt `character.sheet-check` (matches the words, safe, no text or logos); the result is kept on the picture |
| Spending | `AiGateway` guards, `SpendLimits.RedosPerPage` (0–3) | the same redo limit per view; costs have no book |
| Reference input | `Core/Ai/ImageRequest` | optional `IReadOnlyList<byte[]>? References` (default null) |
| Provider | `OpenAiClient.GenerateAsync` | with references, POST `images/edits` (JSON, `images: [{image_url: data URL}]`); otherwise unchanged |
| Estimates | `OpenAiClient.EstimateCostUsd`, `AiOptions` | `ImageReferenceUsd` per input picture (config) |
| Using them | `ColouringGenerator.DrawPageAsync`, `PaintCoverAsync` | add the locked characters' full-body view (the owner's choice; front too when Settings asks for 2; at most 4), a "who is who" line, and record their ids |
| Book's characters | `BookDefaults.Heroes` (brand books), `Book.SeriesId` | brand books use locked brand characters; a series book also uses its series' locked characters; the versions are fixed on the book's first drawing |
| Owner screen | `Settings.razor` | new `CharactersPanel.razor` section (list, edit draft, make pictures, redraw a view, approve and lock, new version, archive) |
| Service | none new | `Infrastructure/Characters/CharacterStudio.cs`: one class like `DraftEditor`, holding the character actions |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Uses the existing `Character`, `Series.Characters`, `Asset`, `AssetKind.CharacterReference`, `ImageRequest` and `AiGateway`; one action class like `DraftEditor`; no table, interface or package |
| II. Three gates | No status rule changes; characters sit outside the book gates; a locked character can't change |
| III. Spending | Every picture goes through `AiGateway`, with an estimate shown first; redraw limit per view; extra cost per page stated in the spec |
| IV. Prompts are data | New prompt row; every reference asset records its prompt key and version; drawings record the character versions used |
| V. Content | Each view is checked by the existing cover check before it can be approved; no known characters |
| VI. Configuration | Reference price in configuration; brand flag on the character |
| VII. Secrets | Not touched |

## Files

**Modified**

- `src/BookStudio.Core/Books/Series.cs` (`Character`), `Asset.cs`
- `src/BookStudio.Core/Ai/AiModels.cs` (`ImageRequest.References`)
- `src/BookStudio.Infrastructure/Ai/OpenAi/OpenAiClient.cs`, `Ai/AiOptions.cs`, `Ai/Fake/FakeImageModel.cs`
- `src/BookStudio.Infrastructure/Data/BookStudioDbContext.cs`; `src/BookStudio.Web/Program.cs` (start-up seeding of Dishu and Ruva, next to the prompt seeding)
- `src/BookStudio.Infrastructure/Prompts/default-prompts.json`, `PromptLibrary.cs`
- `src/BookStudio.Infrastructure/Colouring/ColouringGenerator.cs`, `Ai/CostEstimator.cs`
- `src/BookStudio.Infrastructure/DependencyInjection.cs`
- `src/BookStudio.Web/Components/Pages/Settings.razor`, `wwwroot/app.css`
- `docs/IMPLEMENTATION-ROADMAP.md`, `docs/AI-AND-STORES.md`

**Created**

- `src/BookStudio.Infrastructure/Characters/CharacterStudio.cs`
- `src/BookStudio.Infrastructure/Data/Migrations/<timestamp>_AddCharacterReferences.cs` (+ designer, snapshot)
- `src/BookStudio.Web/Components/Shared/CharactersPanel.razor`
- Tests: `tests/BookStudio.Tests/Characters/CharacterStudioTests.cs`, `CharacterReferenceDrawingTests.cs`, and
  `OpenAiClientTests` additions (edit request shape with a fake `HttpMessageHandler`)

**Deleted**: none.

## Database, API and UI changes

- **Database**: one additive migration.
  - `Characters` gains nullable or defaulted columns: `LineageId` (defaults to `Id`), `Version` (1), `State` (Draft),
    `IsBrand` (false), `CreatedAt`, `ApprovedAt` and `ApprovedBy`.
  - `Assets` gains nullable `CharacterId`, `View`, `RedoCount` and `ReferenceCharacterIds`.
  - The table is empty today, so no data moves. The previous release ignores the new columns.
- **API**: none of the app's own. The image call uses the provider's edit endpoint when references are sent.
- **UI**:
  - Settings → **Characters**: a card per character with its front picture, its state chip and its version.
  - Opening a character shows its 4 views in a 2 × 2 grid on the phone, or a row on desktop, each with **Redraw with
    a note**.
  - The card offers **Make reference pictures** (with the estimate), **Approve and lock**, **New version** and
    **Archive**.

## Backward-compatibility risks

| Risk | Mitigation |
| --- | --- |
| Requests without references change | The generations path is untouched; tested byte for byte |
| The edit endpoint rejects a model or size | Only used when references are sent; an error stops the step with the provider's reason (Phase 1); a Settings switch turns references off |
| Colour references make pages grey | The prompt keeps "black and white line art"; the existing picture check and automatic redraw stay; the owner can switch references off for pages (cover only) |
| Higher page cost | Stated in the spec; the estimate includes it; book limits still apply |
| A character changes mid-book | Each book fixes the versions on its first drawing |

## Complexity Tracking

None. There are no exceptions to the constitution.
