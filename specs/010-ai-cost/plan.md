# Implementation Plan: AI cost and usage (Phase 10, compact)

**Feature folder**: `specs/010-ai-cost` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

## Summary

Cost.EstimateUsd, redraw marks on drawing costs, CostReport in Core shown on Money, and an 80% monthly warning in AiGateway.

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Cost rows | AiGateway.ReserveAsync/CallAsync | estimate kept |
| Alerts | Alert table, Today | 80% warning |
| Money page | Money.razor | report section |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| II. Spending guards | Unchanged; one more warning |
| I. Improve, never rebuild | Existing Money tables stay |

## Files

- `src/BookStudio.Core/Money/Cost.cs`, `CostReport.cs` (new), `SpendRules.cs`
- `src/BookStudio.Infrastructure/Ai/AiGateway.cs`, `Colouring/ColouringGenerator.cs`, migration `AddCostEstimate`
- `src/BookStudio.Web/Components/Pages/Money.razor`
- Tests: `CostReportTests`

## Database, API and UI changes

- **Database**: Costs.EstimateUsd numeric(12,4) null.
- **API**: none.
- **UI**: Money: AI cost report (this month) with four numbers and two tables.

## Backward-compatibility risks

| Risk | Mitigation |
| --- | --- |
| Old rows have no estimate | The report uses the actual cost for them |

## Complexity Tracking

None.
