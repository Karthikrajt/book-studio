# Implementation Plan: UI/UX final pass (Phase 11, compact)

**Feature folder**: `specs/011-ui-pass` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

## Summary

VersionDiff in Core and a richer Versions card on the book page.

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Book page | BookDetail.razor | Versions card |
| Versions | BookVersion.CopyAsNext | unchanged |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | One card changes |
| VII. Phone first | One line per version, small text |

## Files

- `src/BookStudio.Core/Books/VersionDiff.cs` (new)
- `src/BookStudio.Web/Components/Pages/Books/BookDetail.razor`
- Tests: `VersionDiffTests`

## Database, API and UI changes

- **Database**: none.
- **API**: none.
- **UI**: Book page: what changed under each version and a link to older interior PDFs.

## Backward-compatibility risks

| Risk | Mitigation |
| --- | --- |
| Long lists on big books | Page numbers are joined on one line |

## Complexity Tracking

None.
