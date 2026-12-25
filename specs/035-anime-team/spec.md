# Feature Specification: Sky Kite Squad, an anime-style team

**Feature folder**: `specs/035-anime-team`

**Created**: 2026-12-25

**Status**: Approved by the owner on 25 December 2026 ("Yes, the new team stars alone").

**Input**: The owner asked for anime characters in comics and colouring books, the way Naruto books feature the whole cast,
to attract more readers. Naruto's characters need a licence, so the team is the brand's own.

## User Scenarios & Testing

### User Story 1 – I make the team mine (P1)

Settings → Characters → "Add the Sky Kite Squad" adds Tejas, Mithra, Zoya, Kavin and Nila as drafts. I change any name or
look, make their pictures and lock them.

1. **Given** the button is pressed twice, **then** nobody is added twice, and nothing is drawn or paid for.
2. **Given** I changed a name or look, **then** new books use my words.
3. **Given** a reference picture is made, **then** it is drawn in the anime style and checked for likeness to a known character.

### User Story 2 – A colouring book stars the team (P1)

New book → Colouring book or Colouring with example → tick "Sky Kite Squad".

1. **Given** the page list, **then** each page names one or two children, and Gate 1 shows how many pages each has.
2. **Given** a page names Nila, **then** it is drawn from Nila's words and pictures only.
3. **Given** a page names nobody, **then** it shows only the theme, with no people.
4. **Given** the cover, **then** all five children are on it, and Dishu and Ruva are not.

### User Story 3 – A comic stars the team (P1)

1. **Given** a comic with the team, **then** the planner and the writer get the children, their characters and their kites.
2. **Given** the comic names Dishu or Ruva, **then** its cast check fails.
3. **Given** the story plan describes a team member differently, **then** the owner's words are kept.

## Requirements

- **FR-001**: The team works for colouring books, colouring with example and comics, and for no other kind.
- **FR-002**: A team book has no Dishu and Ruva and no superhero outfits. The logo stays on the cover.
- **FR-003**: Every picture check also fails a character that clearly copies a known anime, manga or cartoon.
- **FR-004**: No fighting, weapons, villains or scary scenes, as in every book.
- **FR-005**: The style and the planning rules are stored prompts (`squad.*`), editable in Settings.
- **FR-006**: The three gates, the spending limits and every other book stay as they were.

## AI cost (estimates)

About ₹90 to ₹120 once for the five children's pictures. A 30-picture colouring book: about ₹196. A 16-page comic: about ₹210,
because up to five children's pictures go with a page. Not measured with the real AI.

## Vision check

Vision check: ON COURSE
Serves: V1 (books made automatically) and V4 (real books that sell): a cast of its own gives buyers a reason to want the next book.
Helps: one tick instead of describing five characters in every idea.
Watch: demand for an unknown team is a guess until a book sells; the name needs a trademark check before the first cover.
Do next: one colouring book with example, then one comic. More members wait until a book sells.
