# New book types: the plan for two accounts

Written 2026-12-31, when the owner asked to plan the other book types too, so that two accounts can work at the same time. The roadmap
says what is approved.

## Order

| Step | What | Who | Waits for |
| --- | --- | --- | --- |
| 1 | **Shared first step** (below), one small pull request | Account A | nothing, it is built |
| 2 | [Phase 55, learning books](../specs/055-learning-books/spec.md): 2 pull requests | Account A | step 1 merged (approved 2026-12-31) |
| 2 | [Phase 56, puzzle books](../specs/056-puzzle-books/spec.md): 2 pull requests | Account B | step 1 merged, and the owner's approval |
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

**Built 2026-12-31**, in the pull request that brought these plans. Nothing changes for the owner or for existing books. All three kinds are activity books
with a fixed page list; this step makes the places where they plug in, so the two accounts don't edit the same lines.

- `Core/Activities/MadeBook.cs`: reads and writes the kind and the owner's choices in `Books.StoryKind` (`Learning:letters,numbers,words`), says that such a book
  is printed on both sides, and holds the limit of 110 pages. `BookWorkflow` keeps the text; the layout, print checks, cover editor and profit use the rule.
- `ActivityKind` has all the new names: `TraceLetter`, `TraceNumber`, `TraceWords`, `MatchLetters`, `NumberSudoku`, `JournalPage`. They stay out of mixed and
  one-activity books and of Settings → Activities.
- `ColouringGenerator.Learning.cs` and `ColouringGenerator.Puzzles.cs`: the start of each kind's page list, empty until its phase fills it.

Left to each phase: its price, wording, cost estimate and its choice in New book (its own options component, one line in `NewIdea.razor`).

## Rules while two accounts work

1. **One branch and one thread for each phase.** Never push to the other account's branch.
2. **Own files.** Each phase puts its work in its own new files, listed in its plan. Shared files get small additions only, and are
   named in the pull request.
3. **Owned for now:** `Sudoku.cs`, `WordSearch.cs`, `Maze.cs` and the sizes in `ActivityRules.cs` belong to Phase 56. The sticker sheet code
   belongs to Phase 55. If you need the other's file, ask in the pull request.
4. **Take in `main` before each pull request** and after the other account's merge, then run the build and all tests.
5. **No database migration** in any of these phases. If one turns out to be needed, stop and say so first: two migrations made side by side clash.
6. **The owner merges one pull request at a time** and waits for the deploy to finish. Each merge goes to the live server.
7. **The second account starts by reading** `CLAUDE.md`, this page and its phase folder.

## One rule to change

The constitution says "one phase at a time". Working side by side needs the owner's approval of this change: two phases may run at the same time when the owner
approved both and their plans say which files each one owns. Until then, Phase 56 waits for Phase 55.

## What was left out

Recipe and self-improvement books, and journals and planners for adults. The reasons are in [Phase 57](../specs/057-kids-journals/spec.md).
