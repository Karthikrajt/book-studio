# Implementation Plan: Story intelligence (Phase 23)

**Feature folder**: `specs/023-story-intelligence` | **Date**: 2026-12-22 | **Spec**: [spec.md](spec.md)

**Status**: Approved by the owner on 2026-12-22. PR 1 of 6 is built.

## Summary

Add plan, check and improve steps around the existing story writers. The generators, gates, gateway, prompt library
and version history stay. One additive migration; no new package, provider or table.

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Writing | `StoryGenerator`, `StoryGenerator.Comics`, `CollectionGenerator` | Call the shared editor before and after writing |
| Paid calls | `AiGateway.PromptJsonAsync` | The retry includes the validation problems; callers can add their own check |
| Prompts | `PromptLibrary`, `default-prompts.json` | Three new prompts; `check.text-safety` is used |
| Story kinds | `Book.StoryKind`, `StoryKind.Tone` | Also saved for picture stories and comics |
| Page checks | `PageCheck`, `StoryRules`, `ContentSafety` | New checks; accepted results are kept |
| Report | `QualityReport`, `QualityReporter` | Adds the story items |
| Versions | `BookVersion.CopyAsNext` | Copies the plan; marks the review out of date |
| Word edits | `DraftEditor`, `StoryCollectionWorkflow` | Can bring earlier words back |
| Jobs | `BookJobs`, `BookJobLock` | One new job; cancellation tokens |
| Comparison | `WordDiff` | Used for story words |
| Estimates | `CostEstimator` | New steps and matching token limits |

## New pieces

- **Core** `Stories/StoryPlan.cs`: plan and page-plan records with tolerant JSON parsing, prompt versions, model, and
  word-rewrite counts. A collection holds one plan for each story number.
- **Core** `Stories/StoryReview.cs`: eight scores, issues, result, and a fingerprint of the reviewed words.
- **Core** `Stories/AgeProfile.cs`: the four starting profiles and overlap matching.
- **Core** `Stories/StoryChecks.cs`: pure free checks.
- **Infrastructure** `Stories/StoryEditor.cs`: plan, review and improve. Used by all three generators.

## Prompts

| Key | Work |
| --- | --- |
| `story.plan` (new) | Goal, challenge, turning point, ending and page plans; no prose |
| `story.review` (new) | Eight scores, each with a reason, issue, page numbers and suggestion |
| `story.improve` (new) | Rewrites only the requested pages, with the whole story as context |
| `check.text-safety` (new version) | Reports spelling separately, so a typo is not a safety failure |
| `story.write`, `collection.write-story`, `comic.script` (new versions) | Follow the plan; drop the fixed story formula and the blanket ban on sadness |

The plan and age profile are sent through `PromptJsonAsync`'s existing `extra` text, so prompts the owner edited still
receive them. If an edited prompt still bans sadness, the owner's wording stands. Built-in wordings that change are
listed under `replaces`, as today.

## Database

One migration, `AddStoryPlanAndReview`, adds to `BookVersions`:

- `StoryPlanJson` (`jsonb`, nullable)
- `StoryReviewJson` (`jsonb`, nullable)

The previous release ignores both, so a rollback is safe. Profiles, weights and limits go in the saved
`BookDefaults` JSON; settings saved earlier get the starting values.

## API and interfaces

No HTTP endpoint changes. `ITextModel` does not change in this phase's first five pull requests. If the benchmark
supports a smaller model for checks, `TextRequest` gains an optional model choice with its own prices, in PR 6.

## Behaviour details

- **Order**: plan → write → free checks → safety → review → at most one repair → save.
- **Recovery**: the plan and written story are saved before review. A repeated job continues from the last finished
  step instead of paying again. Gate 1 stays disabled while checks run.
- **Review failure**: keep the story and show "Manual review required". A spending stop uses today's note.
- **Improve at Gate 2**: the status stays `DraftReady` and a status note shows progress, as with a new cover option.
- **AI rewrites** are not `HumanEdit` rows, because those record human work. The version note says what was asked.
- **Cancellation**: Hangfire's token is passed from each story job to the AI call. A stopped job leaves the last saved
  version usable.
- **Estimates**: `CostEstimator` must use the same answer-token limit as `AiGateway` (16,000, not 4,000), or
  measured typical usage plus a clear allowance.

## Screens

- **New book**: the new ages, plus story kind for picture stories and comics.
- **Gate 1**: outline (closed by default), story, report, "Improve this page". Old stories get "Check this story".
- **Collection card**: the same report for the current story.
- **Page editor**: "Improve words", its estimated cost, before and after, and "Use earlier words".
- **Settings**: age profiles, weights and score limits.

All use the existing components, 48 px touch targets and `aria-busy` states.

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Extends three generators; one shared service with three real uses |
| II. Three gates | Status rules unchanged; a safety failure also holds Gate 1 |
| III. Spending | Gateway only; one repair; three word rewrites for each page; costs in the estimate |
| IV. Interfaces and prompt data | Prompts are versioned rows; every answer is validated |
| V. Safe content | The unused AI safety check is switched on, including for Tamil |
| VI. Configuration | Profiles, weights and limits in Settings |
| VII. Secrets | Not touched |

## Risks

- **AI scores vary.** Free checks run first, scores need reasons, and the owner's blind reading decides success.
- **False alarms.** Name, place and repetition checks start as warnings; planned refrains are exempt.
- **Slower Gate 1.** Two to four extra calls; the status note names the current step.
- **Words and pictures disagree after an edit.** The scene is kept and a mismatch is shown.
- **Baseline lost.** The baseline is saved before any writing prompt changes.

## Pull requests

1. Ages, story defects and prompt-version records (includes the migration). **Then the owner saves the baseline.**
2. Age profiles, story kinds and planning.
3. Free checks.
4. Safety, review, scoring, one repair, and the Gate 1 report.
5. Targeted improvement and comparison.
6. Benchmark report, model decision, regression and docs.

Each merge to `main` deploys to the live server, so each pull request must work on its own. Only the owner merges.
