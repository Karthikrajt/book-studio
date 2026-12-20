# Implementation Plan: Complete UI/UX redesign

**Spec**: [spec.md](spec.md) · **Analysis**: [UI-REDESIGN-ANALYSIS.md](../../docs/architecture/UI-REDESIGN-ANALYSIS.md)

## Reused

`StudioPage` (scopes, `ActAsync`, `Busy`, `PollWhile`), every Infrastructure service the pages call today,
`DrawingProgress`, `Ui` helpers, `BookFiles` paths, the file endpoint (`files/...`, `?download=true`).

## New code

- **Core** (pure, tested): `Books/BookJourney.cs` (journey steps from a book), `Books/BookActivity.cs` (generation
  stages from a book).
- **Web components** (`Components/Shared`): `Icon`, `PageHeader`, `EmptyState`, `Skeleton`, `ConfirmButton`,
  `JourneyStepper`, `StageTracker`, `ImageTile`, `ImagePreview`, `BookActivityCard`.
- **CSS**: `wwwroot/app.css` rewritten around design tokens; `MainLayout.razor.css` for the shell.

## Changed screens

Layout, Today, Ideas, New idea, Books, Book detail, Gate 1, Gate 2 grid, page editor, cover editor, Gate 3, KDP pack,
Calendar, Money, Settings, sign-in pages (styles only).

## Database, API, jobs

None. One UI-flow change: the page editor stays on the page after "Redraw this page now" (it used to go back to the
grid) and polls until the new drawing is saved.

## Constitution check

Improve, never rebuild: same routes, same services. No AI cost change. Owner approval: given for all phases on
2026-12-20 in the project thread, including merging each phase after green CI.

## Risks

- Blazor markup typos only show at build: build before each push.
- Changing shared CSS classes can affect Settings panels: keep the old class names working.
