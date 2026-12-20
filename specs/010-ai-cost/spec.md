# Feature Specification: AI cost and usage (Phase 10, compact)

**Feature folder**: `specs/010-ai-cost`

**Created**: 2026-12-20

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

**Input**: Phase 10 of docs/IMPLEMENTATION-ROADMAP.md, in a compact form.

## Why

Every paid call already writes a Cost row before its result is used, with the reservation from Phase 1, and the spending guards stop paid AI at the monthly and per-book limits (the per-book limit is the existing 'approve this expensive step' prompt). Missing were the estimate next to the actual cost, a breakdown by step and model, the cost of redraws, the average cost of a published book, and an early warning before the monthly limit.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – I see where the money goes (Priority: P1)

Money shows an AI cost report for the month: actual against the estimate, by step (page list, line art, vision check, cover, redraws...) and by model, redraw costs, and the average AI cost of a published book.

**Independent Test**: Purposes group into steps; redraws are counted; the per-published-book average uses only published books.

### User Story 2 – I'm warned before the limit (Priority: P1)

When this month's spending passes 80% of the monthly limit, one warning appears on Today.

**Independent Test**: Two ₹90 calls against a ₹200 limit give one warning; the estimate is stored on every Cost row.

## Requirements *(mandatory)*

- **FR-001**: Cost.EstimateUsd MUST be written at reservation (before the call).
- **FR-002**: Drawing costs MUST mark automatic and owner redraws in their purpose.
- **FR-003**: The 80% warning MUST be raised at most once a month.
- **FR-004**: Spending guards stay unchanged (hard rule 2).

## Success Criteria *(mandatory)*

- **SC-001**: Money shows the report.
- **SC-002**: One nullable column added (migration AddCostEstimate).
- **SC-003**: dotnet build and dotnet test pass.

## Assumptions and scope

- Real image costs come from the provider's usage numbers already; a separate provider comparison screen is left out (one provider is in use).
- The per-book limit's OK button is the expensive-step approval; no second prompt was added.
- Expected AI cost: nothing new.
