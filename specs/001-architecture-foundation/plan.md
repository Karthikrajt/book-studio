# Implementation Plan: Architecture and technical foundation (Phase 1)

**Feature folder**: `specs/001-architecture-foundation` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Status**: Approved 2026-12-20 and built (see "Changes from the plan" in the roadmap).

## Summary

Make the existing pipeline reliable without changing its shape: retry short-lived AI errors in `OpenAiClient`,
lock book jobs per book, reserve the cost in `AiGateway` before each paid call, add log scopes to book jobs, and
correct the docs. No new interfaces, tables or packages.

## Technical Context

**Language/Version**: C# on .NET 10 (nullable, warnings as errors)
**Primary Dependencies**: ASP.NET Core Blazor, EF Core + Npgsql, Hangfire 1.8.25 (PostgreSQL storage)
**Storage**: PostgreSQL; files through `IFileStore`
**Testing**: xUnit with fakes and a throw-away PostgreSQL (`TEST_DATABASE`)
**Target Platform**: one Ubuntu 24.04 VPS, systemd web + worker
**Project Type**: web app + worker
**Constraints**: owner reviews on a phone; merge to `main` deploys; no paid calls in tests

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Error type | `Core/Ai/AiServiceException` | add `bool Transient` (default false) |
| Provider HTTP | `Infrastructure/Ai/OpenAi/OpenAiClient.SendAsync` | retry loop around the send |
| Retry settings | `Infrastructure/Ai/AiOptions` (`OpenAi` section) | add `Retries`, `RetryDelaysSeconds`, `MaxRetryWaitSeconds` |
| Spending guard | `Infrastructure/Ai/AiGateway` | reserve → call → settle, under one PostgreSQL advisory lock |
| Cost record | `Core/Money/Cost` | no new column: a reservation is a normal row whose `Purpose` ends in " (reserved)" until settled. If review prefers a clear flag, add `Cost.Reserved bool default false` (additive migration) |
| Job locks | `Infrastructure/Jobs/BookJobs` | per-book lock (see below) |
| Stop note | `ColouringGenerator.StopAsync`, `ListingBuilder` | wording for busy errors only |
| Logging | `ILogger<T>` already injected | `logger.BeginScope` with `BookId` and job name in `BookJobs` |

**Per-book lock.** Hangfire's `[DisableConcurrentExecution(timeout)]` locks on the job's type and method name, so
every book shares one lock. First choice: Hangfire's attribute form that takes a resource name with the job's
arguments (to confirm in Hangfire 1.8.25 with a test). Fallback: a PostgreSQL advisory lock keyed on the book id,
taken at the start of each long `BookJobs` method (no package needed). Either way, a test proves two books run
together and one book does not.

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Only existing classes change; no new interface, service, table or package |
| II. Three gates | No status rule changes; `BookStatusRulesTests` untouched and passing |
| III. Spending | Guard becomes stricter (reservation); the Cost row now exists *before* the call |
| IV. AI behind interfaces | Retries live inside the provider client; interfaces unchanged; fakes don't retry |
| V. Content | Untouched |
| VI. Configuration | Retry numbers are configuration in `bookstudio.json` |
| VII. Secrets | Log scopes carry ids only; error text is the provider's message, which never holds the key |

## Files

**Modified**

- `src/BookStudio.Core/Ai/AiServiceException.cs` – `Transient` flag
- `src/BookStudio.Infrastructure/Ai/AiOptions.cs` – retry settings
- `src/BookStudio.Infrastructure/Ai/OpenAi/OpenAiClient.cs` – retry loop, `Retry-After`, transient classification
- `src/BookStudio.Infrastructure/Ai/AiGateway.cs` – advisory lock, reserve, settle, release on failure
- `src/BookStudio.Infrastructure/Jobs/BookJobs.cs` – per-book lock, log scopes
- `src/BookStudio.Infrastructure/Colouring/ColouringGenerator.cs` – busy wording in `StoppedNote` only
- `src/bookstudio.json` – default retry settings
- `README.md`, `CLAUDE.md` (stack: StbImageSharp; accounts: up to 2), `docs/AI-AND-STORES.md` (retries)
- `docs/IMPLEMENTATION-ROADMAP.md` – phase record

**Tests (modified or new)**

- `tests/BookStudio.Tests/Ai/OpenAiClientTests.cs` – 429/503/time-out retried; 401 not; `Retry-After` honoured
  (fake `HttpMessageHandler`, zero-length waits in tests)
- `tests/BookStudio.Tests/Ai/AiGatewayTests.cs` – reservation counts, failed call releases, parallel calls can't
  overshoot
- `tests/BookStudio.Tests/Ai/AiFailureTests.cs` – book survives transient failures; permanent still stops
- `tests/BookStudio.Tests/Jobs/BookJobLockTests.cs` (new) – two books in parallel, same book serialised

**Created**: only the test file above. **Deleted**: none.

## Database, API and UI changes

- **Database**: none planned. Optional additive column `Costs.Reserved boolean not null default false` only if the
  owner prefers it at review; safe for the previous release.
- **API**: none. **UI**: the stop note for busy errors reads "Stopped: the AI service was busy after 3 tries (…)".

## Backward-compatibility risks

| Risk | Mitigation |
| --- | --- |
| Retries make a job last longer | Waits are capped; job timeouts (1 h) are far above the worst case (~3 × 60 s per call) |
| A reservation left behind by a crash | Rows still " (reserved)" older than 1 hour are settled to zero at the next guard check |
| Advisory lock held across a slow call | The lock covers only check + reserve, not the call itself |
| Existing cost reports | Settled rows look exactly like today's rows |

## Complexity Tracking

None: no exceptions to the constitution.
