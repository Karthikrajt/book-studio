# Feature Specification: Architecture and technical foundation (Phase 1)

**Feature folder**: `specs/001-architecture-foundation`

**Created**: 2026-12-20

**Status**: Draft – waiting for the owner's approval

**Input**: Phase 1 of the owner's upgrade brief: "Strengthen the existing architecture without introducing
unnecessary complexity", based on the findings in `docs/architecture/PHASE-0-REPORT.md` (section G).

## User Scenarios & Testing *(mandatory)*

### User Story 1 – A passing AI hiccup doesn't stop my book (Priority: P1)

When the AI service is briefly busy (rate limit, server error, a slow answer), the app waits and tries again a few
times by itself. Only a real refusal (wrong key, wrong model, a blocked prompt) stops the book with the reason.

**Why this priority**: today one short error on page 17 of 30 stops the whole book until the owner restarts it.

**Independent Test**: with a fake image model that fails twice with "busy" and then works, a book still reaches
Gate 2, and only the successful call is charged.

**Acceptance Scenarios**:

1. **Given** a drawing call that answers 429 twice then succeeds, **When** the book is generated, **Then** it reaches
   `DraftReady` without the owner doing anything, and one cost row is recorded for that page.
2. **Given** a call that answers 401 (bad key), **When** the book is generated, **Then** it stops at once with
   "Stopped: …" and an alert, exactly as today.
3. **Given** a call that keeps answering 503, **When** the retries are used up, **Then** the book stops with the
   provider's reason, and the note says the service was busy.

---

### User Story 2 – Two books can be made at the same time (Priority: P2)

If I approve two ideas in a row, both books are drawn side by side (the worker runs 2 jobs), instead of the second
waiting for the first and possibly failing with a lock time-out.

**Independent Test**: two `Generate` jobs for different books run together; two for the same book do not.

**Acceptance Scenarios**:

1. **Given** two approved books, **When** both jobs start, **Then** neither waits for the other.
2. **Given** the same book queued twice, **When** both jobs start, **Then** the second waits or exits without drawing
   anything twice.

---

### User Story 3 – The spending limits can't be overshot by parallel jobs (Priority: P2)

Every paid call reserves its estimated cost before it runs, so two jobs at once can't both slip under the limit, and
a crash after a call never loses the cost.

**Acceptance Scenarios**:

1. **Given** ₹10 left in the month and two jobs each wanting ₹8, **When** they run together, **Then** only one call
   goes ahead and the other stops with the usual "limit reached" alert.
2. **Given** a call that fails (nothing charged), **When** it ends, **Then** its reservation no longer counts towards
   spending.
3. **Given** a call that succeeds, **When** it ends, **Then** the cost row holds the actual cost reported, as today.

---

### User Story 4 – Problems are easy to trace (Priority: P3)

Every log line from a book job names the book and the job, and the docs match the code.

**Acceptance Scenarios**:

1. **Given** a failed job, **When** the owner (or Claude) reads the worker log, **Then** each line shows the book id.
2. **Given** `README.md` and `CLAUDE.md`, **When** compared with the code, **Then** they describe the real projects,
   image library and number of accounts.

### Edge Cases

- The provider sends `Retry-After`: wait that long, but never more than a set maximum.
- A retry would cross the spending limit: the guard is checked for each attempt's reservation, not once.
- The owner cancels or the worker restarts mid-retry: Hangfire's own retry runs the job again; drawn pages are not
  redrawn (already true: only pages without a drawing are drawn).
- The fake models never retry or wait (tests stay fast).

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `AiServiceException` MUST say whether an error is short-lived (429, 500, 502, 503, 504, time-out,
  network error) or permanent (anything else).
- **FR-002**: `OpenAiClient` MUST retry short-lived errors up to a configured number of times (default 3) with
  growing waits (default 2 s, 8 s, 30 s, or `Retry-After` when given, capped at 60 s).
- **FR-003**: The retry count and waits MUST be configuration (`Ai:OpenAi:Retries`), not constants.
- **FR-004**: Long book jobs (`Generate`, `RedoPages`, `PrepareIdea`, `DrawCoverOption`) MUST be locked per book, not
  per job type.
- **FR-005**: `AiGateway` MUST write a reserved cost row (the estimate) before each paid call, inside the same
  database lock as the spending check, then update it to the actual cost, or to zero if the call failed.
- **FR-006**: Reserved rows MUST count towards the monthly and per-book totals while the call runs.
- **FR-007**: Book jobs MUST log inside a scope that carries the book id and job name. No secret is ever logged.
- **FR-008**: `README.md` and `CLAUDE.md` MUST be corrected where they disagree with the code.
- **FR-009**: Existing behaviour stays: permanent errors stop the book with the reason and an alert; spending messages
  and alerts are unchanged; all existing tests pass unchanged.

### Key Entities

- **Cost** (existing): reused for the reservation. Whether a "reserved" marker needs a new column is decided in the
  plan (preferred: no schema change).
- **AiServiceException** (existing): gains a "short-lived" flag.

## Success Criteria *(mandatory)*

- **SC-001**: A book survives up to 3 short-lived errors on any one call without the owner's help.
- **SC-002**: Two books generate in parallel; the same book never runs two generation jobs at once.
- **SC-003**: Parallel jobs never push recorded spending past the monthly limit.
- **SC-004**: `dotnet build` and `dotnet test` pass; new tests cover FR-001 to FR-006.
- **SC-005**: No new NuGet package, interface or table.

## Assumptions

- Expected AI cost of this phase: ₹0 extra per book (retries of failed calls are not charged by the provider).
- No UI change except the stop note wording for "busy" errors.
- Out of scope (later phases): structured prompts, file backups, monitoring service, cost per asset.
