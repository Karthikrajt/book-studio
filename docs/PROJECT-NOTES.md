# Project notes: decisions so far

These are the decisions from the planning chat, for anyone (or any Claude Code session) picking up the work. `CLAUDE.md` holds the rules; this file holds the reasons and the plan.

## Links

- Full project plan (doc): https://claude.ai/artifact/6kqKauF4xBEcJh8xxWM2Js
- UI design, 13 phone screens and 5 web screens: https://claude.ai/artifact/1reEEnyxh9kcJRUgTqM5hD

## Decisions

| Topic | Decision | Why |
| --- | --- | --- |
| Goal | 1–2 books a day across all stores, every one approved by the owner | Volume through several stores, not just KDP |
| First books | Colouring books (KDP paperback + Etsy printable PDF), then picture stories | Easiest to make and check |
| KDP limit | 2 new titles per format per week (since 21 Sep 2026) | Amazon's cap; the scheduler must respect it |
| Other stores | Etsy, Google Play Books, Draft2Digital (Apple, Kobo), Gumroad | Reach 1–2 releases a day |
| AI rules | Disclose AI use everywhere; owner edits every book | Draft2Digital and Kobo reject fully AI books |
| Budget | ₹15,000 a month in total; plan spends about ₹11,450 | Owner's limit |
| AI spend limit | ₹9,500 a month; ₹150 per colouring book, ₹300 per story book | Stay inside the budget |
| AI models | Paid APIs (no GPU available): cheap image model for line art, better model for covers and story art, cheap text model | Owner has no laptop or GPU |
| Hosting | One Square Brothers VPS, Lite-IN plan (2 vCPU, 4 GB RAM, 50 GB, India, Ubuntu 24.04), running web, worker and database | Cheaper than Hostinger's VPS; shared hosting can't run long jobs |
| Address | No domain name: the site is reached at `https://<server IP>` with a Let's Encrypt IP-address certificate (6-day, renewed automatically) | Only the owner uses it. `setup-vps.sh --domain` still works if a name is wanted later |
| Building | Claude Code from the phone; one small task per pull request | Owner works from a phone |
| KDP upload | App builds a copy-ready "upload pack"; owner pastes it into KDP and presses Publish | KDP has no upload API |

## Phase 1 tasks (one Claude Code session each)

1. [x] Solution skeleton, status rules, CI (branch `task-1-skeleton`)
2. [ ] VPS setup script and deploy pipeline; test page live at the server's IP with HTTPS
3. [ ] Login with 2-factor; only the owner can sign in
4. [ ] Data model and migrations (books, versions, pages, assets, approvals, jobs, costs)
5. [ ] Job queue, cost tracking and the monthly spend guard
6. [ ] AI interfaces with real and fake clients
7. [ ] Idea Studio and the Gate 1 screen
8. [ ] Colouring generator: page list, line art, clean-up
9. [ ] Quality checks for colouring pages
10. [ ] Print PDF (8.5 × 11 in, blank backs) and cover
11. [ ] Gate 2 review: page flip, redo with a note, lock page
12. [ ] Listing builder and the Gate 3 screen
13. [ ] KDP listing pack and Etsy draft listing
14. [ ] Nightly backup

## Notes from task 1

- NuGet was blocked in the environment that built task 1, so the web project and the xUnit tests were first built by GitHub Actions. Check the CI result on the pull request.
- The Worker uses the ASP.NET Core shared framework for hosting, so it needs no extra package.

## Notes from task 2

- The VPS must run Ubuntu 24.04 or newer: its own packages have the .NET 10 runtime (`aspnetcore-runtime-10.0`), so security updates come through `unattended-upgrades`. Releases are framework-dependent, not self-contained.
- `deploy/setup-vps.sh` sets up the server once; `docs/DEPLOY.md` has the phone steps (script, three GitHub secrets).
- Without `--domain`, the site uses the server's IP with a 6-day Let's Encrypt IP certificate. Ubuntu's certbot is too old for that, so certbot 5.4+ is installed from PyPI in `/opt/certbot` and renewed by `/etc/cron.d/certbot-renew` twice a day.
- GitHub Actions signs in as a `deploy` user that may only run `/usr/local/bin/bookstudio-deploy`. The apps run as `bookstudio` and can't change their own code.
- A failed health check after a deploy rolls back to the previous release automatically.
- PostgreSQL is installed and an empty `bookstudio` database is created; its connection string is in `/etc/bookstudio/bookstudio.env` as `ConnectionStrings__Default`. Task 4 adds migrations; they will need a step in the deploy.
- Data-protection keys are kept in `/var/bookstudio/keys`, so the task 3 sign-in survives deploys.
- `/version` shows the running commit.
- The GitHub repository is public. That's fine as long as no secret is ever committed.
