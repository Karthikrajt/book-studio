# Feature Specification: Illustration intelligence

**Feature folder**: `specs/025-illustration-intelligence`

**Created**: 2026-12-23

**Status**: Approved 2026-12-23 (decision card "Approve, with picture test"). The owner's brief calls this "Phase 24";
that number was already used by superhero stories, so it is Phase 25 here.

## Why

The app draws every page, but the pictures are not yet at the level of a printed children's book. Characters drift
between pages, supporting characters are forgotten, story pages never receive the book's colours and light, and the
check of a picture never sees what the character should look like.

## User Scenarios & Testing

### US1 – I can compare pictures before and after a change (P1)

Settings → Picture test draws five fixed short books (animal, fantasy, superhero, mystery comic, how to draw; four
pages each) with the drawing code of that day. I see the estimate first and confirm it. The words never change
between sets. A test book can never be published and is not in my Books list.

### US2 – Characters look the same on every page (P1)

Every character in the story, not only Dishu and Ruva, has a profile (face, hair, clothes, height, things that must
never change). The pictures I approved are sent for the characters on that page. They are never replaced by the app.

### US3 – Every page is planned like a picture-book spread (P1)

Who is there, what they do and feel, the place, the time of day, the camera and where the words go come from the
story's outline. Neighbouring pages do not repeat the same view.

### US4 – Bad pictures are found and fixed with the right correction (P1)

Plain technical checks (size, blank, borders) are separate from the AI's opinion. The AI compares a page with the
approved pictures. A redraw says exactly what was wrong, and keeps the earlier picture. A page I locked or accepted
stays as it is.

### US5 – I can see what was made, why and for how much (P2)

Each picture keeps its model, size, quality, references, reason, time and cost. I can compare its versions.

## Requirements

- FR-001 The test scripts are fixed. Changing one after a set was made makes the sets impossible to compare.
- FR-002 All test pictures together cost at most ₹600, on top of the normal spending guards.
- FR-003 A set does not start while the brand's heroes have no locked pictures or while the stand-in AI is in use.
- FR-004 A set that stopped goes on where it was. No picture is paid for twice.
- FR-005 No change to how pictures are drawn goes live before the owner has made the "before" set.
- FR-006 No picture call bypasses `AiGateway`. Automated tests never call a real AI.
- FR-007 The database change is additive. Books made earlier keep working.
- FR-008 What a provider can't do (reference pictures, sizes) is shown, not hidden.
- FR-009 Pictures of story books contain no words; the app prints them.
- FR-010 The owner chooses the drawing model and picture size after seeing the test pictures.

## Success criteria

- SC-001 The owner scores pairs of old and new pictures without knowing which is which. An improvement is claimed
  only if those scores show it.
- SC-002 Every book type still goes through its three gates.
