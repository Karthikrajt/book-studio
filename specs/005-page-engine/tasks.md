# Tasks: Page illustration engine (Phase 5)

**Input**: [spec.md](spec.md), [plan.md](plan.md) | **Status**: Draft, waiting for the owner's approval

Format: `[ID] [P?] [Story] Description` – `[P]` can run in parallel (different files). Each part is one pull request.

## Part 1 – Earlier drawings (US1) – PR 1

- [ ] T001 [US1] Tests first: a page's history lists its drawings newest first with their origin; using an earlier
  one makes a new version with no AI call, no cost row and the same redraw count; locked pages and other books'
  drawings are refused; only at Gate 2
- [ ] T002 [US1] `Asset.Origin` and migration `AddAssetOrigin` (additive); `ColouringGenerator` and uploads set it
- [ ] T003 [US1] `DraftEditor.PageHistoryAsync` and `UseEarlierDrawingAsync` (checks carried over, layout again)
- [ ] T004 [US1] `EarlierDrawings.razor` in the page editor: strip, side-by-side compare, "Use this drawing"

## Part 2 – Select mode (US2) – PR 2

- [ ] T005 [US2] Tests first: a group redraw marks only the ticked pages that can be redrawn, names the skipped ones,
  uses the failed check as the note when none is given, and starts one job; the estimate is N times one page; group
  lock
- [ ] T006 [US2] `DraftEditor.RedrawPagesAsync`, `LockPagesAsync`; `CostEstimator.EstimateRedrawInr`
- [ ] T007 [US2] Gate 2 select mode: tick boxes, "Tick flagged", "Tick all unlocked", Lock, Redraw with a note and
  the cost

## Part 3 – Progress and the redraw counter (US3) – PR 3

- [ ] T008 [P] [US3] Tests first: `DrawingProgress` stages and counts; the counter names automatic redraws
- [ ] T009 [US3] `DrawingProgress`, `ProgressBar.razor` on Gate 2 and the book page; the page editor's counter
- [ ] T010 Record: `docs/IMPLEMENTATION-ROADMAP.md` and `docs/PROJECT-NOTES.md`; `dotnet build` and `dotnet test` pass for
  each PR
