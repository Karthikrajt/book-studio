# Feature Specification: Where Dishu and Ruva appear in a book

**Feature folder**: `specs/016-hero-presence`

**Created**: 2026-12-21

**Status**: Approved 2026-12-21 (the owner asked for the plan to be built: "All in order... Do not wait for me")

## Why

Dishu and Ruva were drawn on every page of every book. That suits books about the boys' own day (a trip, a
festival, home), but not theme books: in a nature or animal book the theme should be the star. The owner: "cover
book come with dhis and ruvan is fine... Inside full this char.. will not work for all the book right".

## User Scenarios & Testing

### US1 – I choose where the boys appear when I start a book (P1)

On New book, step 2, "Dishu and Ruva inside the book" offers **Every page**, **Cover and a few pages** and **Cover
only**. It is suggested from the theme (nature, animals, vehicles and similar themes suggest "Cover and a few
pages"; an idea that names Dishu or Ruva suggests "Every page"; otherwise the Settings default) until I pick one.
The cover always has the boys.

**Independent test**: `HeroPresenceRules.Suggest` for theme words, hero names and the fallback.

### US2 – Pages without the boys show only the theme (P1)

"Cover and a few pages" puts the boys on the first page, the last page and about one page in five (at least 2).
Every other page is drawn with no people at all: no hero line, no hero reference pictures, and the picture check
fails a drawing with people in it.

**Independent test**: a nature book's line-art prompts: hero pages name the boys and carry their pictures; the
others carry the "no people" line and no references; the cover still names the boys; the vision check asks for no
people only on theme pages.

### US3 – I can change it at Gate 1, page by page (P2)

Gate 1 shows the same choice above the page list, and each page has a "Dishu & Ruva" / "Theme only" tag that
switches it. Every change makes a new version (old ones are never overwritten) and is logged as a human edit. After
Gate 1 the choice can't change.

### Edge cases

- A book with no brand heroes in Settings: nothing changes (every page is planned as before).
- The page planner's own choice of hero pages is kept when it is sensible (first and last page, about the right
  number); otherwise the app spreads them evenly.
- Books made before this feature keep the heroes on every page (migration default).

## Requirements

- FR-001 `Book.HeroPresence` (EveryPage, SomePages, CoverOnly) and `Page.WithHeroes`, copied into new versions.
- FR-002 Settings → Book defaults: "Heroes inside a new book" (default: Cover and a few pages).
- FR-003 The page-list prompt gets `{{HeroPlan}}` and returns `withHeroes` per page; the vision check gets
  `{{PeopleRule}}`. Both are new built-in wordings that replace the old ones only where the owner never edited them.
- FR-004 No new AI calls. A page without the heroes sends no reference pictures, so it costs slightly less.
