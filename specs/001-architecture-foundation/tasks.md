# Tasks: Architecture and technical foundation (Phase 1)

**Input**: [spec.md](spec.md), [plan.md](plan.md) | **Status**: Approved 2026-12-20, all tasks done

Format: `[ID] [P?] [Story] Description` – `[P]` can run in parallel (different files).

## Part 1 – AI retries (US1)

- [x] T001 [US1] Test first: `OpenAiClientTests` cases for 429 then success, 503 × 4, time-out, 401, `Retry-After`
- [x] T002 [US1] Add `Transient` to `src/BookStudio.Core/Ai/AiServiceException.cs`
- [x] T003 [US1] Add retry settings to `AiOptions.cs` and defaults to `src/bookstudio.json`
- [x] T004 [US1] Retry loop with capped waits in `OpenAiClient.SendAsync`; classify transient errors
- [x] T005 [US1] Busy wording in `ColouringGenerator.StoppedNote`; `AiFailureTests` for survive / stop
- [x] T006 [US1] Document retries in `docs/AI-AND-STORES.md`

## Part 2 – Cost reservation (US3)

- [x] T007 [US3] Tests first in `AiGatewayTests`: reservation counts, failure releases, parallel calls can't overshoot
- [x] T008 [US3] `AiGateway`: advisory lock around check + reserve; settle after the call; release on exception
- [x] T009 [US3] Stale reservations are kept as estimates (decision during build: the provider may have charged them); documented

## Part 3 – Per-book job locks and log scopes (US2, US4)

- [x] T010 [US2] Test first: `tests/BookStudio.Tests/Jobs/BookJobLockTests.cs`
- [x] T011 [US2] Per-book lock in `BookJobs` (Hangfire resource form, or advisory lock fallback)
- [x] T012 [P] [US4] `BeginScope` with book id and job name in each `BookJobs` method

## Part 4 – Docs (US4)

- [x] T013 [P] [US4] Correct `README.md` project table and `CLAUDE.md` (StbImageSharp, up to 2 accounts)
- [x] T014 [US4] Update `docs/IMPLEMENTATION-ROADMAP.md`: files, tests, known issues, next phase

## Done when

- [x] `dotnet build` and `dotnet test` pass on every pull request (CI)
- [x] Every acceptance scenario in the spec has a passing test
- [x] No new package, interface or table (or the optional `Costs.Reserved` column, if the owner chose it)
