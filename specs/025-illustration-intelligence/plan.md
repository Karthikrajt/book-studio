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

## Step 4 design

- `story.plan` also returns `cast`: up to five profiles (look, face, clothes, size, what never changes) of the story's
  own characters. It is the same paid call as before. An owner-edited prompt without `cast` works as it did.
- Picture stories and comics keep these profiles in the look of the book, after the brand's heroes, where the owner can
  edit them at Gate 1. A collection keeps them in each story's plan, because its stories are written after Gate 1.
  "New look" keeps them. The story chart draws them by name.
- `PageCast` reads who is on a page from its picture description and the story plan. Only those characters' approved
  pictures are sent; one alone gets a second view. The number of pictures, and so the cost, never goes up. When the
  scene speaks of "the brothers" or names nobody, everyone's pictures are sent, as before.
- `Asset.ReferenceCharacterIds` still records the whole cast, so a book keeps its character versions.
  `PictureRecord.Shown` records which pictures were sent. No database change.
- Colouring, how-to-draw and activity pages are unchanged here; step 8 covers every book type.

## Step 5 design

- `story.plan` also gives each page a time of day and a view (wide, full, close, side, low, high, behind). Same paid call.
- `ScenePlan` (Core) joins the plan with the pages. A view written in the scene's own words stands. A planned view that
  repeats the page before is changed, and a missing one is filled in. Each story of a collection is planned by itself.
  Comic panels get their views the same way.
- `story.picture`, `comic.page-picture` and `comic.panel-picture` are now written in sections, one per line. They stay
  versioned prompts that the owner can edit; `PromptTemplate.RenderSections` leaves out a section with nothing to say.
  An owner-edited prompt is kept, and then gets the plan only if it uses the new fill-ins.
- The scene comes first when sections disagree, so an owner's edit of a picture description beats the older plan.

## Step 6 design

- `PictureInspector` makes the technical checks of story and comic pages: the file opens, the size is what was asked for,
  the picture is not empty, and a story page has no white frame. They are free and shown apart from the AI's opinion.
  An empty or broken picture is not sent to the AI.
- `VisionRequest` can carry approved pictures. A page is compared with the pictures of the characters on it and the
  approved story chart. This adds about 1,200 input tokens per picture sent; the Gate 1 estimate includes it.
- The answer names the kinds of fault (`PictureIssues`), kept on `PageCheck.Issues` for the redraw in step 7. The page's
  checks are JSON already, so there is no database change.
- A check prompt the owner wrote without `{{References}}` works as before, with no approved pictures sent.
- Colouring, how-to-draw, activity and cover checks are unchanged here.

## Step 7 design

- The one automatic redraw of a story, collection or comic page is told what was wrong (`PictureCorrection`): the failed
  check's own words, then one correction line for each kind of fault, then the note that always went along. The lines are
  versioned data (`picture.fixes`). An unsafe thing is never named to the drawing model.
- Small faults only (a character's looks, anatomy, stray letters, the space for the words): the failed picture is sent as
  the last reference, to be corrected and not redrawn. A wrong scene, style, panel layout, unsafe content or a white frame starts
  afresh. It is left out when the drawing model takes too few pictures. The extra picture adds a little to the redraw's cost.
- The correction's words are not used to work out who is on the page; the owner's note still is.
- The new picture keeps the reason (`PictureRecord.Reason`) and what it replaced. Locked pages are never touched, as before.
- Page editor: "How this picture was made" under the current picture, and under both pictures when two are compared
  (why, what had to change, model, size, pictures sent, prompt version, cost, time, checks). No database change.

## Step 8 design

- Colouring pages and activity drawings with the brand's heroes are compared with the locked characters' pictures (hair,
  face, clothes; colours are ignored). Every black-and-white check names its kinds of fault, and the automatic redraw uses
  them like a story page does. The last try is not sent along for line art. The extra check input is in the estimates.
- `DrawingChoice` (scoped) lets one job use another drawing model and size. Only set C uses it.
- Set B: all five books with the model in Settings. Set C: "animal" and "superhero" with `gpt-image-2.6-sunburst` at 2048
  pixels on the longest side. Both have the same token prices (read from the provider's model page on 21 December 2026).
  Both count towards the ₹600 cap and start only by the owner's tap, never with the stand-in AI.
- `/settings/picture-test` shows one pair at a time. The side is set by the newer book's random id. The result of two sets appears only
  when all its questions are answered. The answers are one settings row (`PictureTest:Answers`), so no database change.
- The number of passed checks is not a fair comparison between A and B, because the checks became stricter.

### After step 8: a check without a verdict

- The picture check had room for 400 answer tokens, thinking included. An empty or cut-off answer counted as a failed
  picture, so the page was redrawn for nothing. `AiGateway.VisionAsync` now gives 4,000, asks once more with 8,000, and then
  returns `VisionResult.Answered = false`. The page is flagged for the owner (`PageCheck.NoAnswer`) and is not redrawn.
  It never counts as passed.
- The story and comic checks allow a tiny detail (a glove, a badge); a wrong face, hairstyle, skin tone or main piece of
  clothing still fails. The words area of a story page fails only for a face or the main action, because the words stand in a soft panel.
- The story check says how much of the page the words cover (`StoryBookLayout.WordsPercent`, from the length of the text)
  instead of always a third: a short sentence covers about 15% of the printed page. The drawing still leaves a third calm.
- "Finer pictures" (`Book.FinerPictures`, migration `AddFinerPictures`): `AiGateway.ImageAsync` draws every picture of such a
  book (chart, pages, panels, cover, redraws) with `Ai:OpenAi:FinerImageModel` at `FinerImageEdge` pixels, and the estimates
  use the same rule (`AiGateway.Drawn`). Story books only; the choice is fixed once the idea is approved.
- `PictureTest.RecheckAsync` judges the pictures of a finished "after" set again, without drawing.

## Constitution check

Gates: a test book can't reach a gate. Money: the gateway writes every cost, plus the ₹600 cap. AI: behind the
existing interfaces, prompts from the prompt library. No new package or service.
