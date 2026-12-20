# Feature Specification: Production readiness (Phase 12, compact)

**Feature folder**: `specs/012-production-readiness`

**Created**: 2026-12-20

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

**Input**: Phase 12 of docs/IMPLEMENTATION-ROADMAP.md, in a compact form.

## Why

The database had a nightly backup with a tested restore, and Phase 1 added retries, the per-book job lock and cost reservation. The drawings, PDFs and data-protection keys had no backup of their own, a job that failed for good was only visible in the job dashboard, and there was no single readiness report.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – My drawings and keys are backed up (Priority: P1)

Every Sunday the worker zips the book files and the data-protection keys next to the database dumps, keeps the newest 2, and warns on Today if it fails. docs/BACKUP.md shows how to copy them off the server and restore them.

**Independent Test**: The zip holds files/ and keys/, skips half-written files, and only the newest 2 are kept.

### User Story 2 – I hear about failed jobs (Priority: P1)

A background job that has used up its retries adds a warning on Today with the job's name and error type.

**Independent Test**: The alert text names the job and the error type, never the error message.

### User Story 3 – I know what's ready and what's open (Priority: P2)

docs/deployment/PRODUCTION-READINESS.md lists backups, alerts, retries, duplicate-job prevention, migrations, secrets and what's still open.

**Independent Test**: Document review.

## Requirements *(mandatory)*

- **FR-001**: Backups MUST include the data-protection keys.
- **FR-002**: Alerts MUST NOT include error messages (they may hold provider details or secrets, hard rule 6).
- **FR-003**: The alert filter MUST never break the job queue.

## Success Criteria *(mandatory)*

- **SC-001**: dotnet build and dotnet test pass.
- **SC-002**: No new package (System.IO.Compression is part of .NET).

## Assumptions and scope

- Automatic off-server copies need a cloud account and key the owner hasn't chosen; the manual copy and the provider snapshot cover it for now.
- The zip is written on the same disk; 2 copies are kept to save space on the 50 GB VPS.
