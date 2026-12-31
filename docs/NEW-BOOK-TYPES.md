# New book types: the plan for two accounts

Written 2026-12-31, when the owner asked to plan the other book types too, so that two accounts can work at the same time. Nothing here is approved
or built until the roadmap says so.

## Order

| Step | What | Who | Waits for |
| --- | --- | --- | --- |
| 1 | **Shared first step** (below), one small pull request | Account A | the owner's approval |
| 2 | [Phase 55, learning books](../specs/055-learning-books/spec.md): 2 pull requests | Account A | step 1 merged |
| 2 | [Phase 56, puzzle books](../specs/056-puzzle-books/spec.md): 2 pull requests | Account B | step 1 merged |
| 3 | [Phase 57, kids' journals](../specs/057-kids-journals/spec.md): 1 pull request | whoever is free | first sales, and its own approval |

```mermaid
flowchart LR
    S[Shared first step<br/>Account A] --> L[Learning books<br/>Account A]
    S --> P[Puzzle books<br/>Account B]
    L --> J[Kids' journals<br/>later]
    P --> J
```

Amazon takes 2 new titles a week for each format, so more book types don't mean more books a week. They mean a better choice of what to publish.

## The shared first step

All three are activity books with a fixed page list. This step makes the places where they plug in, so the two accounts don't edit the same lines.
Nothing changes for the owner or for existing books.

- `Core/Activities/MadeBook.cs`: reads the part of `Books.StoryKind` before the colon (`Learning`, `Puzzles`, `Journal`) and says, for a book: printed on both
  sides, 110 pages at most, and its price and wording in Settings. `BookWorkflow` keeps this text, also in a copied book.
- `ActivityKind` gets all new names at once: `TraceLetter`, `TraceNumber`, `TraceWords`, `MatchLetters`, `NumberSudoku`, `JournalPage`. They stay out of mixed
  and one-activity books and of Settings → Activities.
- Layout, print checks, cover editor, `ProfitCalculator`, `CostEstimator` and `ListingBuilder` ask `MadeBook` instead of Settings where it matters.
- `PlanActivityBookAsync` hands over to one method per kind, each in its own file.
- `NewIdea.razor` gets one place that shows a kind's own options component. The new kinds stay hidden until their phase is finished.
- The constitution says "one phase at a time". This pull request also proposes version 1.9.0: two phases may run side by side when the owner approved both and
  their plans say which files each one owns.

## Rules while two accounts work

1. **One branch and one thread for each phase.** Never push to the other account's branch.
2. **Own files.** Each phase puts its work in its own new files, listed in its plan. Shared files get small additions only, next to the phase's own marker
   from step 1.
3. **Owned for now:** `Sudoku.cs`, `WordSearch.cs`, `Maze.cs` and the sizes in `ActivityRules.cs` belong to Phase 56. The sticker sheet code
   belongs to Phase 55. If you need the other's file, ask in the pull request.
4. **Take in `main` before each pull request** and after the other account's merge, then run the build and all tests.
5. **No database migration** in any of these phases. If one turns out to be needed, stop and say so first: two migrations made side by side clash.
6. **The owner merges one pull request at a time** and waits for the deploy to finish. Each merge goes to the live server.
7. **The second account starts by reading** `CLAUDE.md`, this page and its phase folder.

## What was left out

Recipe and self-improvement books, and journals and planners for adults. The reasons are in [Phase 57](../specs/057-kids-journals/spec.md).
