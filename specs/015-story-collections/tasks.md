# Tasks: Story collection books, made story by story (Phase 15)

**Input**: [spec.md](spec.md), [plan.md](plan.md) | **Status**: Built 2026-12-21 (see plan.md, Build notes).
Starts only after Phase 14 is built. Tests first for every rule; `dotnet build` and `dotnet test` pass before each PR.

## Part 0 – Owner answers

- [x] T000 Record the owner's answers to the four questions in `spec.md`; adjust tasks if they differ

## Part 1 – Concepts, Gate 1 and the words loop (US1, US3) – PR 1

- [x] T001 [P] Tests first: `StoryPartRules`: allowed state moves; one active story at a time; the next story only
  after the one before is approved; at most 3 word redos
- [x] T002 [P] Tests first: `BookStatusRules` moves for StoryCollection equal the other types
- [x] T003 `StoryPart`, `StoryPartRules`, migration `AddStoryParts` (`StoryParts`, `Pages.StoryNumber`,
  `Books.StoryKind`; additive)
- [x] T004 `BookDefaults.StoryKinds` with the starting list and Settings editor; prompts `collection.suggest-concepts`,
  `collection.write-story`, `collection.story-check`
- [x] T005 Tests first: with fake models, a 3-story book writes story 1 only and waits; changing concept 2 before
  approval of story 1 is used; editing words makes a `HumanEdit` and no AI call; the estimate matches the spec; each kind's tone and check text reach the prompts; a kind added in Settings works
- [x] T006 `StoryGenerator.WriteStoryAsync`, `ApproveWordsAsync`; `CostEstimator.EstimateCollectionInr`
- [x] T007 New book "Story collection" with the kind picker and the concept list and Suggest the rest; Gate 1 concept view; "Waiting for
  you" on Today and the book page

## Part 2 – Pictures per story (US2, US3) – PR 2

- [x] T008 Tests first: no picture before the story's words are approved; every picture carries the approved chart
  and both heroes; approving pictures locks the story and queues the next one; a new character adds a chart redraw
  for approval before that story
- [x] T009 (chart update before a later story not built: the chart is drawn from every concept at the start) `DrawStoryPicturesAsync`, `ApprovePicturesAsync`, chart update before a later story
- [x] T010 Story review screen (words, then pictures; redraw one with cost; approve); 390, 768 and 1280 px checked

## Part 3 – Layout and Gate 2 (US4) – PR 3

- [x] T011 Tests first: a 3-story book lays out with a contents page whose page numbers match, each story on a
  right-hand page, the inside picture between paragraphs, Tamil in Noto Sans Tamil; the print check passes
- [x] T012 `StoryBookLayout` collection mode; cover and KDP pack as Phase 14
- [ ] T013 (open: Gate 2 shows every page; "Reopen this story" is not built yet) Gate 2 contents view and "Reopen this story" (`ReopenStoryAsync`)
- [x] T014 Record: `docs/IMPLEMENTATION-ROADMAP.md`, `docs/AI-AND-STORES.md`, `docs/PROJECT-NOTES.md`
