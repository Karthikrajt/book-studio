# Implementation Plan: Puzzle books (Phase 56)

**Feature folder**: `specs/056-puzzle-books` | **Date**: 2026-12-31 | **Spec**: [spec.md](spec.md)

**Status**: waits for the owner's approval. Needs the shared first step in [`docs/NEW-BOOK-TYPES.md`](../../docs/NEW-BOOK-TYPES.md).

## Summary

A puzzle book is a `BookType.Activity` with a fixed page list, kept in `Books.StoryKind` as `Puzzles:words,sudoku,mazes,medium` (33 of 40
characters). No new book type, table, migration, package, service or paid API.

## What is reused

| Need | Reused | Change |
| --- | --- | --- |
| Word search | `WordSearch` | a set of directions with backwards; `Works` counts in those directions; existing puzzles come out the same for the same seed |
| Sudoku | `Sudoku` | size 9 with 3 × 3 boxes and a number of clues by level |
| Mazes | `Maze` | bigger sizes |
| Drawing | `ActivitySvg` | numbers instead of stickers; large-print word list |
| Answers, "New puzzle", gates, stores | as activity books | none |

## New pieces

- **Core `Activities/PuzzleBookRules`**: the choices, `StoryKind` text, page list, sizes by reader and level, word rules, no-repeat rule.
- **`ActivityKind.NumberSudoku`** (added in the shared first step). `WordSearch` and `Maze` keep their kinds; the size comes from the book.
- **Prompt** `puzzle.word-lists`: 84 small themes with 20 words each, in batches, so that some can fail the rules and 15 are left.
- **No sticker sheet**: mazes in these books use a plain start and finish.

## Files

New: `Core/Activities/PuzzleBookRules.cs`, `Infrastructure/Colouring/ColouringGenerator.Puzzles.cs`, `Web/Components/Shared/PuzzleOptions.razor`,
`tests/.../Activities/PuzzleBookTests.cs`.

Changed: `Core/Activities/Sudoku.cs`, `WordSearch.cs`, `ActivityRules.cs` (sizes, adults); `Infrastructure/Activities/ActivitySvg.cs` and
`ActivityMaker.cs` (word search, sudoku and maze parts only); `Prompts/default-prompts.json`; `Settings/BookDefaults.cs`; `docs/AI-AND-STORES.md`.

## Risks

| Risk | What we do |
| --- | --- |
| Proving a 9 × 9 sudoku is slow with today's simple search | Try the cell with the fewest choices first; a test sets a time limit for 84 grids |
| "Hard" is only a count of clues | Say "fewer numbers to start" in the app, and don't promise more in the listing |
| Existing activity books change | Same seed gives the same puzzle, tested for the old sizes |
| 84 pictures and answers use much memory | One page at a time, as today; measured with fakes |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Extends three puzzle makers; no new type, table or package |
| II. Three gates | Unchanged |
| III. Spending | About ₹12 to ₹20 a book through `AiGateway`, shown at Gate 1 |
| IV. Prompts are data, exact text by code | One new prompt row; every letter and number is printed by the app |
| V. Safe, original, disclosed | Word rules also for adults; AI text and cover disclosed |
| VI. Configuration | Price and wording in Settings |
| VII. Secrets | Not touched |

## Pull requests

1. **The puzzles**: sizes, 9 × 9 sudoku, backwards words, large print, proofs, and the fix for adults. Not visible except that fix.
2. **The book**: New book, word lists, Gates 1 and 2, price, listing, Settings, docs.
