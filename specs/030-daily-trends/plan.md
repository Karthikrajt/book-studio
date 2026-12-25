# Implementation Plan: Daily trend books

**Status**: Waiting for the owner's approval, with the spec.

## What is reused

| Need | Reused | Change |
| --- | --- | --- |
| Web search with the pages it opened | `AiGateway.PromptJsonAsync(webSearch, checkSources)`, as in `HistoryResearcher` | none |
| A suggestion with buyer, reason, risk | `BookProposal` | a source and the trend's details |
| Titles to avoid, slot check, profit, one plan at a time | `IncomePlanner`, `Publisher.NextFreeSlotAsync`, `ProfitCalculator`, `BookJobLock` | shared parts made callable |
| Starting a book at Gate 1 | `BookWorkflow.CreateIdeaAsync` | none |
| Daily job, alerts, morning summary | Hangfire, `Alert`, `BookJobs.MorningSummary` | one recurring job |
| Safe words | `ContentSafety` | event names added |

## New parts

- `Core/Planning/TrendRules.cs`: the rules for a topic (pages, weeks left, repeats, pause), without AI, and `TrendOptions`.
- `Infrastructure/Planning/TrendFinder.cs`: the search, the choice, starting the book.
- Prompt `trend.find`. `PlannerJobs.FindTrend`, at 00:30 UTC (6:00 AM India), without Hangfire retries.
- Web: `/ideas/daily`; a "Why this topic" card on `GateIdea`; a link on Ideas; a mark on Today.

## Database

One additive migration: `BookProposals.Source` (default Planner), `BookProposals.TrendJson` (nullable), and a table `TrendRuns`
with one row per day (unique date, result, reason, cost). The unique date is what stops a day being paid for twice. The
previous release ignores all three.

## Parts (one pull request each)

1. Find and show: search, rules, Daily ideas page with "Find one now". It saves suggestions only and starts no book.
2. By itself: the daily job, the book at Gate 1, the "Why this topic" card, pause after 7 rejections.
3. Learn: approved, rejected and sold daily books are told to the search; the 30-day summary.

Between 1 and 2 the owner looks at one week of real topics.

## Constitution check

| Principle | How |
| --- | --- |
| I | Extends the planner; one new table because a day without a book must be recorded too |
| II | Gates unchanged; the job creates ideas only. No amendment needed |
| III | Guarded calls through `AiGateway`; cost stated in the spec; fakes in tests |
| IV | Stored prompt; the answer is checked, and a page counts only when it was opened |
| V | Topics only; `ContentSafety` on every one |
| VI | Limits, kinds of book and times are configuration or Settings |

`CLAUDE.md` and the income planner's FR-002 say a proposal becomes a book only when the owner chooses it. Part 2 changes that
for daily ideas, which go to Gate 1 by themselves; both are updated there.

## Risks

| Risk | Mitigation |
| --- | --- |
| The search returns articles that only claim a trend | 2 websites needed; the owner sees the links |
| Every day finds much the same topic | 180-day memory of topics, not only titles |
| Many similar books harm the KDP account | 3 waiting at most, the store cap, the owner's gates |
| Ideas pile up and money is wasted | Stops at 3 waiting; pauses after 7 rejections |
| A web page tries to give the AI orders | The answer is data checked by fixed rules; Gate 1 follows |
