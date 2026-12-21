# Implementation Plan: Activity books (Phase 19)

**Feature folder**: `specs/019-activity-books` | **Date**: 2026-12-21 | **Spec**: [spec.md](spec.md)

**Status**: Plan only, waiting for the owner's approval.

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
