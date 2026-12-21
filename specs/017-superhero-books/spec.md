# Feature Specification: Superhero books with Super Dishu and Captain Ruva

**Feature folder**: `specs/017-superhero-books`

**Created**: 2026-12-21

**Status**: Approved 2026-12-21 ("All in order... Do not wait for me")

## Why

The owner wants superhero colouring books ("Like spiderman or superhero"). Known superheroes can't be sold (they
belong to their studios, and the constitution forbids known characters), so the brand gets its own superheroes:
Dishu and Ruva in original outfits, doing kind things.

## User Scenarios & Testing

### US1 – I can start a superhero book (P1)

New book, step 2: "Superhero book: Super Dishu and Captain Ruva", ticked by itself when the idea talks about
superheroes. The book joins the "Super Dishu & Captain Ruva" series (unless I name another) and has the boys on
every page unless I choose otherwise.

### US2 – The book stays kind and original (P1)

The page planner gets the superhero rules from Settings (help, rescue, share; no fighting, villains, weapons or
anything scary). Every drawing and the cover describe the outfits from Settings. The picture checks and the cover
check fail anything that looks like a known superhero (web pattern, bat symbol, letter-S shield, star shield,
lightning bolt, metal armour).

### US3 – The outfits look the same in every book (P2)

Settings → Characters → "Add Super Dishu and Captain Ruva" adds them as draft series characters. Nothing is drawn
until I tap "Make reference pictures" (the usual cost shown before drawing). Once locked, superhero books are drawn
from these outfit pictures instead of the everyday Dishu and Ruva pictures; other books are unchanged.

## Requirements

- FR-001 `Book.Superheroes`; `NewIdea.Superheroes`.
- FR-002 `BookDefaults.SuperheroLook` and `SuperheroRules` (Settings → Book defaults), added only to superhero books.
- FR-003 Prompts: `{{Superheroes}}` in the page list, `{{CostumeRule}}` in the picture and cover checks (empty in
  other books, so they read as before).
- FR-004 `CharacterStudio.AddSuperheroesAsync`; `CharacterReferences` prefers the series' locked characters for a
  superhero book.
- FR-005 `BookVersion.Hero` grows to 1200 characters to hold the heroes plus their outfits.
- No new AI calls of their own; outfit reference pictures only on the owner's tap.
