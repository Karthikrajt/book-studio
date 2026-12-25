# Implementation Plan: History stories

**Status**: Approved with the plan document on 25 December 2026.

## What is reused

| Need | Reused | Change |
| --- | --- | --- |
| Several stories, one at a time | story collections (Phase 15) | a built-in kind, "History" |
| Story check and one correction | `StoryReviewer` (Phase 23) | a fact check beside the safety check |
| Same characters | `Character`, `CharacterReferences` | Grandpa and Grandma belong to the history series |
| Tamil | `EditionMaker` | translates the facts too |
| Costs and limits | `AiGateway`, `CostEstimator` | web searches are priced |

## New parts

- Core `Stories/HistoryRules`, `HistorySheet`: who may be used and what must be ticked.
- Infrastructure `HistoryResearcher` (look-up), `HistoryGuide` (what the writer, artist and checker are told),
  `HistoryWorkflow` (the owner's ticks and changes, each recorded as a `HumanEdit`).
- Web: `HistoryFactsView`, on Gate 1 and on the story card.
- `TextRequest.WebSearch`: the OpenAI client uses the `responses` address with its web search tool, and returns the pages seen.

## Database

One additive migration, `AddStoryHistory`: nullable `StoryParts.HistoryJson`. The previous release ignores it.

## Constitution check

| Principle | How |
| --- | --- |
| I | Extends story collections; no new book type and no new table |
| II | Gate 1 gets stricter for history books; no gate is skipped |
| III | Look-ups and checks are guarded, estimated and recorded; tests use fakes |
| IV | Five stored prompts; a fact is kept only when its page was really opened |
| V | **Amended (1.3.0)** with the owner's exception for history books |
| VI | Limits and names left out are configuration |

## Risks

| Risk | Mitigation |
| --- | --- |
| A made-up fact or source | Only pages from the search are accepted; the owner ticks; the words are checked |
| The AI service refuses the answer format with web search | Asked again without it; the answer is checked either way |
| A real person looks like a known photo | The picture prompt forbids copying; the owner sees every page at Gate 2 |
