# Implementation Plan: Kids' journals and trackers (Phase 57)

**Feature folder**: `specs/057-kids-journals` | **Date**: 2026-12-31 | **Spec**: [spec.md](spec.md)

**Status**: waits for the owner's approval. Needs the shared first step in [`docs/NEW-BOOK-TYPES.md`](../../docs/NEW-BOOK-TYPES.md).

## Summary

A journal is a `BookType.Activity` with `Books.StoryKind` = `Journal:happy`, `Journal:reading`, `Journal:week` or `Journal:travel`. No new book type,
table, migration, package, service or paid API.

- **Reused:** the activity pipeline, one sticker sheet, gates, layout, printables, listing.
- **New:** `Core/Activities/JournalRules.cs` (the four books, question rules), `Infrastructure/Activities/JournalSvg.cs` (one drawing for each of the four pages),
  `ColouringGenerator.Journals.cs`, `Web/Components/Shared/JournalOptions.razor`, the prompt `journal.questions`, tests.
- **Changed:** `ActivityMaker.cs` (one case), `KdpPack.razor` (low-content note, no free ISBN, no series), `default-prompts.json`, `BookDefaults.cs`, docs.
- `ActivityKind.JournalPage` is added in the shared first step.

## Risks

| Risk | What we do |
| --- | --- |
| Amazon changes what counts as low-content | The words in the KDP pack come from configuration; check Amazon's page when building |
| Questions feel alike | The app refuses repeats; the owner reads the list at Gate 1 |
| A question upsets a child | FR-003 is in the prompt and in the app's safety rules, with tests |

## Constitution Check

I: extends activity books. II: gates unchanged. III: ₹15 to ₹25 a book through `AiGateway`. IV: one prompt row; words printed by the app. V: question
rules, checks and AI disclosure. VI: price, wording and the low-content note are configuration. VII: not touched.

## Pull requests

One: rules and pages first, then the screens, in separate commits.
