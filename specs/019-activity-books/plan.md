# Implementation Plan: Activity books (Phase 19)

**Feature folder**: `specs/019-activity-books` | **Date**: 2026-12-21 | **Spec**: [spec.md](spec.md)

**Status**: Built 2026-12-21 in PR #49.

## Summary

Switch on `BookType.Activity` and run it through the colouring pipeline (`ColouringGenerator`, `PageChecker`,
`ColouringBookLayout`, printables), the same way Phase 18 added "How to draw". New: a sticker sheet per book, pure
puzzle makers in Core, and an answers section. No new table, package, service or paid API.

## What is reused

| Need | Reused | Change |
| --- | --- | --- |
| Status moves and gates | `BookStatusRules`, `BookWorkflow`, `Approval` | none |
| Page plan at Gate 1 | `ColouringGenerator` plan step, `{{BookKind}}` | activity plan rule; each page gets `Activity` and `Words` |
| Paid pictures and checks | `AiGateway`, `PageChecker`, line-art clean-up | `activity.picture` / `activity.vision-check` by kind |
| Sticker sheet cutting | `StepSheet.Cut` (Phase 18) | 4 × 3 grid, white space trimmed |
| Hero presence | Phase 16 `HeroPresence`, `Pages.WithHeroes` | default "Cover and a few pages"; guide sticker of the boys from the approved character pictures |
| Layout and printables | `ColouringBookLayout`, `PrintFormat`, Letter/A4 printables | `ActivityPage` + `AnswersPages` |
| Gate 2 editing | `DraftEditor` (redraw, upload, lock, text edit) | "New puzzle" (free, new seed); answer toggle |
| Cost estimate | `CostEstimator.EstimateBookInr` | `EstimateActivityInr` counts only paid pages |

## New pieces

- **Core** `ActivityKind`, `ActivityRules`, `Puzzles/` (`MazeMaker`, `WordSearchMaker`, `SudokuMaker`,
  `PatternMaker`, `CountMaker`, `MatchMaker`, `TraceMaker`) – pure, seeded, each with a solver used as the proof.
- **Infrastructure** `Imaging/` picture makers: `DotToDot` (outline → ordered points), `Differences` (erase or mirror
  small closed parts; never a hero's face), `ColourByNumber` (closed areas → numbers), `HalfDrawing`.
- **Page data**: the activity, seed and words go in the page's existing JSON/text fields (`Page.Text` holds a small
  JSON); no migration. If review shows a column is cleaner, one additive nullable column `Pages.Activity`.
- **Settings**: activities switched on, sizes by age, printed words ("Answers", "Start", "Finish", "Find these!").

## Cost (gpt-image-2.6-flare medium, Dec 2026 prices in `AiOptions`)

| Item | Count (30 mixed pages, ages 4–6) | About |
| --- | --- | --- |
| Paid pictures + check, with 30 % redraw allowance | 12 | ₹70 |
| Sticker sheet + check | 1 | ₹6 |
| Cover + check | 1 | ₹7 |
| Plan, visual bible, listing text | – | ₹2 |
| **Total** | | **about ₹85–100** (colouring book: about ₹150) |

A one-activity book of mazes, word searches or sudoku costs only the sticker sheet, cover and text: **about ₹15**.

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Reuses the colouring pipeline like Phase 18 |
| II. Three gates | Unchanged; puzzles are made after Gate 1 and shown at Gate 2 |
| III. Spending | Paid calls only through `AiGateway`; estimate at Gate 1; free rebuilds never call AI |
| IV. AI behind interfaces, prompts are data | Four new prompt rows; puzzles are code |
| V. Safe, original, disclosed | Existing checks on every AI picture; AI disclosure as colouring books |
| VI. Configuration | Activity list, sizes and words in Settings |
| VII. Secrets | Not touched |

## Pull requests

One pull request, as Phases 16–18, with one commit per part: rules and puzzle makers with tests; prompts and
generator; picture makers; layout and answers; New book, Gate 1, Gate 2 and Settings; docs and roadmap.

## Build notes (2026-12-21)

- Every puzzle is drawn as SVG (sharp lines, letters and numbers; stickers and drawings embedded as PNG) and turned
  into a 7 × 8.5 in picture at 300 DPI (`ActivitySvg`, `ActivityMaker`), so the Gate 2 grid, page history, uploads
  and layout treat it like any page drawing. The page heading and instruction are printed by the layout.
- The page's activity, seed, words, AI drawing, answer picture and proof live as JSON in `Page.Text`
  (`ActivitySpec`), copied with every version; a one-activity book keeps its activity in `Books.StoryKind`. No migration.
- The sticker sheet is an `Asset` of the new kind `StickerSheet` (enum stored as text), drawn once per book after
  Gate 1 and checked like a page; with the heroes in the book its first two stickers are their heads.
- Free pages: "New puzzle (free)" at Gate 2 (next seed, no AI call, no redraw used). Picture pages keep the paid
  redraw (3 at most) and a "New puzzle" that keeps the drawing. The owner's own drawing on a picture page becomes the
  puzzle's drawing.
- Answers: 6 a page before the closing page; the page count, spine and print checks count them.
- Checks: "Puzzle works" (the app's proof) on every page; picture pages also get the pixel and vision checks on
  their drawing. App-made pages make no AI call at all.
- Not built: Tamil letters in word search and tracing (Tamil books leave word search out and trace lines only).
