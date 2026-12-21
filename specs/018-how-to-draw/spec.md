# Feature Specification: "How to draw" books

**Feature folder**: `specs/018-how-to-draw`

**Created**: 2026-12-21

**Status**: Approved 2026-12-21 ("All in order... Do not wait for me")

## Why

The owner wants "chart drawing" books: children learn to draw things step by step. It is a new kind of book next to
colouring books, sold the same way (KDP paperback and Etsy printable in Letter and A4).

## User Scenarios & Testing

### US1 – I can start a "how to draw" book (P1)

New book → Type → "How to draw book". The page planner picks one simple thing per page (an animal, a vehicle, a
fruit), with a name and a fact. Dishu and Ruva are on the cover only.

### US2 – Each page teaches one drawing in numbered steps (P1)

Each page is ONE AI picture: a step sheet of 4 panels (ages 5 and under) or 6 panels (older), each adding a line or
two. The app cuts it into steps with the same box for every step (so shapes keep their size and place), prints the
numbers itself (the AI never draws numbers), and adds a "Now you try!" box below. For ages 5 and under the box has a
dotted copy of the finished drawing to trace (Settings → Page style, on by default).

**Independent test**: a synthetic sheet is cut into equal steps in reading order, each with more lines than the last;
the trace copy is light-grey dots; the interior and printable PDFs build.

### US3 – Same gates, checks and stores as colouring books (P1)

Gate 1, 2 and 3 work as for colouring books; redraws and own uploads work per page. The picture check asks whether
the sheet has the right number of panels, each building on the one before, with no text or numbers; the detail
limit allows for the several panels. Listings are KDP paperback plus Etsy printable.

## Requirements

- FR-001 `BookType.HowToDraw`; `HowToDraw` rules (steps by age, 2-column grid).
- FR-002 Prompts: `howtodraw.page-plan` (added to the page list through `{{BookKind}}`), `howtodraw.steps`,
  `howtodraw.vision-check`.
- FR-003 `StepSheet.Cut` and `StepSheet.Trace`; `StepLayout` in the layout; printed words in Settings (cover
  label, page heading, practice box, trace line, welcome and last-page lines).
- FR-004 Cost: one picture per page, the same as a colouring page (~₹3–5 each). No new package.
