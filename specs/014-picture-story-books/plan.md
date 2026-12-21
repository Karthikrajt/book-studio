# Implementation Plan: Picture story books (Phase 14)

**Feature folder**: `specs/014-picture-story-books` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Status**: Draft, waiting for the owner's approval.

## Summary

Switch on the existing `BookType.PictureStory` and give it its own story writer, colour pictures, story page editor
and square colour layout, while reusing everything the colouring flow already has: the gates and status rules, the
spending guards, the prompt library, the visual bible, the locked characters, page history and redraws, the cover
engine, the print check, the KDP pack and the Etsy draft.

One additive migration (two nullable columns). No new package, interface, service provider or paid API.

## Technical Context

**Language/Version**: C# on .NET 10 (nullable, warnings as errors)
**Primary Dependencies**: ASP.NET Core Blazor, EF Core + Npgsql, Hangfire, QuestPDF, StbImageSharp (all already used)
**Storage**: PostgreSQL; one additive migration `AddStoryPageLayout`
**Fonts**: Fredoka (titles), Nunito (English words), Noto Sans Tamil (Tamil words); all already embedded, SIL OFL
**Testing**: xUnit with fakes and a throw-away PostgreSQL (`TEST_DATABASE`); no real AI or store calls
**Constraints**: the owner reviews on a phone; merging to `main` deploys; the previous release must still run against
the migrated database; colouring books must not change

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Status moves and gates | `BookStatusRules`, `BookWorkflow`, `Approval` | none; tests add Picture story cases |
| Paid calls and limits | `AiGateway` (monthly, per-book ₹300 story limit, 3 redos, cost row first) | none |
| Prompts | `PromptTemplate`, `PromptLibrary`, `JsonAnswerChecker`, `default-prompts.json` | 6 new rows (below) |
| Look of the book | `book.visual-bible`, `VisualBible` | prompt gets `{{BookType}}` so story books ask for a colour palette and lighting |
| Heroes | `CharacterReferences` (Dishu and Ruva locked pictures) | none |
| Story picture chart | `Asset` (new kind `StoryChart`, added last in `AssetKind` so existing rows keep their numbers), `BookVersion` (copied to each new version), `CharacterReferences.ForRequest` | `BookVersion.StoryChartAssetId` (nullable); chart sent as the third reference picture |
| Page data | `Page.Text` (already exists for stories), `Page.Subject` (picture description), `Page.Locked`, redo fields, `Checks` | `Page.TextPlacement` (new, nullable) |
| Story JSON | `BookVersion.ManuscriptJson` (already exists) | holds the written story (title, summary, talk questions) |
| Drawing a picture | the drawing core of `ColouringGenerator` (render prompt, add references, call through the gateway, save the asset with prompt key and version, check, auto-redraw once) | moved unchanged into an internal `BookPictures` helper used by both generators; colouring tests prove no change |
| Page history and group redraw | `DraftEditor` (Phase 5: earlier drawings, select mode, `HumanEdit`) | `EditStoryTextAsync`, `MoveTextAsync` |
| Cover | `DrawCoverOptionAsync`, `CoverLayoutPrompt`, `CoverRules`, cover check, AI-painted words (1.1.0) | the type label ("Picture Story") comes from `BookDefaults`; size follows the print format |
| Print sizes | `PrintSpec` | split into a `PrintFormat` record: today's values become `PrintFormat.Colouring`; new `PrintFormat.PictureStory` |
| Layout | `ColouringBookLayout` cover code, fonts, `LogoImage`, `QrCode` | new `StoryBookLayout` for the interior only; the cover calls the existing cover code with the story format |
| Print check | `PrintChecker`, `PdfInspector` | reads the format instead of constants |
| Cost estimate | `CostEstimator` | `EstimateStoryBookInr` |
| Listing and publishing | `ListingBuilder`, `PublishingPackage`, `Publisher`, `EtsyClient` | the pack says premium colour, 8.5 × 8.5, bleed |
| Screens | `NewIdea`, `GateIdea`, `GateDraft`, `PageEditor`, `CoverEditor`, `GateListing`, `KdpPack`, `BookDetail` | story views inside the same screens (no new routes except the Tamil edition button) |

## New pieces

- `src/BookStudio.Infrastructure/Stories/StoryGenerator.cs`: `PrepareIdeaAsync` (write story, visual bible, checks,
  estimate), `GenerateAsync` and `RedoPagesAsync` (pictures through `BookPictures`), `LayoutAsync` (calls
  `StoryBookLayout`), `MakeEditionAsync` (US5).
- `src/BookStudio.Infrastructure/Layout/StoryBookLayout.cs`: QuestPDF interior for the square colour book.
- `src/BookStudio.Core/Books/StoryRules.cs`: pure rules: words per page by age range, both heroes present, page count
  12–24, interior page count (front 3 + story + back 3, even, at least 24).
- `src/BookStudio.Core/Books/PrintFormat.cs`: trim, bleed, safe margin, ink, spine width per page by paper.
- `src/BookStudio.Web/Components/Pages/Books/StoryPageView.razor`: the story page preview used by Gate 1 (words and
  picture description), Gate 2 grid tiles and the page editor.

`BookJobs` picks `StoryGenerator` or `ColouringGenerator` by `Book.Type`; job names and Hangfire queues stay the same.

## Prompts (new rows, versioned, editable in Settings)

| Key | Kind | What it does |
| --- | --- | --- |
| `story.write` | text, JSON | Writes the story: title, subtitle, summary, N pages each with `text`, `scene` (English), `characters`, `textPlacement` (top or bottom), plus 3 talk questions. Variables: idea, ages, language, pages, heroes, series. |
| `story.chart` | image | One chart picture: heroes from their references, every other character, main places and key things from the story, labelled by position only (no letters) |
| `story.picture` | image | Full-colour picture of one scene, visual bible, hero references, calm area at the top or bottom, no letters or words |
| `story.vision-check` | vision | Heroes present and dressed right, no text, calm area clear, safe, matches the scene |
| `story.translate` | text, JSON | US5: the words of every page in Tamil (or another language), same JSON shape |

| `story.auto-redraw` | text note | Added to the picture prompt when a page fails its check and is redrawn once: "keep both boys clearly visible in their usual clothes, no letters, keep the words area calm" |

Reused unchanged: `check.text-safety`, `listing.write`, `colouring.cover-check`. Reused with a new variable:
`book.visual-bible`, `colouring.cover-art` (`{{BookTypeLabel}}`). `colouring.auto-redraw` is about line art, so it is
not reused.

## Database

Migration `AddStoryPageLayout` (additive, safe for the previous release):

- `Pages.TextPlacement` nullable `varchar(10)` ("Top", "Bottom"); null for colouring pages.
- `Books.PrintFormat` nullable `varchar(20)`; null means the colouring format, so existing books read as today.
- `BookVersions.StoryChartAssetId` nullable `uuid`; null for colouring books.

`BookDefaults` (a settings JSON, no migration) gains: `StoryPages` (16), `StoryPictureQuality` ("Medium"),
`StoryTrim` ("8.5x8.5"), `StoryTypeLabel` ("Picture Story"), `TheEndText`, `TalkHeading`, `MeetHeroesHeading`,
`DedicationText`.

## API and UI changes

- **New book**: "Picture story" enabled; story pages slider (12–24); language picker (English default, Tamil).
- **Gate 1**: for a story, a scrolling list of pages (number, words, picture description, words at top/bottom) and
  the estimate; Redo note rewrites the story.
- **Story picture chart** (Book detail, after Gate 1): the chart full size with "Use this chart" and "Redraw with a
  note" (cost shown); the book's journey shows "Waiting for you" while it waits.
- **Gate 2 grid**: tiles show the picture with its words; flagged pages highlighted; select mode as Phase 5.
- **Gate 2 story page** (`PageEditor` for stories): words box (save = new version + `HumanEdit`), Top/Bottom toggle,
  redraw with note or new description (cost shown), upload, earlier pictures, lock.
- **Book detail**: "Make a Tamil edition" (after Gate 2), with its cost.
- **KDP pack**: interior "Premium colour", trim 8.5 × 8.5 in, bleed on; AI disclosure as today.
- No new API endpoints; Blazor server components call the existing services.

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Reuses the gates, gateway, prompts, characters, page engine, cover engine, print check and publishing; the shared drawing core is moved, not copied; colouring output is unchanged (existing tests) |
| II. Three gates | No status rule changes; no picture before Gate 1; a Tamil edition passes Gate 1 (recorded confirmation), Gate 2 and Gate 3 on the normal path; tests for Picture story moves |
| III. Spending | Every picture and text call goes through `AiGateway`; cost per book stated in the spec (about ₹168 estimate, ₹133 likely); the estimate is shown at Gate 1 and before every redraw |
| IV. AI behind interfaces, prompts are data | Only `ITextModel`, `IImageModel`, `IVisionModel`; 6 new prompt rows; inside-page words set by code; only the cover uses the 1.1.0 painted-words exception |
| V. Safe, original, disclosed | Story text check plus picture checks before Gate 2; Dishu and Ruva are original; AI disclosure in the listing and pack; word edits are `HumanEdit` rows |
| VI. Configuration | Trim, page counts, labels and wording in `BookDefaults`; KDP's weekly cap is per format (paperback), unchanged |
| VII. Secrets | Not touched |

## Compatibility risks

- Moving the drawing core out of `ColouringGenerator`: covered by the existing colouring tests, which must pass
  unchanged before anything else in Part 2.
- `PrintSpec` constants are used in several places: `PrintFormat.Colouring` keeps the same values and `PrintSpec`
  stays as a thin wrapper so nothing else has to change at once.
- Picture sharpness at print size (see the spec): the print check warns; the owner sees it at Gate 2.
- Tamil words painted on a cover may fail the read-back check more often; the fallback is app-set cover words.

## Pull requests

Five small PRs, each built and tested on its own (see [tasks.md](tasks.md)):

1. Story writing and Gate 1 (no pictures yet).
2. Colour pictures and checks.
3. Gate 2 story page editor.
4. Square colour layout, cover, print check, KDP pack and Etsy.
5. Tamil edition, then docs and roadmap.

## Build notes (2026-12-21)

Built in one pull request (the owner asked to go ahead while another thread works, so the five planned PRs were
folded into one). Changes from the plan:

- Answers used for the four questions: one picture on every page with the words on it, 8.5 × 8.5 in square,
  16 story pages (12–24 allowed), medium picture quality.
- The square interior page with bleed is 8.625 × 8.75 in (8.5 in trim plus 0.125 in bleed on three sides).
- No `Books.PrintFormat` column: the book type decides the format. `StoryRules` in Core holds the sizes.
- No `BookPictures` extraction: `StoryGenerator` calls `ColouringGenerator`'s drawing helpers, which became
  `internal`. This keeps the shared file's changes small while another thread edits it.
- Chart approval is stored as `BookVersion.StoryChartApprovedAt` and recorded as a `HumanEdit`.
- Built later (2026-12-21, after Phase 15): the edition in another language (US5) as `EditionMaker` (not inside
  `StoryGenerator`, which is already long), with `Books.EditionOfId`; story quick prompts in Settings
  (`BookDefaults.StoryQuickPrompts`); Letter and A4 printables for stories (front cover first, the same pages on home
  paper, no blank pages).
- The edition reuses the source's approved chart and pictures. Its cover picture is painted again only when the
  source's cover has its words painted in (about ₹6); otherwise the cover is reused too.

## Complexity Tracking

None: no exception to the constitution is needed.
