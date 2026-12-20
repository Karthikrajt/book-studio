# Feature Specification: Character references (Phase 4)

**Feature folder**: `specs/004-character-references`

**Created**: 2026-12-20

**Status**: Approved 2026-12-20, with both recommended answers (1a and 2a)

**Input**: Phase 4 of `docs/IMPLEMENTATION-ROADMAP.md`. Use the existing `Character` and `Series.Characters` tables
and `AssetKind.CharacterReference` for each character's description, versions, approval, lock and reference sheets
(front, side, full body, expressions). Extend `ImageRequest` with optional reference pictures and use them where the
provider supports it. Dishu and Ruva become the first locked brand characters. Cost: about 3–5 pictures per
character, made once.

## Why

Today a character is only words: the brand heroes paragraph in Settings, or the one sentence in a book's visual
bible. Each page is drawn from those words alone, so Dishu's hair, face and shirt can change from page to page and
from book to book. Image models keep a character far more alike when they are also shown pictures of it. Making a
small set of approved reference pictures once, and sending them with every drawing, is the next step after the
visual bible (Phase 3).

**Provider check (2026-12-20)**: OpenAI's image edit endpoint (`POST /v1/images/edits`) takes up to 16 input
pictures (`images`, each as an `image_url` data URL) together with a prompt. It works with the image models the app
uses (`gpt-image-2.6-flare`, `gpt-image-2.6-sunburst` and the 2.5 models), and accepts the same sizes and qualities
as today. The `input_fidelity` setting is legacy and is left out for GPT Image 2 and later. Source:
https://developers.openai.com/api/reference/resources/images/methods/edit.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – I keep a list of my characters (Priority: P1)

Settings has a **Characters** section listing each character with its name, its description, whether it is a brand
character (in every book) or belongs to one series, its version and its state (Draft, Ready to approve or Locked).
I can add a character, or change a draft's name and description.

On first start, Dishu and Ruva are added as draft brand characters, using the descriptions in today's brand heroes
text.

**Independent Test**: a fresh database has Dishu and Ruva as draft brand characters. Adding "Kiki the kite" to the
series "Sky Friends" shows it under that series.

---

### User Story 2 – Each character gets an approved reference sheet (Priority: P1)

For a draft character I press **Make reference pictures**. I see the estimated cost first. The app then draws 4
pictures in the house style, one per view:

- front;
- side;
- full body;
- expressions (happy, surprised, thinking and sleepy, side by side).

I can redraw one view with a note, then **Approve and lock**. A locked character can't change. To change one, I
start a **new version**: it begins as a draft copy, the locked version's pictures stay on file, and books keep the
version they were drawn with.

**Independent Test**: with fakes, "Make reference pictures" writes 4 `CharacterReference` assets and 4 cost rows
with no book. Approving locks the character, and any later change to that version is refused.

**Acceptance Scenarios**:

1. **Given** the monthly limit is reached, **When** I ask for pictures, **Then** nothing is drawn and I see the usual
   limit message.
2. **Given** a view has been redrawn 3 times, **When** I ask again, **Then** I'm refused, as for pages.
3. **Given** the sheet's check finds text, a logo or something scary in a view, **When** I look at the sheet,
   **Then** that view is marked and Approve is disabled until it is redrawn.

---

### User Story 3 – Every drawing shows the locked characters (Priority: P1)

When a page or a cover is drawn for a book that uses locked characters, their reference pictures are sent with the
prompt: the front and full-body views, at most 2 pictures per character and 4 in all. The prompt says who is who.
Brand books use the locked brand characters, and a series book also uses its series' locked characters. Each
drawing records which character versions it used.

**Independent Test**: a recording fake image model receives the 4 reference pictures for a brand book with Dishu and
Ruva locked. A book with no locked characters gets exactly today's request, with no references.

**Acceptance Scenarios**:

1. **Given** no locked characters, **When** pages are drawn, **Then** nothing changes from today.
2. **Given** the image service is set to a model that can't take pictures, **When** pages are drawn, **Then** they are
   drawn as today from words alone, and Settings says so.
3. **Given** a character is changed to a new version mid-book, **When** a page of that book is redrawn, **Then** it
   still uses the version the book started with.

## Edge Cases

- Characters invented by the AI for a single book (the hero in its visual bible) stay words only. Only characters I
  add or approve get pictures.
- Reference pictures are in full colour, so covers match. Colouring pages still ask for black-and-white line art,
  and the existing picture check still catches grey or colour.
- A deleted character is never removed: it is archived, because old books point to its pictures.
- The brand heroes text in Settings stays the words sent with every prompt. Locking Dishu and Ruva doesn't change
  it, and Settings offers to update it from their descriptions.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `Character` MUST gain `Version`, `State` (Draft, Locked, Archived), `IsBrand`, `ApprovedAt`/`ApprovedBy`
  and `CreatedAt`. A new version is a new `Character` row sharing a `LineageId` with the old one, which is never
  changed.
- **FR-002**: `Asset` MUST gain a nullable `CharacterId` and `View` for reference pictures. Page and cover assets MUST
  record the character versions used (a nullable `ReferenceCharacterIds` text column).
- **FR-003**: A new built-in image prompt, `character.sheet`, with `{{Name}}`, `{{Description}}`, `{{View}}` and
  `{{Note}}`, MUST make each view through `AiGateway`, with a cost row with no book. A new vision prompt,
  `character.sheet-check`, MUST check each view. (Built: `{{VisualStyle}}` was dropped, because the house style is
  written into the prompt itself and can be changed in Settings.)
- **FR-004**: `ImageRequest` MUST gain optional reference pictures. `OpenAiClient` MUST send a request with
  references to `images/edits` and a request without them to `images/generations`, exactly as today. The fakes
  record the references.
- **FR-005**: `DrawPageAsync` and `PaintCoverAsync` MUST add the locked characters' references, as described in
  User Story 3, and record them.
- **FR-006**: Spending guards MUST cover sheets and redraws (at most 3 redraws per view). The cost estimate for a
  drawing with references MUST include the extra cost of the input pictures (configurable,
  `Ai__OpenAi__ImageReferenceUsd`).
- **FR-007**: Dishu and Ruva MUST be seeded as draft brand characters once. The owner makes their pictures and
  locks them.
- **FR-008**: Existing behaviour stays: all tests pass, and books and drawings made before this phase are unchanged.

## Success Criteria *(mandatory)*

- **SC-001**: Dishu and Ruva can be drawn, approved and locked from the phone in a few minutes, for about ₹40 in all.
- **SC-002**: Every new page of a brand book is drawn with the locked references (tested with fakes).
- **SC-003**: Books without locked characters send byte-for-byte the same requests as today (tested).
- **SC-004**: `dotnet build` and `dotnet test` pass. There is one additive migration, and no new package or table.

## Assumptions

- **Expected AI cost**:
  - About ₹4.5 per reference picture at today's medium-quality price, so about ₹18 per character and about ₹36 for
    Dishu and Ruva, made once.
  - Each page drawn with references also pays for its input pictures. That is about ₹0.5–1.5 more per page at
    today's prices: roughly ₹15–45 more for a 30-page book, plus about 30% for redraws, inside its ₹150 limit.
  - Checked before Part 3: a reference picture is about 1,024 input tokens at $8 per million, about ₹0.75–0.8 each,
    so the first guess was low. On 2026-12-20 the owner chose 1 picture per character with each page (full body),
    about ₹1.6 more per page for Dishu and Ruva. Settings → Books can change it to 0 (cover only) or 2.
- Phase 5 (the page engine) builds on this: choosing which characters are in which page, and a likeness check.
- Out of scope: per-page character choice (Phase 5), a likeness check (Phase 8), and uploading my own drawings of a
  character (could follow later).

## Clarifications

Answered by the owner on 2026-12-20: both recommended answers (1a and 2a).

1. **How many reference pictures per character?**
   - (a) *recommended*: 4 separate views (front, side, full body, expressions), about ₹18 per character. Each view
     can be redrawn on its own.
   - (b) one combined sheet with all views in a single picture, about ₹4.5. It is cheaper, but the small views are
     less exact and the sheet can only be redrawn as a whole.
2. **Which drawings get the references?**
   - (a) *recommended*: every page and the cover of books that use locked characters. That costs about ₹0.5–1.5 more
     per page, and every page is more alike.
   - (b) the cover only, to start with. That costs almost nothing extra, but the inside pages stay words only until
     Phase 5.
