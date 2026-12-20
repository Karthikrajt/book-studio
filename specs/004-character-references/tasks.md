# Tasks: Character references (Phase 4)

**Input**: [spec.md](spec.md), [plan.md](plan.md) | **Status**: Approved 2026-12-20; Parts 1 and 2 built

Format: `[ID] [P?] [Story] Description` – `[P]` can run in parallel (different files). Each part is one pull request.

## Part 1 – Characters in Settings (US1) – PR 1

- [x] T001 [US1] Tests first: a character's versions, lock and archive rules; Dishu and Ruva seeded once as draft brand
  characters
- [x] T002 [US1] `Character` and `Asset` columns; migration `AddCharacterReferences` (additive)
- [x] T003 [US1] `CharacterStudio`: add, edit draft, new version, archive; start-up seeding of Dishu and Ruva
- [x] T004 [US1] `CharactersPanel.razor` in Settings: list, add, edit (no pictures yet)

## Part 2 – Reference pictures (US2) – PR 2

- [x] T005 [US2] Tests first: 4 views make 4 assets and 4 cost rows with no book; the monthly limit stops it; redraw
  limit per view; a failed check blocks approval; a locked version can't change
- [x] T006 [US2] `character.sheet` prompt (`{{Name}}`, `{{Description}}`, `{{View}}`, `{{Note}}`) and
  `character.sheet-check`
- [x] T007 [US2] `CharacterStudio`: make pictures, redraw a view, check each view, approve and lock
- [x] T008 [US2] Panel: estimate, 4-view grid, redraw with a note, approve and lock

## Part 3 – Drawing with references (US3) – PR 3

- [ ] T009 [US3] Tests first: `OpenAiClient` sends references to `images/edits` and requests without them unchanged
  to `images/generations`; the fakes record references
- [ ] T010 [US3] `ImageRequest.References`, `AiOptions.ImageReferenceUsd`, `OpenAiClient` and estimate
- [ ] T011 [US3] Tests first: a brand book's pages and cover carry the locked references and record them; a book with
  none is unchanged; a book keeps its character versions
- [ ] T012 [US3] `ColouringGenerator`: add references to `DrawPageAsync` and `PaintCoverAsync`; `CostEstimator`
- [ ] T013 Record: `docs/IMPLEMENTATION-ROADMAP.md`, `docs/AI-AND-STORES.md`; `dotnet build` and `dotnet test` pass for
  each PR; the owner locks Dishu and Ruva on the phone
