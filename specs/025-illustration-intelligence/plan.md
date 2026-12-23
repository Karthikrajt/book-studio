# Implementation Plan: Illustration intelligence

Eight steps, one pull request each. The full analysis was shared with the owner in the project thread.

| Step | What | Changes drawing? |
| --- | --- | --- |
| 1 | Picture test: scripts, job, Settings panel | No |
| – | **The owner makes set A ("before")** | – |
| 2 | Real cost by size, time taken, provider capabilities; three small fixes to checks and history | No |
| 3 | Visual bible: more fields; colours and light reach story pages | Yes |
| 4 | Character profiles, supporting cast, references per page | Yes |
| 5 | Scene plan and a sectioned prompt builder | Yes |
| 6 | Technical checks; the AI check compares with the approved pictures | Checks only |
| 7 | Redraws that name the fault; version details; compare | Yes |
| 8 | All book types, sets B and C, side-by-side page, final report | No |

## Step 1 design

- `Core/Books/PictureTestScripts`: the five scripts as data (look, cast, scenes, words, outline, comic panels).
- `Infrastructure/Books/PictureTest`: makes a set, draws one book, sums the cost. It calls the existing
  `StoryGenerator` and `ColouringGenerator`, so a set always shows the app's real drawing code. Nothing is copied.
- A script becomes a normal `Book` row, because drawing, costs and files hang on a book. It moves
  Idea → Rejected → Retired before the first picture, and nothing leads out of Retired. `CreatedBy` holds
  `picture-test:<set>:<script>`, so no migration is needed; the Books list leaves these out.
- Pictures are first tries: the checks run once and are shown, nothing is redrawn.
- The time of each picture and the drawing model are written in the version's notes.

## Constitution check

Gates: a test book can't reach a gate. Money: the gateway writes every cost, plus the ₹600 cap. AI: behind the
existing interfaces, prompts from the prompt library. No new package or service.
