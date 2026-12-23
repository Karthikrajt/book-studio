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

## Step 2 design

- `ImageModelFacts` (configuration, with defaults read from OpenAI's pages on 2026-12-23): what a drawing model can do
  and its token prices. `ImageCapabilities` in Core is what the rest of the app sees. A model without reference
  pictures refuses such a drawing with a clear reason, instead of drawing without them.
- The recorded cost of a picture comes from the token counts the service returns. The estimate before the call stays
  on the high side and grows with the picture's size.
- `Asset.GenerationJson` (`PictureRecord`): size, quality, number of references, cost, seconds, reason, and the picture
  an automatic redraw replaced. One additive column.
- A picture that already has its AI check is not checked again, so a redo of one page pays for one check, and
  "accept anyway" stays. Each check and each automatic redraw is saved at once.

## Step 3 design

- `VisualBible` gets `Shapes`, `World`, `Composition`, `ColourUse` and `PageColours`. All are optional, so older looks
  still read. `PageColours` is set by the app for stories and comics, never by the AI; a look without it is used as before.
- Colour pages get palette, use of colour, light, world and framing. Line-art pages get only the shapes on top of what
  they had. The cover gets no framing, because it has its own layout.
- `book.visual-bible` gets new wording and says how the book is printed. A prompt the owner edited is not replaced.
- The "before" set can't be started or continued by this version, so the two sets can't be mixed up. **This step must
  not be merged before set A is finished.**

## Constitution check

Gates: a test book can't reach a gate. Money: the gateway writes every cost, plus the ₹600 cap. AI: behind the
existing interfaces, prompts from the prompt library. No new package or service.
