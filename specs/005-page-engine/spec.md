# Feature Specification: Page illustration engine (Phase 5)

**Feature folder**: `specs/005-page-engine`

**Created**: 2026-12-20

**Status**: Approved 2026-12-20 ("finish all the remaining phases"), built

**Input**: Phase 5 of `docs/IMPLEMENTATION-ROADMAP.md`. Build on `ColouringGenerator.DrawPageAsync`: pages drawn
from the visual bible and character references; generate one, all, failed or selected pages; keep every earlier
drawing; compare versions; approve and lock pages; progress on the book page. No regeneration of pages that passed.

## Why

Phases 3 and 4 made each drawing follow the book's look and its characters. Much of the rest is already in the app
and is kept as it is:

- pages are drawn from the visual bible and the locked characters' pictures;
- one page can be redrawn with a note or a new description, or replaced by my own drawing;
- a page can be locked, so it is never redrawn;
- every redraw makes a new book version, and old versions and drawings are never deleted;
- pages that passed the checks are never redrawn on their own, and a page that failed is redrawn once automatically.

What is missing is mostly at Gate 2, on the phone:

- **Earlier drawings can't be seen or brought back.** After a redraw, the old drawing is still on file but out of
  reach. If the new one is worse, I have to pay for another redraw.
- **Pages can only be marked one at a time.** To redraw the 6 flagged pages, I open each page, type a note and mark
  it.
- **I don't see what a redraw will cost** before I send it.
- **Progress is one line of text** ("Drew page 7 of 30"), only on some screens.
- **The redraw count doesn't say why it was used.** A page that was redrawn automatically after a failed check shows
  "1 of 3 redraws" without saying that the app used it.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – I can see a page's earlier drawings and bring one back (Priority: P1)

In the page editor, under the drawing, **Earlier drawings** shows a strip of every drawing this page has had (newest
first), each with when it was made and why (first drawing, automatic redraw, my redraw with its note, my upload).
Tapping one shows it next to the current drawing, side by side on desktop and one above the other on the phone.
**Use this drawing** puts it back on the page.

Bringing one back costs nothing and doesn't count as a redraw. It makes a new version, logs a `HumanEdit`, takes the
drawing's saved check results with it, and lays out the files again, as an upload does today.

**Independent Test**: a page drawn, then redrawn, lists 2 drawings. Using the first makes a new version whose page
shows the first drawing, with no AI call and no cost row; the redraw count is unchanged; the older versions are
untouched.

**Acceptance Scenarios**:

1. **Given** a page with one drawing, **When** I open it, **Then** "Earlier drawings" is not shown.
2. **Given** the book is not at Gate 2, **When** I open a page, **Then** I can look at earlier drawings but not use
   one.
3. **Given** the page is locked, **When** I try to use an earlier drawing, **Then** I'm asked to unlock it first.

---

### User Story 2 – I can redraw several pages at once, and see the cost first (Priority: P1)

The Gate 2 grid gets a **Select** button. In select mode, tapping a page ticks it instead of opening it. Shortcuts
tick **all flagged pages** or **all unlocked pages**. With pages ticked, I can:

- **Redraw** them, with one optional note for all of them. Before anything is sent I see the number of pages and the
  estimated cost, for example "Redraw 6 pages, about ₹27". Pages without redraws left, and locked pages, are skipped
  and named.
- **Lock** them.

A flagged page redrawn without a note uses its failed check as the note, as the automatic redraw does today.

**Independent Test**: ticking 3 pages and confirming marks those 3 for a redraw with the shared note, starts one
redraw job, and redraws only those 3; pages that passed, and locked pages, are not redrawn. The estimate equals 3
times the price of one drawing and its check.

**Acceptance Scenarios**:

1. **Given** 2 of the ticked pages have no redraws left, **When** I confirm, **Then** the other pages are redrawn and
   I'm told which 2 were skipped.
2. **Given** the book's spending limit would be passed, **When** I confirm, **Then** the usual limit message is shown
   and nothing is drawn.
3. **Given** I tick every unlocked page, **When** I look at the cost, **Then** it shows the full price before I
   confirm. Nothing is redrawn until I confirm.

---

### User Story 3 – I see the drawing progress and the redraw history (Priority: P2)

While a book is being drawn, the book page and Gate 2 show a progress bar: "Drawing page 7 of 30", then "Checking
the pages", "Redrawing 2 pages that failed the checks" and "Laying out the files". The bar is built from the pages
themselves, so it is right even after a restart.

In the page editor, the redraw counter says who used each redraw: "2 of 3 redraws used (1 automatic, after a failed
check)".

**Independent Test**: for a book with 4 of 10 pages drawn, the progress helper gives 4 of 10 and the stage
"Drawing". The redraw history of a page drawn, redrawn automatically and redrawn by me lists 1 automatic and 1 mine.

## Edge Cases

- Earlier drawings come from the book's own files only: older versions of the same page number, and redraws made
  while a version was being drawn. Drawings of a page number that the owner gave a new description stay in the list,
  marked with the description they were drawn for.
- An uploaded drawing in the list keeps its label "Your drawing".
- The hard rule stays: at most 3 redraws per page, whoever asks for them. Automatic redraws still count, but are now
  shown as automatic. (Clarification 2 asks whether to change that within the limit.)
- Selecting is only possible at Gate 2 (`DraftReady`), like every other page change.
- Story books are not built yet (see the picture-story patch); this phase covers colouring pages.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `DraftEditor` MUST offer the drawings a page has had (`PageHistoryAsync`) and MUST put an earlier
  drawing back on a page (`UseEarlierDrawingAsync`) in a new version, with a `HumanEdit`, no AI call, no change to
  the redraw count, and a new layout.
- **FR-002**: Only drawings of the same book MAY be used, and only while the book is at Gate 2 and the page is not
  locked.
- **FR-003**: `DraftEditor` MUST mark several pages for a redraw with one note (`RedrawPagesAsync`), skip locked pages
  and pages without redraws left and name them, and start one redraw job. Safety checks on the note apply as for one
  page.
- **FR-004**: `CostEstimator` MUST estimate a redraw of N pages (drawing and check each, with the book's character
  pictures) and the estimate MUST be shown before the owner confirms.
- **FR-005**: `DraftEditor` MUST lock several pages at once.
- **FR-006**: A progress helper MUST give the stage and the counts from the book's status and its current version's
  pages; Gate 2 and the book page MUST show it while the book is being drawn.
- **FR-007**: An automatic redraw MUST be recorded as automatic on its drawing, so the page editor can say which
  redraws the app used.
- **FR-008**: Existing behaviour stays: no status rule changes, pages that passed are never redrawn by themselves,
  and all tests pass.

### Key Entities

- **Page** (existing): unchanged.
- **Asset** (existing): a nullable `Origin` ("first", "automatic", "owner", "upload", "earlier") saying why a drawing
  was made. Older drawings have none and are labelled from their prompt and model.
- **HumanEdit** (existing): records each earlier drawing brought back and each group redraw.

## Success Criteria *(mandatory)*

- **SC-001**: Bringing back an earlier drawing takes 2 taps and costs nothing.
- **SC-002**: Redrawing all flagged pages takes at most 4 taps, with the cost shown before the last one.
- **SC-003**: No page that passed its checks is redrawn unless I tick it.
- **SC-004**: `dotnet build` and `dotnet test` pass. At most one additive migration (one nullable column), and no new
  package, table, service or interface.

## Assumptions

- **Expected AI cost:** nothing new. Bringing back a drawing is free. A group redraw costs the same as redrawing the
  pages one by one today: about ₹4.5 a page for the drawing and its check, plus about ₹1.6 for Dishu's and Ruva's
  pictures once they are locked.
- Comparing two whole book versions page by page is left for Phase 11 (UI/UX). This phase compares drawings of one
  page.
- Phase 8 (quality engine) will add more checks and "regenerate affected items" from its report. This phase keeps
  today's checks.

## Clarifications

Questions for the owner, each with a recommended answer:

1. **How do I approve pages at Gate 2?**
   - (a) *recommended*: as today. "Approve draft" approves the whole book, and locking a page stays optional. Select
     mode adds "Lock" for many pages at once.
   - (b) Every page must be approved (locked) one by one before "Approve draft" is enabled. It is safer, but adds 30
     or more taps per book.
2. **Should automatic redraws use up my 3 redraws per page?**
   - (a) *recommended*: yes, as today, but shown as automatic. The hard rule caps every page at 3 redraws, whoever
     asks, so the AI cost per page stays capped.
   - (b) The automatic redraw doesn't count, so I always keep 3 of my own. It costs up to 1 more drawing (about ₹4.5)
     on each page that fails a check, and it needs a change to the hard rule in `CLAUDE.md` and the constitution.

## Answers used (2026-12-20)

The owner approved all remaining phases without answering the two questions, so the recommended answers apply:
1. (a) "Approve draft" still approves the whole book; Select mode adds group Lock.
2. (a) Automatic redraws still count towards the 3 per page, and are now shown as automatic.

Known limit: a drawing replaced by the automatic redraw inside the same version is kept on file but is not listed
under "Earlier drawings" (the list is built from the book's versions).
