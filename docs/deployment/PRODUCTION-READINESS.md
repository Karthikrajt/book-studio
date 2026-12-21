# Production readiness report

Written 2026-12-20 at the end of Phase 12 (compact). The app runs on one VPS with Nginx, PostgreSQL and two systemd
services (web and worker); merging to `main` deploys. This report says what is in place and what is still open.

| Area | State | Where |
| --- | --- | --- |
| Database backup | Nightly `pg_dump`, 14 kept, alert on failure, restore tested | `DatabaseBackup`, `docs/BACKUP.md` |
| Files and keys backup | Weekly zip of drawings, PDFs, logo and data-protection keys, 2 kept, alert on failure | `FilesBackup` (Phase 12) |
| Off-server copy | **Open**: manual weekly copy (commands in `docs/BACKUP.md`) plus the provider's VPS snapshot | – |
| Restore test | Database restore tested (task 14); files restore is an unzip, not yet rehearsed on the VPS | `docs/BACKUP.md` |
| Error alerts | A job that uses up its retries adds a Today alert (job name and error type only, never the message) | `FailedJobAlertFilter` |
| AI failures | Provider errors stop the book with "Stopped: …" and an alert; busy errors are retried with backoff | Phase 1, `OpenAiClient`, `AiGateway` |
| Spending | Guards before every paid call, cost reserved under a lock, 80% monthly warning | Phase 1, Phase 10 |
| Duplicate jobs | One long job per book at a time (PostgreSQL advisory lock); publishing runs one at a time | `BookJobLock`, `PublishDue` |
| Rate limits | 429 and 5xx retried (2 s, 8 s, 30 s, at most 60 s wait); `insufficient_quota` is not retried | `OpenAiClient` |
| Migrations | Each phase adds only nullable columns or new tables; the web app applies migrations at start | `Data/Migrations` |
| Secrets | Env file `/etc/bookstudio/bookstudio.env` (0640), GitHub secrets for deploy, AI key encrypted with data protection and shown only as its last 4 characters; never logged | `CLAUDE.md` rule 6 |
| Sign-in | Two accounts at most, TOTP required, no sign-up | `Auth` |
| HTTPS | Let's Encrypt IP certificate renewed twice a day by cron | `deploy/setup-vps.sh` |
| Monitoring | `/health`, `/health/ready` (database and worker) and `/version`; uptime check every 15 minutes from GitHub Actions opens an issue assigned to the owner when the site, database, worker or HTTPS certificate has a problem, and closes it when fixed; Hangfire dashboard at `/jobs` for the owner only | `Program.cs`, `.github/workflows/uptime.yml` |

## Migration safety checklist (for every pull request that adds a migration)

1. Only add nullable columns, columns with defaults, or new tables. Never drop or rename in the same release.
2. Run `dotnet ef migrations script` and read the SQL.
3. Take a manual backup (`nightly-backup` → Trigger now) before merging.
4. After the deploy, open `/version` and one book to check the app started.

## Still open

- Automatic off-server backup copy (needs a cloud folder and its key).
- Push notifications for alerts (alerts show on Today only).
