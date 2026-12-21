# Tasks: Picture story books (Phase 14)

**Input**: [spec.md](spec.md), [plan.md](plan.md) | **Status**: Draft, waiting for the owner's approval

Format: `[ID] [P?] [Story] Description` – `[P]` can run in parallel (different files). Each part is one pull request.
Tests come first for every rule. `dotnet build` and `dotnet test` pass before each pull request.

## Part 0 – Owner answers (before any code)

- [x] T000 Record the owner's answers to the four questions in the spec (layout, size, story pages, quality) in
  `spec.md`, and adjust the tasks below if an answer differs from the recommendation

## Part 1 – Story writing and Gate 1 (US1) – PR 1

- [x] T001 [P] [US1] Tests first: `StoryRules`: words per page by age range, both heroes present, 12–24 story pages,
  interior page count (even, at least 24)
- [x] T002 [P] [US1] Tests first: `BookStatusRules` accepts the same moves for Picture story as for Colouring, and
  refuses the same ones
- [x] T003 [US1] `StoryRules` in Core; `BookDefaults` story fields with validation
- [x] T004 [US1] Prompt `story.write` (JSON schema) in `default-prompts.json`; `book.visual-bible` gets
  `{{BookType}}` as a new version
- [x] T005 [US1] Tests first: with fake models, a Picture story idea gives N pages with words and scenes, a safety
  and rules check, a Gate 1 estimate, and no image call or image cost row; a Tamil book has Tamil words and
  English scenes
- [x] T006 [US1] `StoryGenerator.PrepareIdeaAsync`; `BookJobs` dispatches by type; `CostEstimator.EstimateStoryBookInr`
- [x] T007 [US1] New book: Picture story enabled, story pages, language; Gate 1 story view (`StoryPageView`)

## Part 2 – Colour pictures and checks (US2) – PR 2

- [ ] T008 (open: confirm square sizes and prices on the provider's price page with the real key) [US2] Check the drawing model's current square sizes and prices on the provider's price page; update
  `OpenAiOptions` defaults and the cost table in `spec.md` if they changed
- [x] T009 (done differently: StoryGenerator reuses ColouringGenerator's drawing helpers (made internal) instead of a new BookPictures class) [US2] Move the drawing core from `ColouringGenerator` into `BookPictures`; all existing colouring tests
  pass unchanged
- [x] T010 [US2] Prompts `story.picture`, `story.vision-check` and `story.auto-redraw`
- [x] T010a [US2a] Tests first: after Gate 1 the book draws exactly one chart and waits for the owner; no page is
  drawn before approval; every page and every later redraw carries the same chart; a chart redraw counts towards the
  book's limits
- [x] T010b [US2a] Prompt `story.chart`, `BookVersion.StoryChartAssetId` (in migration `AddStoryPageLayout`),
  `StoryGenerator.DrawChartAsync` and `ApproveChartAsync`; chart screen on Book detail
- [x] T011 [US2] Tests first: generating an approved 16-page story makes 16 pictures and checks with a cost row before
  each result, uses both hero references, redraws a failed picture once, stops at the monthly or book limit, and
  ends at `DraftReady`
- [x] T012 [US2] `StoryGenerator.GenerateAsync` and `RedoPagesAsync`; progress shown with the existing
  `DrawingProgress`

## Part 3 – Gate 2 story page editor (US3) – PR 3

- [x] T013 [US3] Migration `AddStoryPageLayout` (`Pages.TextPlacement`, `Books.PrintFormat`,
  `BookVersions.StoryChartAssetId`; additive), added in Part 2 if the chart lands first
- [x] T014 [US3] Tests first: editing words makes a new version and a `HumanEdit` with no AI call; moving words is
  free; redraw, upload, earlier pictures and lock work on story pages as on colouring pages
- [x] T015 [US3] `DraftEditor.EditStoryTextAsync` and `MoveTextAsync`
- [x] T016 [US3] Gate 2 grid tiles and the story page editor (words box, Top/Bottom, redraw with cost, upload,
  earlier pictures, lock); 390 px, 768 px and 1280 px checked

## Part 4 – Layout, cover and publishing (US4) – PR 4

- [x] T017 (done differently: no PrintFormat type; StoryRules holds the square sizes and LayoutBook takes size overrides) [P] [US4] Tests first: `PrintFormat.PictureStory` sizes and colour-paper spine width; `PrintFormat.Colouring`
  equals today's `PrintSpec` values
- [x] T018 (not needed: PrintSpec unchanged) [US4] `PrintFormat` in Core; `PrintSpec` becomes a wrapper over `PrintFormat.Colouring`
- [x] T019 [US4] Tests first: a 16-page story lays out to 24 pages at 8.625 × 8.75 in (with bleed) with words in the right place;
  the cover spine matches; the print check passes; Tamil words use Noto Sans Tamil
- [x] T020 [US4] `StoryBookLayout` (title, copyright and dedication, Meet Dishu and Ruva, story pages, The End,
  talk questions, helps-kids box, filler blanks); cover with the "Picture Story" label and the story format
- [x] T021 [US4] `PrintChecker` reads the format and warns below 150 DPI before enlarging; KDP pack and Etsy draft
  for story books

## Part 5 – Tamil edition and records (US5) – PR 5

- [ ] T022 (deferred to a later PR) [US5] Prompt `story.translate`
- [ ] T023 (deferred to a later PR) [US5] Tests first: making an edition copies the picture assets (no image call), adds one text cost row,
  records the Gate 1 approval, moves Idea → IdeaApproved → Generating → DraftReady, and keeps the English book unchanged
- [ ] T024 (deferred to a later PR) [US5] `StoryGenerator.MakeEditionAsync`; Book detail button with its cost
- [x] T025 Record: `docs/IMPLEMENTATION-ROADMAP.md`, `docs/AI-AND-STORES.md` (story costs), `docs/PROJECT-NOTES.md`
