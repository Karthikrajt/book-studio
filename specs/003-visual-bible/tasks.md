# Tasks: Visual bible (Phase 3)

**Input**: [spec.md](spec.md), [plan.md](plan.md) | **Status**: Draft, waiting for the owner's approval

Format: `[ID] [P?] [Story] Description` – `[P]` can run in parallel (different files). Each part is one pull request.

## Part 1 – Make and store the bible (US1, US4) – PR 1

- [ ] T001 [US1] Tests first: `VisualBible` parse and write, and `PromptText` for pages (no palette) and for the cover
  (with palette and lighting)
- [ ] T002 [US1] `Core/Books/VisualBible.cs`; `BookVersion.VisualBibleJson` copied by `CopyAsNext`; migration
  `AddVisualBible` (additive)
- [ ] T003 [US1] Seed `book.visual-bible`, with its schema, samples and a Settings description; test that the schema
  accepts the fake answer
- [ ] T004 [US1] Tests first: a new idea gets a bible (one more cost row); brand heroes overwrite the characters; a
  bad answer twice stops the book; a series book copies the last Gate-1-approved bible with no call
- [ ] T005 [US1, US4] `ColouringGenerator.PrepareIdeaAsync`: make or copy the bible, and run the safety word list over
  it; `CostEstimator` adds the call

## Part 2 – Use it in every picture (US2) – PR 2

- [ ] T006 [US2] Tests first: page and cover prompts contain the bible; a book without a bible gets exactly today's
  prompt; an owner-edited prompt is left alone
- [ ] T007 [US2] `{{VisualBible}}` in `colouring.line-art` and `colouring.cover-art` (old wordings under `replaces`),
  with the value passed by `DrawPageAsync` and `PaintCoverAsync`

## Part 3 – See, edit and redo it at Gate 1 (US1, US3) – PR 3

- [ ] T008 [US3] Tests first: an edit makes a new version and a `HumanEdit`; a redo makes only a new bible; the
  monthly limit stops a redo; neither is allowed after Gate 1; the approval note names the bible version
- [ ] T009 [US3] `BookWorkflow.SaveVisualBibleAsync` and `RedoVisualBibleAsync`; `BookJobs.RedoVisualBible`
- [ ] T010 [US1, US3] `VisualBibleCard.razor` on `GateIdea.razor` (view, edit, redo; 390 px and desktop)
- [ ] T011 Record: update `docs/IMPLEMENTATION-ROADMAP.md` and `docs/AI-AND-STORES.md`; `dotnet build` and
  `dotnet test` pass for each PR; the owner checks Gate 1 on the phone
