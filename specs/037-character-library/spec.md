# Feature Specification: Classic character library

**Feature folder**: `specs/037-character-library`

**Created**: 2026-12-26

**Status**: Approved by the owner on 26 December 2026 ("Approve the whole plan").

**Input**: The owner asked for at least 2,000 famous and traditional story characters in the app, "for creating story books",
each with its source, its copyright position and an original drawing description.

## User Scenarios & Testing

### User Story 1 – I find a character (P1)

Ideas → "Character library" lists every character. I search by name and filter by category, country, age and "ready to use".

1. **Given** I type another name of a character (such as "Hanuman" or "Anjaneya"), **then** the same single character is found.
2. **Given** I open a character, **then** I see who it is, its original story, author and year, its look, and its copyright position.
3. **Given** I browse, **then** no AI is called and nothing is paid.

### User Story 2 – I make a story with it (P1)

"Make a story" on a character opens New book with the character, an idea and the age range filled in. I can add up to three more.

1. **Given** a picture story book, **then** Dishu and Ruva meet the character.
2. **Given** a comic, **then** the classic characters star alone or together with Dishu and Ruva.
3. **Given** a character that is not cleared, **then** I can read about it, but "Make a story" is off and the reason is shown.
4. **Given** the book is made, **then** it passes the same three gates, spending limits and checks as every book.

### User Story 3 – The books stay safe and original (P1)

1. **Given** a drawing that copies a film's or studio's design, **then** the picture check fails it.
2. **Given** an original tale that is too dark for the age, **then** the character is marked "needs a gentle retelling" and the writer is told so.
3. **Given** a god or a sacred figure, **then** the character is labelled, and the story is told with respect.

## Requirements

- **FR-001**: At least 2,000 different characters in 13 categories, with no character entered twice under two names.
- **FR-002**: Each character has one of five copyright positions. Only "Verified Public Domain" and "Traditional Folklore" characters
  can star in a book. When the evidence is missing, the position is "Copyright Status Requires Verification".
- **FR-003**: The library says for each character whether its source was checked online. Nothing is presented as checked when it was not.
- **FR-004**: Folk-tale heroes who were real people (such as Birbal, Akbar and Tenali Raman) may star in story books (the owner's
  decision of 2026-12-26). Gandhi, Nehru and Shivaji are never used.
- **FR-005**: Every picture is a new design. The look of a film, series or modern illustration is never copied.
- **FR-006**: The blocked-word list stays as it is.
- **FR-007**: The library is a file in the app. A mistake is corrected in the source lines and built again.

## Limits

- The copyright positions are research notes, not legal advice.
- Colouring books, how-to-draw books, activity books and story collections do not use the library in this phase.

## AI cost (estimates)

Browsing costs nothing. A story with library characters costs the same as any other picture story book or comic; the rules
add a few hundred words to the text calls, well under ₹1 a book.

## Vision check

Vision check: ON COURSE
Serves: V1 (books made automatically) and V4 (real books that sell): known tales give buyers something they already search for.
Helps: one tap gives a character with its story, look and copyright position, instead of research for every idea.
Watch: well-known tales have many competing books, and no sale has shown demand yet. The copyright notes are not legal advice.
Do next: make one picture story book from a well-known Indian folk tale and see how it sells.
