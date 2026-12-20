# Implementation Plan: Centralised prompt management (Phase 2)

**Feature folder**: `specs/002-prompt-management` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Status**: Approved 2026-12-20. Built in PRs 17, 18 and 19.

## Summary

Grow the existing `PromptTemplate` row and `PromptLibrary` service instead of adding a prompt system: new optional
columns (category, system text, model settings, output format, JSON schema, sample fill-ins), `{{Name}}` fill-ins,
a small schema checker, one gateway method that sends a prompt and checks its JSON answer (with one retry), a Try it
panel and a version comparison in the existing Settings → AI prompts card, and a Language field on New idea. One
additive migration. No new package, interface, service or table.

## Technical Context

**Language/Version**: C# on .NET 10 (nullable, warnings as errors)
**Primary Dependencies**: ASP.NET Core Blazor, EF Core + Npgsql, System.Text.Json (already used)
**Storage**: PostgreSQL; one additive migration on `PromptTemplates`
**Testing**: xUnit with fakes and a throw-away PostgreSQL (`TEST_DATABASE`)
**Constraints**: owner reviews on a phone; merge to `main` deploys; no paid calls in tests; the previous release
must still run against the migrated database (rollback safety)

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Prompt row | `Core/Prompts/PromptTemplate` | nullable columns: `Category`, `SystemText`, `Temperature` (decimal), `MaxOutputTokens` (int), `OutputFormat` (string: text/json/image/vision), `JsonSchema` (text), `SampleValues` (JSON text) |
| Fill-ins | `PromptTemplate.Render` | fill `{{Name}}` first (case-insensitive), then `{name}` as today |
| Seeding and upgrades | `PromptLibrary.SeedAsync`, `default-prompts.json`, the `replaces` rule | seed files gain the new fields; a prompt still on a built-in wording gets them as a new version; edited prompts keep empty fields (today's behaviour) |
| Answer checking | `PromptLibrary` | `Validate(template, answer)` → list of plain-words problems; a ~150-line checker for `type`, `required`, `properties`, `items`, `minItems`, `maxItems`, `maxLength`, `enum` |
| Sending a prompt | `AiGateway.TextAsync` (spending guard, cost reservation, retries from Phase 1) | new `AiGateway.PromptJsonAsync(bookId, purpose, template, values)`: render, build `TextRequest` with system text and settings, call `TextAsync`, validate, retry once, else throw the existing `AiServiceException` (permanent) with "The AI's answer didn't match the expected format: …", which every caller already turns into a stop note and an alert |
| Request shape | `Core/Ai/TextRequest` | optional `System` and `Temperature` parameters with defaults (no interface change) |
| Provider | `OpenAi/OpenAiClient.CompleteAsync` | add a system message and `temperature` only when set |
| Callers | `ColouringGenerator.PrepareIdeaAsync`, `ListingBuilder.BuildAsync`, `NewIdea.razor` suggestions | switch to `PromptJsonAsync`; parsing code unchanged |
| Settings card | `Components/Shared/SettingsPanels.razor` (AI prompts) | categories, system/settings fields, Try it, Compare |
| Usage counts | `Asset.PromptKey` / `PromptVersion`, `Asset.BookId` | one grouped query, no new column |
| Language | `Book.Language` (exists, always "English") | New idea field; `BookWorkflow.CreateIdeaAsync` stores it; generators pass `Language` in the values |
| Try it costs | `Cost` rows with `BookId` null (as idea suggestions already do) | purpose "prompt test: {key}" |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Extends `PromptTemplate`, `PromptLibrary`, `AiGateway`, `TextRequest`, the Settings card; no new service, table, interface or package |
| II. Three gates | No status rule changes; Try it never touches a book |
| III. Spending | Retries and Try it go through `AiGateway` (guard + reserved cost row); Try it shows the estimate and asks before a paid call; extra cost stated in the spec |
| IV. Prompts are data, answers validated | This phase's purpose: schemas and system text are versioned data; answers are validated before use |
| V. Content | Unchanged checks; `{{Language}}` doesn't bypass the safety word list |
| VI. Configuration | Model settings live on the prompt row, editable in Settings |
| VII. Secrets | Try it shows prompt and answer only; no key or header is shown or logged |

## Files

**Modified**

- `src/BookStudio.Core/Prompts/PromptTemplate.cs` – new fields, `{{Name}}` in `Render`, `Placeholders()` helper
- `src/BookStudio.Core/Ai/AiModels.cs` – `TextRequest(System, Temperature)` optional parameters
- `src/BookStudio.Infrastructure/Prompts/PromptLibrary.cs` – `Validate`, seeding of new fields, `CompareAsync` usage
  counts, categories
- `src/BookStudio.Infrastructure/Prompts/default-prompts.json` – category, output format, schemas for the four JSON
  prompts, sample fill-ins, `{{Language}}` in `colouring.page-list` and `listing.write` (old wordings under `replaces`)
- `src/BookStudio.Infrastructure/Ai/AiGateway.cs` – `PromptJsonAsync`
- `src/BookStudio.Infrastructure/Ai/OpenAi/OpenAiClient.cs` – system message and temperature when set
- `src/BookStudio.Infrastructure/Colouring/ColouringGenerator.cs`, `Listings/ListingBuilder.cs` – use
  `PromptJsonAsync`; pass `Language`
- `src/BookStudio.Infrastructure/Books/BookWorkflow.cs` – `NewIdea.Language`
- `src/BookStudio.Infrastructure/Data/BookStudioDbContext.cs` – column lengths
- `src/BookStudio.Web/Components/Shared/SettingsPanels.razor` – categories, fields, Try it, Compare
- `src/BookStudio.Web/Components/Pages/Ideas/NewIdea.razor` – Language field; suggestions through `PromptJsonAsync`
- `docs/IMPLEMENTATION-ROADMAP.md`, `docs/AI-AND-STORES.md` – phase record, how to try and compare prompts

**Created**

- `src/BookStudio.Infrastructure/Data/Migrations/<timestamp>_AddPromptStructure.cs` (+ designer, snapshot)
- `src/BookStudio.Infrastructure/Prompts/JsonAnswerChecker.cs` – the schema subset checker (kept apart so it can be
  tested on its own; used only by `PromptLibrary`)
- `src/BookStudio.Web/Components/Shared/PromptTryPanel.razor`, `PromptComparePanel.razor` – small parts of the
  Settings card, to keep `SettingsPanels.razor` readable
- Tests: `tests/BookStudio.Tests/Prompts/PromptTemplateTests.cs`, `JsonAnswerCheckerTests.cs`,
  `PromptJsonTests.cs` (retry and stop through the gateway with a scripted fake), `PromptSeedTests.cs` additions

**Deleted**: none.

## Database, API and UI changes

- **Database**: one additive migration on `PromptTemplates`: 7 nullable columns. No data rewritten; existing rows
  keep `null` (= today's behaviour). The previous release ignores the new columns, so a rollback is safe.
- **API**: none.
- **UI**: Settings → AI prompts grouped by category; each prompt's editor gains "System part", "Temperature",
  "Answer length", "Expected answer (JSON schema)" (collapsed), **Try it** and **Compare versions**. New idea gains
  a Language select (English only until Phases 6–7; see the spec's clarifications).

## Backward-compatibility risks

| Risk | Mitigation |
| --- | --- |
| A schema stricter than real answers stops books that work today | Schemas list only the fields the parsers already need; tests run every built-in schema against the fake answers and against real-shaped sample answers (including optional fields left out); the owner can Try it on the live service before merging |
| `{{Name}}` changes how an owner-edited prompt renders | `{name}` handling is unchanged; `{{…}}` didn't appear in any prompt before |
| The retry doubles cost on a bad answer | One retry only, through the guard, recorded as a normal Cost row |
| A seeded system part changes answers | Added only to prompts still on a built-in wording; shown as a new version, so the owner can go back |
| Temperature not accepted by a model | Sent only when set; built-in prompts leave it empty |

## Complexity Tracking

| Exception | Why | Simpler option rejected |
| --- | --- | --- |
| Own JSON schema checker instead of a package | The constitution asks for no new package without need; the built-in schemas use a small subset | A NuGet schema validator would add a dependency for ~150 lines of rules |
