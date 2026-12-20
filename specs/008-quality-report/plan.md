# Implementation Plan: Quality validation engine (Phase 8, compact)

**Feature folder**: `specs/008-quality-report` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

## Summary

QualityReport in Core builds Pass, Warning and Failed items from pages, drawing facts and print checks; QualityReporter in Infrastructure reads the files; DraftEditor.OverrideCheckAsync records the owner's acceptance.

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Page checks | Page.Checks (jsonb) | Overridden and OverrideNote fields |
| Print checks | PrintChecker (Phase 7) | print files section |
| Audit | HumanEdit | override record |
| Gate 2 | GateDraft.razor, PageEditor.razor | report card, accept button |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Existing checks stay; the report only reads them |
| V. Safety | Safety checks can't be overridden |
| III. Gates | The report informs Gate 2, it doesn't approve anything |

## Files

- `src/BookStudio.Core/Books/QualityReport.cs` (new), `Page.cs`
- `src/BookStudio.Infrastructure/Books/QualityReporter.cs` (new), `DraftEditor.cs`
- `src/BookStudio.Web/.../GateDraft.razor`, `PageEditor.razor`
- Tests: `QualityReportTests`

## Database, API and UI changes

- **Database**: none (two fields added to the page check JSON).
- **API**: none.
- **UI**: Gate 2: Quality report card. Page editor: note box and Accept as it is on each failed check that can be accepted.

## Backward-compatibility risks

| Risk | Mitigation |
| --- | --- |
| Reading every drawing to hash it is slow on big books | Files are small PNGs on local disk; the report is built on demand |
| Override hides a real problem | Needs a note, is logged, shown as a Warning, never for safety |

## Complexity Tracking

None.
