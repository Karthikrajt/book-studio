# Feature Specification: Quality validation engine (Phase 8, compact)

**Feature folder**: `specs/008-quality-report`

**Created**: 2026-12-20

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

**Input**: Phase 8 of docs/IMPLEMENTATION-ROADMAP.md, in a compact form.

## Why

Each page already has automatic checks (line-art checks, the vision check, safety and repeat checks) and failed image checks are redrawn automatically. What was missing was one view of the whole version, deterministic book-level checks (missing pages, the same picture twice, the same subject twice, soft pictures, print files), and a way for the owner to accept a check they disagree with, with a record of why.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – I see one quality report at Gate 2 (Priority: P1)

Gate 2 shows a Quality report card: Pass, Warning or Failed overall, the counts, and each item with a link to its page.

**Independent Test**: A book with a missing drawing and a failed print check is Failed; repeats and soft pictures are Warnings; a clean book passes.

### User Story 2 – I can accept a check I disagree with (Priority: P1)

In the page editor, a failed check has a note box and Accept as it is. The page is no longer flagged, the report shows it as a Warning with my note, and a HumanEdit records it. Safety checks can't be accepted.

**Independent Test**: Accepting without a note is refused; with a note the page isn't flagged and the HumanEdit exists; Safe subject can't be accepted.

## Requirements *(mandatory)*

- **FR-001**: The report MUST be built without any AI call (free).
- **FR-002**: Duplicate pictures MUST be found by SHA-256 of the stored file.
- **FR-003**: An override MUST need a note, MUST be logged as a HumanEdit and MUST NOT be possible for safety checks (hard rule 5).
- **FR-004**: A redraw makes fresh checks, so an override never carries over to a new drawing.

## Success Criteria *(mandatory)*

- **SC-001**: Gate 2 shows the report.
- **SC-002**: No migration (overrides live in the page checks' JSON).
- **SC-003**: dotnet build and dotnet test pass.

## Assumptions and scope

- The AI checks the roadmap names (character consistency, style, objects) are the existing vision check per page; no new paid check is added.
- Regenerating from the report is done through the existing page links and group redraw (Phase 5).
- Expected AI cost: nothing new.
