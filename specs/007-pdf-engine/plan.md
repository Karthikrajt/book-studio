# Implementation Plan: Book composition and PDF engine (Phase 7, compact)

**Feature folder**: `specs/007-pdf-engine` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

## Summary

Add a paper setting that drives spine width, a small PDF reader for the print facts, and print checks shown in the KDP pack.

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Print numbers | Core/Books/PrintSpec | paper types and spine per page |
| Cover rules | CoverRules.Check | takes the paper |
| Layout | ColouringBookLayout, ColouringGenerator.LayoutAsync | LayoutBook.Paper |
| KDP pack | KdpPack.razor | print checks section |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | The layout code is unchanged apart from the cover size |
| VI. Configuration | Paper is a Settings value |
| II. No paid AI in tests | The checks are deterministic |

## Files

- `src/BookStudio.Core/Books/PrintSpec.cs`, `CoverRules.cs`, `PrintCheck.cs` (new), `BookDefaults.cs`
- `src/BookStudio.Infrastructure/Layout/PdfInspector.cs` (new), `PrintChecker.cs` (new), `ColouringBookLayout.cs`, `ColouringGenerator.cs`
- `src/BookStudio.Web/.../KdpPack.razor`, `CoverEditor.razor`, `BookSettingsPanels.razor`
- Tests: `PrintCheckTests`

## Database, API and UI changes

- **Database**: none (the paper is part of the Books:Defaults setting).
- **API**: none.
- **UI**: Settings → Book details: Paper (White or Cream). KDP pack: Print file checks list and the paper in the print options field.

## Backward-compatibility risks

| Risk | Mitigation |
| --- | --- |
| A QuestPDF update compresses objects | PrintCheckTests would fail at once and show it |
| KDP changes paper thickness | The numbers sit in one dictionary in PrintSpec |

## Complexity Tracking

None.
