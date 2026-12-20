# Feature Specification: UI/UX final pass (Phase 11, compact)

**Feature folder**: `specs/011-ui-pass`

**Created**: 2026-12-20

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

**Input**: Phase 11 of docs/IMPLEMENTATION-ROADMAP.md, in a compact form.

## Why

Phases 5 to 10 each added their screens in the storybook design: drawing progress on the book page, the page history and group redraw at Gate 2, the quality report, print checks, the publishing zip and history, and the cost report. What remained from the roadmap's list was version comparison: the book page listed versions with only a note.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – I can see what changed between versions (Priority: P1)

The book page's Versions card says, for each version, what changed from the one before (new drawings, words, locks, cover) and links to older versions' interior PDFs.

**Independent Test**: VersionDiff names changed drawings, words, locks and cover; an unchanged copy says so.

## Requirements *(mandatory)*

- **FR-001**: Working screens MUST be kept; only the Versions card changes.
- **FR-002**: Older versions' files MUST stay readable (never overwritten).

## Success Criteria *(mandatory)*

- **SC-001**: dotnet build and dotnet test pass.

## Assumptions and scope

- Error messages already use the shared Notice component and the 'Stopped:' status line; no change needed.
- A side-by-side picture comparison exists in the page editor (Phase 5), so the book page only lists the changes.
