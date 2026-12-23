# Feature Specification: Superhero stories and comics

**Feature folder**: `specs/024-superhero-stories`

**Created**: 2026-12-23

**Status**: Approved 2026-12-23 ("Phase 24 go gead", then "Superhero stories and comics" on the decision card)

## Why

Only colouring and activity books can be superhero books today. Picture stories, comics and story collections leave the
outfits out on purpose (Phases 14, 15 and 22). The owner wants Super Dishu and Captain Ruva in stories too.

## User Scenarios & Testing

### US1 – I can start a superhero story (P1)

New book, step 2: a picture story, a comic with Dishu and Ruva, or a story collection offers "Superhero book: Super
Dishu and Captain Ruva", ticked by itself when the idea talks about superheroes. The book joins the "Super Dishu &
Captain Ruva" series unless I name another. A comic with its own characters does not offer it.

### US2 – The story stays kind, and is still a good story (P1)

The planner and the writer get the superhero rules from Settings (help, rescue, share; no fighting, villains, weapons
or anything scary), plus story rules: a power never solves the problem alone, and the boys wear their outfits from the
first page to the last. This also reaches prompts I edited myself.

### US3 – The outfits are right on every page and never look like a known superhero (P1)

The chart, every page, every panel and the cover describe the outfits. The picture checks of the chart, the pages and
the cover fail anything that looks like a known superhero. Known superhero names in the words are flagged.

### US4 – The outfits look the same in every book (P2)

Locked outfit pictures (Settings → Characters) are used whatever series the book is in. When they are not locked yet,
the everyday pictures are used for faces and hair only, and Gate 1 tells me so.

## Requirements

- FR-001 `Book.Superheroes` is allowed for picture stories, collections and comics that star Dishu and Ruva; never for
  "how to draw" books or comics with their own characters.
- FR-002 The outfits are part of the heroes' looks in every story type, and replace their everyday clothes.
- FR-003 `BookDefaults.SuperheroStoryRules` (Settings → Book defaults) goes to the planner and writers with
  `SuperheroRules`, as added text.
- FR-004 The checks of the chart, story pages and comic pages include the costume rule in a superhero book.
- FR-005 A character's outfit pictures replace that character's everyday pictures, by name, in any series.
- FR-006 A story never copies the look (visual bible) of a black-and-white book in its series, or the other way round.
- FR-007 An edition in another language stays a superhero book.
- FR-008 `BookVersion.Hero` grows to 2000 characters, so a comic's other characters fit after the heroes and outfits.
- FR-009 Books that are not superhero books are made as before, except FR-006 and FR-010.
- FR-010 (fix found on the way) With locked characters, story pages were asked for "black and white line art like the
  rest of the page". Stories now ask for full colour, like their covers.

## AI cost

No new AI call for a page. The first story of a series that so far had only colouring books writes its own look (one
text call, about ₹1, estimate). Outfit reference pictures are made only on the owner's tap, as before.

## Out of scope

"How to draw" superhero books, other superheroes, comics with their own superheroes, changing a finished book into a
superhero book, and Phase 25.

## Success criteria

- A superhero picture story, comic and collection go from idea through all three gates to the KDP package in tests.
- Other books' prompts do not change.
- Not measured: how well the real AI keeps the outfits the same. The owner sees this on the chart before any page is
  paid for.
