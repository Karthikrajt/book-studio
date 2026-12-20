# Tasks: Centralised prompt management (Phase 2)

**Input**: [spec.md](spec.md), [plan.md](plan.md) | **Status**: Draft, waiting for the owner's approval

Format: `[ID] [P?] [Story] Description` – `[P]` can run in parallel (different files). Each part is one pull request.

## Part 1 – Structured prompts and checked answers (US1, US4) – PR 1

- [ ] T001 [US4] Tests first: `PromptTemplateTests` for `{{Name}}` (case-insensitive), `{name}` unchanged, both in one
  prompt, unknown fill-ins left in place
- [ ] T002 [US4] `PromptTemplate`: new nullable fields and `Render`/`Placeholders` changes
- [ ] T003 [US4] Migration `AddPromptStructure` (additive) and column lengths in `BookStudioDbContext`
- [ ] T004 [P] [US1] Tests first: `JsonAnswerCheckerTests` (types, required, nested lists, sizes, lengths, enum, not
  JSON)
- [ ] T005 [P] [US1] `JsonAnswerChecker` and `PromptLibrary.Validate`
- [ ] T006 [US4] `TextRequest` system text and temperature; `OpenAiClient` sends them only when set (tests with a fake
  `HttpMessageHandler`: request body unchanged when empty)
- [ ] T007 [US1] Tests first: `PromptJsonTests` – bad then good answer (2 cost rows, book continues); bad twice (book
  stops with the note, nothing saved); good answer (1 call, as today)
- [ ] T008 [US1] `AiGateway.PromptJsonAsync`; switch `PrepareIdeaAsync`, `ListingBuilder`, idea suggestions to it
- [ ] T009 [US1, US4] Seed data: categories, output formats, schemas for `colouring.page-list`, `listing.write`,
  `ideas.suggest`, `check.text-safety`; sample fill-ins for every prompt; test that every built-in schema accepts the
  fake answers and that edited prompts are left alone

## Part 2 – Try it and compare in Settings (US2, US3, US4) – PR 2

- [ ] T010 [US2] `PromptLibrary.TryAsync` (or a method on the Settings component's service scope): estimate, run through
  `AiGateway` with no book, return answer, problems and cost; tests: monthly limit blocks it, cost row written
- [ ] T011 [US2] `PromptTryPanel.razor`: estimate → confirm → answer, picture or check result, "matches / doesn't
  match the expected format", actual cost; works with unsaved wording
- [ ] T012 [US3] Word-level diff helper (tested) and `PromptComparePanel.razor` (stacked on 390 px, side by side on
  desktop); usage counts per version
- [ ] T013 [US4] Settings card grouped by category; edit system part, temperature, answer length and schema (invalid
  JSON refused); saved together as one new version

## Part 3 – Language (US5) – PR 3

- [ ] T014 [US5] `NewIdea.Language`, stored in `Book.Language`; New idea select (English only for now)
- [ ] T015 [US5] `{{Language}}` in the book-text prompts (old wordings under `replaces`), passed by the generator and
  listing builder; test: an English book's rendered prompts equal today's apart from the language line

## Part 4 – Record (all) – in PR 3

- [ ] T016 Update `docs/IMPLEMENTATION-ROADMAP.md` (status, files, database change, tests, known issues, next phase)
  and `docs/AI-AND-STORES.md` (trying and comparing prompts)
- [ ] T017 `dotnet build` and `dotnet test` pass for each PR; the owner checks Try it on the phone
