# Tasks: Architecture and technical foundation (Phase 1)

**Input**: [spec.md](spec.md), [plan.md](plan.md) | **Status**: Draft – do not start before the owner approves Phase 1

Format: `[ID] [P?] [Story] Description` – `[P]` can run in parallel (different files).

## Pull request 1 – AI retries (US1)

- [ ] T001 [US1] Test first: `OpenAiClientTests` cases for 429 then success, 503 × 4, time-out, 401, `Retry-After`
- [ ] T002 [US1] Add `Transient` to `src/BookStudio.Core/Ai/AiServiceException.cs`
- [ ] T003 [US1] Add retry settings to `AiOptions.cs` and defaults to `src/bookstudio.json`
- [ ] T004 [US1] Retry loop with capped waits in `OpenAiClient.SendAsync`; classify transient errors
- [ ] T005 [US1] Busy wording in `ColouringGenerator.StoppedNote`; `AiFailureTests` for survive / stop
- [ ] T006 [US1] Document retries in `docs/AI-AND-STORES.md`

## Pull request 2 – Cost reservation (US3)

- [ ] T007 [US3] Tests first in `AiGatewayTests`: reservation counts, failure releases, parallel calls can't overshoot
- [ ] T008 [US3] `AiGateway`: advisory lock around check + reserve; settle after the call; release on exception
- [ ] T009 [US3] Settle stale reservations (> 1 hour) at the next guard check; test it

## Pull request 3 – Per-book job locks and log scopes (US2, US4)

- [ ] T010 [US2] Test first: `tests/BookStudio.Tests/Jobs/BookJobLockTests.cs`
- [ ] T011 [US2] Per-book lock in `BookJobs` (Hangfire resource form, or advisory lock fallback)
- [ ] T012 [P] [US4] `BeginScope` with book id and job name in each `BookJobs` method

## Pull request 4 – Docs (US4)

- [ ] T013 [P] [US4] Correct `README.md` project table and `CLAUDE.md` (StbImageSharp, up to 2 accounts)
- [ ] T014 [US4] Update `docs/IMPLEMENTATION-ROADMAP.md`: files, tests, known issues, next phase

## Done when

- [ ] `dotnet build` and `dotnet test` pass on every pull request (CI)
- [ ] Every acceptance scenario in the spec has a passing test
- [ ] No new package, interface or table (or the optional `Costs.Reserved` column, if the owner chose it)
