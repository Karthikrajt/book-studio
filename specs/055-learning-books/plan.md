# Implementation Plan: Kids learning books (Phase 55)

**Feature folder**: `specs/055-learning-books` | **Date**: 2026-12-31 | **Spec**: [spec.md](spec.md)

**Status**: approved 2026-12-31. Uses the shared first step in [`docs/NEW-BOOK-TYPES.md`](../../docs/NEW-BOOK-TYPES.md).

## Summary

A learning book is a `BookType.Activity` with a fixed page list and four new kinds of page. No new book type, table, migration, package,
service or paid API. What it is and its parts are kept in `Books.StoryKind` (40 characters), which already holds an activity book's one
activity: `Learning:letters,numbers,words` is 30.

**Why not a new `BookType`:** the pipeline, gates, layout, answers, stores and shop would all be the activity book's, and each place that
asks for `BookType.Activity` would need a second answer.

## What is reused

| Need | Reused | Change |
| --- | --- | --- |
| Gates, versions, redos, locks | `BookWorkflow`, `DraftEditor` | keep the learning kind in `StoryKind`, also when a book is copied |
| Page building and proof | `ActivityMaker`, `ActivitySpec`, `ActivitySvg` | four new kinds |
| Warm-up, counting | `Trace`, `CountAndWrite` | none |
| Small pictures | `EnsureStickerSheetAsync`, `StickerSheet.Cut` | up to 3 sheets a book (12 pictures each); activity books keep 1 |
| Layout, answers, printables | `ColouringBookLayout` | none for the page itself |
| Cost at Gate 1 | `CostEstimator.EstimateActivityInr` | count the sheets, with the 30% redraw allowance |
| Print cost and profit | `ProfitCalculator` | real page count and both-sided printing |

## New pieces

- **Core `Activities/LearningRules`**: the parts, reading and writing `StoryKind`, the fixed page list, the word rules, the app's own list
  of 36 safe words (A to Z and 10 more) and the page count.
- **Core `Activities/LetterStrokes`**: strokes for A–Z, a–z and 0–9 as centre lines on a fixed grid, in writing order. Our own drawing
  data. A font can't be used: it has outlines, not the line a pencil follows.
- **`ActivityKind`**: `TraceLetter`, `TraceNumber`, `TraceWords`, `MatchLetters` (their names are added in the shared first step).
- **Prompts** (versioned rows): `learning.page-list` (36 words with pictures, title, blurb) and `learning.sheet-check` (is each numbered picture
  the thing it should be?), and `learning.picture` (one picture drawn again at Gate 2). The sheet itself uses `activity.sticker-sheet`.
- **Settings**: learning cover label, welcome and closing lines, paperback price (9.99).

## Files

| Where | Files |
| --- | --- |
| Core | `Activities/ActivityKind.cs`, `ActivityRules.cs`, `ActivitySpec.cs`, new `LearningRules.cs`, new `LetterStrokes.cs`; `Books/Book.cs` (label) |
| Infrastructure | `Activities/ActivityMaker.cs`, `ActivitySvg.cs`; `Colouring/ColouringGenerator.Activities.cs`, `ColouringGenerator.cs`; `Books/BookWorkflow.cs`, `DraftEditor.cs`; `Ai/CostEstimator.cs`, `Ai/Fake/*`; `Layout/PrintChecker.cs`; `Listings/ListingBuilder.cs`; `Planning/ProfitCalculator.cs`; `Prompts/default-prompts.json`; `Settings/BookDefaults.cs` |
| Web | `Ideas/NewIdea.razor`, `Books/GateIdea.razor`, `Books/PageEditor.razor`, `Books/CoverEditor.razor`, `Shared/BookSettingsPanels.razor` |

## How it runs

1. **New book** sets the page count from the parts. The usual limit of 80 pages doesn't apply here.
2. **Before Gate 1**, one text call writes the words. The app makes the page list itself, checks each word and swaps in its own where one fails.
3. **After Gate 1**, the sheets are drawn and checked picture by picture. A sheet with a wrong picture is drawn once more. A picture that is
   still wrong flags its pages.
4. The app draws all pages free of charge and proves each one: every stroke is inside the page, the letter is the planned one, and the picture is there.
5. **A redraw at Gate 2** draws that one picture alone with `learning.picture`, uses one of the page's 3 redos, and rebuilds every page that
   shows it, except locked ones, which are named.

Letters-only and numbers-only books draw only the sheets they need.

## Compatibility and risks

| Risk | What we do |
| --- | --- |
| Old books change | `StoryKind` without `Learning:` takes today's path; tests compare plans and page counts |
| The release is rolled back | No migration. The old code reads a learning book as an activity book with unknown pages, so don't work on one until the release is back |
| `BlankBacks` is read in several places (layout, print checks, cover editor, profit) | Done once, in the shared first step; a test checks that the cover's spine matches the interior |
| 100 pages are slow to draw or heavy to show | Measured with fakes before the second pull request opens; Gate 2 already loads small previews |
| A stroke looks odd | A test draws all 62 letters and numbers on one sheet, which the owner looks at in the first pull request |
| Pictures are hard to tell apart when small | The check by picture; the owner's upload |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Extends activity books; no new type, table or package |
| II. Three gates | Unchanged |
| III. Spending | About ₹30 to ₹40 a book, all through `AiGateway`; the estimate is on Gate 1; 3 redos a page |
| IV. Prompts are data, exact text by code | Two new prompt rows; every letter, number and word is drawn by the app |
| V. Safe, original, disclosed | Word rules, picture checks, own stroke shapes, AI disclosure as activity books |
| VI. Configuration | Price and wording in Settings |
| VII. Secrets | Not touched |

## Pull requests

1. **The pages**: strokes, rules, the four kinds of page and their tests, with a picture of all letters and numbers for the owner to check. Not
   visible in the app.
2. **The book**: New book, words, sheets, Gates 1 and 2, layout, price, listing, Settings, docs.
