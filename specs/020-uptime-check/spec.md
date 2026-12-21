# Feature Specification: Uptime check and browser walk-through

**Feature folder**: `specs/020-uptime-check`

**Created**: 2026-12-21

**Status**: Approved 2026-12-21 (the owner said "other tech things"), built

## Why

Alerts only show on the Today screen, so if the site is down the owner never hears about it. The IP-address HTTPS
certificate lasts 6 days; if its renewal breaks, the site stops working within days. The newer screens had only been
checked by build and tests.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – I hear when the site is down (Priority: P1)

Every 15 minutes a GitHub Actions job checks the site. If the site, the database, the night worker or the
certificate has a problem for three tries in a row (a minute apart), an issue "Book Studio is down" is opened and
assigned to the owner, so GitHub notifies them by email and in the GitHub phone app. When the site is fine again the
issue is closed with a comment.

**Independent Test**: Run the workflow by hand (Actions → Uptime check → Run workflow); with the worker stopped,
`/health/ready` answers "worker down" (503).

### User Story 2 – The app works in a real browser (Priority: P1)

**Independent Test**: [walk-through report](../../docs/architecture/BROWSER-WALKTHROUGH.md).

## Requirements *(mandatory)*

- **FR-001**: The server address MUST NOT appear in logs or issues (the repository is public).
- **FR-002**: `/health/ready` says only "ok", "database down" or "worker down".
- **FR-003**: No paid service: GitHub Actions is free for public repositories.

## Assumptions and scope

- GitHub turns off scheduled workflows after 60 days without any commit; a commit or a manual run turns it back on.
- The check runs from GitHub's servers, so it also catches network or certificate problems a server-side check can't.
