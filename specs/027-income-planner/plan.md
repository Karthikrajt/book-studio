# Implementation Plan: Income planner

**Status**: Approved with the spec on 25 December 2026.

## What is reused

| Need | Reused | Change |
| --- | --- | --- |
| Store rules | `StoreRule`, `bookstudio.json` | a `Fees` section per store |
| Products and prices per book type | `ListingBuilder.Products`, `BookDefaults` | made callable by the planner |
| Page counts | `PrintSpec`, `StoryRules`, `ComicRules`, `PdfInspector` | none |
| AI cost of a book | `CostEstimator` | the choice of estimate moves from the Gate 1 screen into it |
| Starting a book | `BookWorkflow.CreateIdeaAsync` | none |
| Weekly job, lock, alerts | Hangfire, `BookJobLock`, `Alert` | one recurring job |

## New parts

- `Core/Publishing/StoreFees.cs`: fees and `SaleProfit`, the sum for one copy.
- `Core/Planning`: `BookProposal` (entity), `IncomeRules` (advice from sales), `Occasion` (festival dates).
- `Infrastructure/Planning`: `ProfitCalculator`, `IncomePlanner`.
- `Web`: `/ideas/planner`, a profit table on Gates 1 and 3, a card on Today, a link on Ideas.

## Database

One additive migration: table `BookProposals`. The previous release ignores it.

## Constitution check

| Principle | How |
| --- | --- |
| I | Extends existing services; one new table because a proposal is not yet a book |
| II | Gates unchanged; a proposal only creates an idea |
| III | One guarded call through `AiGateway` |
| IV | Prompt is data; the answer is checked |
| V | `ContentSafety` checks each proposal |
| VI | Fees, festivals and limits are configuration |

## Risks

| Risk | Mitigation |
| --- | --- |
| A store changes its fees | Configuration, with the date checked beside it |
| A double tap or two jobs | The proposal is claimed in one database step; planning holds a lock |
| Moving festivals after 2027 are missing | The planner page says how far the dates go |
