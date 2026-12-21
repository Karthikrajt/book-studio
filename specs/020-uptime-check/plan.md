# Plan: Uptime check and browser walk-through

- **Web**: `/health/ready` in `Program.cs`: `CanConnectAsync`, then a Hangfire server heartbeat in the last 2 minutes.
- **CI**: `.github/workflows/uptime.yml` (cron at :07, :22, :37, :52), `curl` with normal certificate checks,
  `openssl` for the certificate end date (alert under 48 hours), `gh issue` with label `uptime`.
- **Docs**: production readiness, roadmap, walk-through report.
