# Implementation Plan: Story collection books, made story by story (Phase 15)

**Feature folder**: `specs/015-story-collections` | **Date**: 2026-12-21 | **Spec**: [spec.md](spec.md)

**Status**: Built 2026-12-21 in one pull request.

## Summary

Switch on `BookType.StoryCollection` as "Story collection", with a kind (Bedtime, Good habits and values, Festivals, Everyday adventures, First learning, Custom) that only sets tone and checks. Reuse everything Phase 14 adds (story writer, story
picture chart, colour pictures and checks, `StoryBookLayout`, square colour format, story page editor, Tamil) and add
one thing: a story-by-story loop inside `Generating`, where each story's words and then its pictures wait for the
owner's approval before the next story starts.

One new table (`StoryParts`) in one additive migration. No new package, interface, provider or paid API.

## Technical Context

**Language/Version**: C# on .NET 10 (nullable, warnings as errors)
**Primary Dependencies**: ASP.NET Core Blazor, EF Core + Npgsql, Hangfire, QuestPDF (all already used)
**Storage**: PostgreSQL; migration `AddStoryParts`
**Testing**: xUnit with fakes and a throw-away PostgreSQL; no real AI or store calls
**Constraints**: phone-first review; merging to `main` deploys; previous release must run on the migrated database

## What is reused (no duplicates)

| Need | Reused (from Phase 14 unless noted) | Change |
| --- | --- | --- |
| Status moves and gates | `BookStatusRules`, `BookWorkflow`, `Approval` | none; the loop runs inside `Generating` |
| Paid calls and limits | `AiGateway` | none |
| Look of the book | `book.visual-bible` with `{{BookType}}` | gets `{{StoryKind}}` so the colours suit the kind |
| Kinds | `BookDefaults` (settings JSON, no migration) | `StoryKinds`: name, tone, closing line, extra check text; editable in Settings |
| Chart | `story.chart`, `BookVersion.StoryChartAssetId`, `StoryGenerator.DrawChartAsync` / `ApproveChartAsync` | "add characters to the chart" before a later story |
| Words and pictures | `StoryGenerator`, `BookPictures`, `story.picture`, `story.vision-check` | per-story entry points |
| Editing | `DraftEditor` (`EditStoryTextAsync`, redraw, upload, earlier pictures, lock) | used while a story waits |
| Layout | `StoryBookLayout`, `PrintFormat.PictureStory` | collection mode: contents page, story openers, inside picture between paragraphs |
| Waiting signals | `BookJourney`, `BookActivity`, alerts (Phase 13) | "Waiting for you: story N words / pictures" |
| Cost estimate | `CostEstimator.EstimateStoryBookInr` | `EstimateCollectionInr` (stories × pictures) |

## New pieces

- **`Book.StoryKind`** nullable `varchar(40)`: the kind's name, copied from Settings when the book is made.
- **Entity `StoryPart`** (Core): `Id`, `BookVersionId`, `Number`, `Concept`, `Title`, `State` (`Waiting`,
  `WritingWords`, `WordsReady`, `DrawingPictures`, `PicturesReady`, `Approved`), `WordsRedoCount`,
  `ApprovedBy`, `ApprovedAt`. Pages of a story carry its number in a nullable `Pages.StoryNumber`.
- **`StoryPartRules`** (Core, pure): allowed moves between those states; only one story not `Approved` or `Waiting`
  at a time; the next story starts only when the one before it is `Approved`; at most 3 word redos.
- **`StoryGenerator`** methods: `WriteStoryAsync(bookId, number)`, `ApproveWordsAsync`, `DrawStoryPicturesAsync`,
  `ApprovePicturesAsync` (locks the story, queues the next one or the cover and layout), `ReopenStoryAsync`
  (from Gate 2: `DraftReady → Generating` is an existing move).
- **Screens**: New book "Story collection" with the kind picker and the concept list (add, reorder, delete, Suggest the rest); a
  **Story review** screen (words, then pictures) reached from Today and the book page; Gate 2 contents view.

## Prompts (new rows, versioned, editable in Settings)

| Key | What it does |
| --- | --- |
| `collection.suggest-concepts` | Fills empty concept lines from the theme, avoiding the filled ones |
| `collection.write-story` | One story as JSON in the kind's tone (title, paragraphs, picture scenes, characters) from its concept, the chart's character list and short summaries of the approved stories before it (so nothing repeats) |
| `collection.story-check` | The kind's extra check (from `StoryKinds`) on one story's words, on top of `check.text-safety` |

Reused: `story.chart`, `story.picture`, `story.vision-check`, `story.auto-redraw`, `story.translate`,
`listing.write`, `colouring.cover-art`, `colouring.cover-check`.

## Database

Migration `AddStoryParts` (additive): table `StoryParts` (as above, index on `BookVersionId, Number`),
`Pages.StoryNumber` nullable `int`, and `Books.StoryKind` nullable `varchar(40)`. New versions copy their story parts as they copy pages today.

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Reuses all Phase 14 pieces; one new entity because no existing one holds per-story state |
| II. Three gates | Status rules unchanged; Gates 1, 2 and 3 still required; per-story approvals are extra, recorded with who and when |
| III. Spending | Every call through `AiGateway`; estimate at Gate 1 (about ₹225) and before every redraw; nothing runs while a story waits |
| IV. AI behind interfaces, prompts are data | Three new prompt rows; words set by code |
| V. Safe, original, disclosed | The kind's check plus the safety check on every story before the owner sees it; edits are `HumanEdit` rows |
| VI. Configuration | Kinds, story count, pictures per story and wording in `BookDefaults` |
| VII. Secrets | Not touched |

## Compatibility risks

- A book waits in `Generating` for days while the owner reads: Hangfire jobs must not hold the per-book lock while
  waiting (each step is its own job, queued by the owner's approval).
- `Pages.StoryNumber` is null for every existing book, so colouring and picture story books read as today.

## Pull requests

1. Concepts, Gate 1 and the story loop for words (US1, US3 words).
2. Pictures per story with the chart, and the story review screen (US2, US3 pictures).
3. Collection layout, contents page and Gate 2 (US4), then docs and roadmap.

## Build notes (2026-12-21)

Built in one pull request. The four questions were answered with the recommended options: the owner types the
concepts and empty lines are suggested; each story's words and then its pictures are approved; 2 pictures per story
(Settings, 1 to 3); the starting list of kinds. Changes from the plan:

- 3 to 15 stories (not 6 to 15), so a short collection or a quick test is possible. 10 is the default.
- The concepts the owner types are kept on the book (`Books.StoryConcepts`) until Gate 1 preparation turns them into
  `StoryParts`; one text call (`collection.plan`) fills empty lines and writes the title and blurb together, so there
  is no separate "Suggest the rest" button or prompt.
- Kinds are edited in Settings as one line each: `Name | tone | extra check | closing line`.
- Each story's words are split into parts, one per picture: each part is a `Page` with `StoryNumber`, its picture
  and its paragraphs, so the Gate 2 grid, page editor, redraws and uploads work unchanged.
- The story-by-story loop lives in `CollectionGenerator` (jobs) and `StoryCollectionWorkflow` (the owner's actions);
  the review is a card on the book page, not a separate screen.
- `StoryParts` always load with their version (EF auto-include), so every version copy keeps them.
- Built later (2026-12-21): opening one story again from Gate 2 (`StoryCollectionWorkflow.ReopenStoryAsync`, recorded
  as a Gate 2 redo; the story's words wait again with its pictures kept), each story starting on a right-hand page
  (a blank page before it when needed; not in the home printables), and the edition in another language
  (one translation call for the titles, then one per story).
- Not built yet: adding characters to the chart before a later story (the chart is drawn from every concept at the
  start).

## Complexity Tracking

| Exception | Why | Simpler option rejected because |
| --- | --- | --- |
| New table `StoryParts` | Per-story state and approvals must survive restarts and new versions | JSON on `BookVersion` can't be queried for "waiting for you" lists and has no audit of who approved |
