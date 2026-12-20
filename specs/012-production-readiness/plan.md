# Implementation Plan: Production readiness (Phase 12, compact)

**Feature folder**: `specs/012-production-readiness` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

## Summary

FilesBackup weekly job, FailedJobAlertFilter in the worker, BACKUP.md and a production-readiness report.

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Backups | DatabaseBackup, BackupOptions | KeepFiles; same folder |
| Alerts | Alert table, Today | failed jobs |
| Worker | Program.cs recurring jobs | weekly-files-backup |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| Secrets | Alerts carry no error text |
| I. Improve, never rebuild | Nightly database backup unchanged |

## Files

- `src/BookStudio.Infrastructure/Backup/FilesBackup.cs` (new), `DatabaseBackup.cs`
- `src/BookStudio.Infrastructure/Jobs/FailedJobAlertFilter.cs` (new), `BookJobs.cs`
- `src/BookStudio.Worker/Program.cs`
- `docs/BACKUP.md`, `docs/deployment/PRODUCTION-READINESS.md` (new)
- Tests: `ProductionReadinessTests`

## Database, API and UI changes

- **Database**: none.
- **API**: none.
- **UI**: Today shows the new warnings (existing alert list).

## Backward-compatibility risks

| Risk | Mitigation |
| --- | --- |
| The files zip grows large | 2 kept; PNG and PDF are stored without recompression |
| Disk fills up | Readiness report lists an uptime check and off-server copy as open |

## Complexity Tracking

None.
