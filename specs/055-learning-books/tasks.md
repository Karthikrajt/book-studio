# Tasks: Kids learning books (Phase 55)

Approved 2026-12-31. The shared first step is built (`docs/NEW-BOOK-TYPES.md`).

## Pull request 1: the pages

- [x] T001 Tests: all parts give 100 pages in order, every letter and number once per page type, 106 printed pages; each choice of parts gives 24 to 110
- [x] T002 Tests: word rules (first letter, X, 2 to 8 letters, unsafe words, the app's own word when one fails); own list is complete
- [x] T003 `LearningRules`: parts, `StoryKind` text, page list, words, page count
- [x] T004 `LetterStrokes`: A–Z, a–z, 0–9, with tests that every stroke is inside its box
- [x] T005 Four new page kinds in `ActivityMaker` and `ActivitySvg`, with proofs; mixed activity books never get them (test)
- [x] T006 One picture with all 62 letters and numbers, for the owner to check stroke order and shape ([`letter-shapes.png`](letter-shapes.png))

## Pull request 2: the book

- [x] T007 Prompts `learning.page-list`, `learning.picture` and `learning.sheet-check`, with fakes
- [x] T008 Generator: words before Gate 1; up to 3 sheets; each picture checked; flags on the pages that use a wrong one
- [x] T009 Redraw or upload one picture and rebuild its pages; locked pages stay (tests)
- [x] T010 A learning book uses the shared both-sided printing; spine test
- [x] T011 Cost estimate by number of sheets; learning price, label and lines in Settings; listing words
- [x] T012 New book choice with parts and page count; Gate 1 and Gate 2 screens, checked at phone and desktop width
- [x] T013 Whole book through all three gates with fakes; time and file size of 100 pages written down (100 seconds on 4 processors with test AI, most of it the three PDFs; print file 21 MB)
- [x] T014 Older books unchanged: activity plan, page count, price and cost tests
- [x] T015 `CLAUDE.md`, `docs/AI-AND-STORES.md`, roadmap; vision check in the pull request

## The owner, after it is live

- [ ] T016 Make one real book, order one printed proof, and try it with a child
