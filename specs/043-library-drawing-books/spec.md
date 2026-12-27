# Feature Specification: Drawing books with characters of old tales

**Feature folder**: `specs/043-library-drawing-books`

**Created**: 2026-12-28 | **Status**: approved by the owner on 2026-12-28; built (how to draw and colouring)

**Input** (the owner, 2026-12-28): use the character library for colouring books and how to draw books, not only stories; both many
characters on one theme and one character in many pictures; for all the age ranges.

**Vision check: ON COURSE.** Serves V1 (books made automatically) and V4 (real books that sell): it joins the library to a kind of book
that already works. Watch: no sale has shown demand yet, and characters of the same animal can look alike. Do next: make one real book
and look at the drawings before building more.

## User scenarios

1. **Many characters.** In the character library I search "Panchatantra", tap the plus beside the ones I want (up to 30) and tap
   "Make a book". New book opens with them, an idea and a theme filled in. I choose Colouring or How to draw. Each character gets a page.
2. **One character.** On a character's page I tap "Colouring or drawing book". Every page shows it in a new pose or scene.
3. **Gate 1.** I see the pages and the price, and can take a character out. The page list is then written again.

## Requirements

- **FR-001** A colouring, colouring with example or how to draw book can have 1 to 30 library characters. Stories and comics keep their limit of 4.
- **FR-002** The app shares the pages equally and checks the AI's list, so every chosen character has a page.
- **FR-003** Every drawing and every picture check gets the look of the character on that page only, and people are allowed when they are the character.
- **FR-004** Every age range works. In how to draw books: 4 steps and dots to trace when the youngest reader is 5 or under, 6 steps for older ones.
- **FR-005** Only characters that are ready to use. Gods and sacred figures can be in colouring books, with respect. They are left out of how to draw books, because the steps would show them half-drawn.
- **FR-006** Dishu and Ruva stay on the cover, with up to three of the characters.
- **FR-007** The idea can't be approved while a page shows nobody from the book, such as after a new page list failed.
- **FR-008** Books without library characters are planned, drawn and checked as before. The three gates and spending guards stay.

## AI cost (estimate)

The same as any colouring or how to draw book of that size, plus a few hundred words in the page list. Taking a character out costs one more page list.

## Open

- Not tried with the real drawing service. People may be hard to draw well in 4 steps.
