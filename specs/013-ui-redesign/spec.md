# Feature Specification: Complete UI/UX redesign

**Feature folder**: `specs/013-ui-redesign`

**Created**: 2026-12-20

**Status**: Approved 2026-12-20 (the owner asked for all eight phases to be built and merged without waiting)

**Input**: The owner's "Complete UI/UX Redesign – Book Studio Application" brief. Analysis:
[`docs/architecture/UI-REDESIGN-ANALYSIS.md`](../../docs/architecture/UI-REDESIGN-ANALYSIS.md).

## Why

The app works but feels built piece by piece: the owner can't see the whole journey of a book, background work is a
single line of text, a redraw sends them away from the page, and screens differ in layout and weight. The goal is a
clean, modern, professional tool that follows *Configure → Generate → Track → Preview → Refine → Export*.

## User Scenarios & Testing *(mandatory)*

### US1 – I always know where a book is and what to do next (P1)

Every book screen shows a journey stepper (Idea, Plan, Drawings, Pages, Cover, Listing, Publish) with done, current,
working, waiting-for-me, failed and not-yet states; finished and open steps are links.

**Independent test**: `BookJourney` returns the right state for every book status, including stops and rejection.

### US2 – I can watch generation stage by stage (P1)

While a book is being made, a stage list shows ✓ done, a spinner on the running stage with real counts ("Drawing
page 5 of 30"), ○ pending and ✕ failed with the reason and a "Try again" button. No made-up percentages.

**Independent test**: `BookActivity` stages for each status, partial drawings, cover art, redraws, stops.

### US3 – I can see every picture as it is drawn (P1)

Pages show as a gallery of tiles at the page's real shape. A page being drawn shows a skeleton and "Drawing…"; a
drawn page appears as soon as it is saved; failed checks, locks and redraw marks are on each tile; any picture opens
full size with a download link. In the page editor, "Redraw this page now" keeps me on the page with a "Generating
your illustration…" placeholder until the new drawing is there.

### US4 – Covers are designed side by side with a real-shape preview (P2)

The cover studio shows the preview at the trim ratio (front, or back + spine + front) next to grouped controls.

### US5 – Every screen has proper loading, empty, success and error states (P2)

Skeletons instead of "Loading…", helpful empty states with a next action, busy buttons, and a confirmation before
destructive actions (reject, retire, store rejected).

### US6 – It works on phone, tablet and desktop (P1)

Phone: top bar + bottom bar, actions at the bottom. Tablet: icon rail. Desktop: sidebar. No horizontal scrolling.

## Requirements *(mandatory)*

- **FR-001**: No feature, route or action is removed; services, jobs, database and prompts are not changed.
- **FR-002**: No new paid AI call and no new package.
- **FR-003**: Progress shown to the owner comes from stored data only (status, status note, pages, files).
- **FR-004**: Every action button is disabled while its action runs (no duplicate requests).
- **FR-005**: Destructive actions ask for confirmation in the page (no browser dialogs).
- **FR-006**: Accessibility rules in CLAUDE.md stay: real buttons and links, 4.5:1 text contrast, aria-labels on
  icon-only buttons, 48 px touch targets on phones.

## Success Criteria *(mandatory)*

- **SC-001**: `dotnet build` and `dotnet test` pass after every phase; CI green before each merge.
- **SC-002**: A browser walk-through at 390, 820 and 1440 px shows no horizontal overflow on the main screens.

## Assumptions and scope

- "Book settings", "content configuration" and "interior design" from the brief are Gate 1 plus Settings → Page
  style in this app; "final export" is the files, Gate 3 and the KDP pack. No new backend steps are invented.
- Story books are not built yet; their screens are not designed here.
