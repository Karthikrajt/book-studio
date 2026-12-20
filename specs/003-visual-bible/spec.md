# Feature Specification: Visual bible (Phase 3)

**Feature folder**: `specs/003-visual-bible`

**Created**: 2026-12-20

**Status**: Approved 2026-12-20, with both recommended answers (1a and 2a)

**Input**: Phase 3 of `docs/IMPLEMENTATION-ROADMAP.md`: a versioned, approvable visual bible per book (style,
palette, lighting, backgrounds, characters, rules, things to avoid), made as validated JSON from the book's details.
It is stored on `BookVersion` (JSON column) or in a small table, whichever is the smaller schema change. It grows
today's `BookVersion.Hero` and the brand heroes in `BookDefaults.Heroes`. It is shown at Gate 1, so the owner
approves it with the idea. Cost: one text call.

## Why

Today the only thing that keeps a book's pictures alike is one sentence about the main character
(`BookVersion.Hero`) and the fixed words of the line-art prompt. Each page is drawn on its own, so line weight,
amount of detail, backgrounds and the cover's colours can drift from page to page. The Phase 0 report lists "pages
can draw the heroes differently" as a risk. A short, written "look of the book", agreed once at Gate 1 and sent with
every picture, is the cheapest fix. It also prepares for Phases 4–6 (character references, page engine, covers).

## User Scenarios & Testing *(mandatory)*

### User Story 1 – Every book has a written look that I approve at Gate 1 (Priority: P1)

When a new idea is prepared, the app also writes the book's visual bible:

- **Style:** one or two sentences, such as "cute rounded cartoon, chunky shapes, big friendly eyes".
- **Line rules:** outline weight, how much detail, how much white space.
- **Backgrounds:** how busy the backgrounds are, and what kind of places they show.
- **Cover palette:** 4 to 6 colours, with names and hex values.
- **Cover lighting:** for example, warm morning light.
- **Characters:** each one's look.
- **Rules:** up to 8 short rules.
- **Things to avoid:** up to 8.

Gate 1 shows it in a "Look of the book" card. Approving the idea approves the bible with it.

**Why this priority**: this is the phase's purpose. Without it nothing below has anything to use.

**Independent Test**: with fake models, a new idea reaches Gate 1 with a bible that passes its schema. The card
shows the style, the palette swatches, the characters, the rules and the things to avoid. A "visual bible" cost row
is recorded for the book.

**Acceptance Scenarios**:

1. **Given** a new idea, **When** it is prepared, **Then** the book's version has a bible that passes the
   `book.visual-bible` schema. There is one extra text call, guarded and costed like every other call.
2. **Given** the brand heroes in Settings, **When** the bible is made, **Then** its characters are the brand heroes
   word for word, whatever the AI wrote.
3. **Given** an invalid bible answer twice, **When** the idea is prepared, **Then** the book stops with the usual
   clear note, as for the page list in Phase 2. Nothing half-made is saved.
4. **Given** I approve the idea, **When** the Gate 1 approval is recorded, **Then** its note names the bible version
   I saw.

---

### User Story 2 – Every picture is drawn from the bible (Priority: P1)

The line-art prompt and the cover-art prompt get a `{{VisualBible}}` fill-in. It holds the style, line rules,
backgrounds, rules and things to avoid. The cover also gets the palette and lighting.

**Why this priority**: a bible that no picture uses is only paperwork.

**Independent Test**: with a recording fake image model, the prompt for page 3 contains the bible's style and its
rules. The cover prompt also contains the palette.

**Acceptance Scenarios**:

1. **Given** a book with a bible, **When** a page is drawn or redrawn, **Then** the prompt contains the bible's
   text.
2. **Given** a book made before this phase (no bible), **When** a page is redrawn, **Then** the prompt is exactly as
   it is today.
3. **Given** a bible palette, **When** the colouring interior is drawn, **Then** the palette is *not* sent, because
   the pages stay black and white.

---

### User Story 3 – I can change the look before approving (Priority: P2)

At Gate 1 I can edit any part of the bible, or ask for a new one with a note, such as "softer, more baby-like".
An edit makes a new book version and is recorded as a human edit. A redo is one guarded, paid text call.

**Independent Test**: an edit to the style creates version N+1 with the new style, and a `HumanEdit` row with
field "Visual bible", the text before and the text after. The previous version is unchanged.

**Acceptance Scenarios**:

1. **Given** the bible at Gate 1, **When** I save a change, **Then** a new version holds it and the old version is
   untouched.
2. **Given** a redo note, **When** I ask for a new bible, **Then** only the bible is made again: the page list and
   the sample page stay.
3. **Given** the monthly limit is reached, **When** I ask for a new bible, **Then** nothing is called and I see the
   usual limit message.

---

### User Story 4 – A series keeps one look (Priority: P2)

The next book in a series starts from the bible of the series' latest book that passed Gate 1. That costs nothing,
because no AI call is made. I can still edit it or ask for a new one at Gate 1.

**Independent Test**: book 2 of a series, whose book 1 was approved at Gate 1, reaches Gate 1 with book 1's bible
and no "visual bible" cost row.

## Edge Cases

- Books made before this phase have no bible. Everything they do works as today, and nothing is made for them
  after the fact.
- A bible is never changed after Gate 1. A Gate 2 redraw uses the bible of the version it redraws, so a book's
  pages agree with each other.
- A prompt the owner edited in Settings keeps its own wording. `{{VisualBible}}` reaches only prompts still on
  built-in wording (the Phase 2 rule). Owner-edited line-art or cover prompts simply don't use the bible, until the
  owner adds `{{VisualBible}}` to them.
- Bible text goes through the same safety word list as the page list. A known character, brand or real person in
  the bible is flagged on the Gate 1 card.
- Story books (not built yet) will use the same bible. Nothing in it is specific to colouring books.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `BookVersion` MUST gain a nullable `VisualBibleJson`, copied by `CopyAsNext`, so the bible is
  versioned with the book.
- **FR-002**: A new built-in prompt `book.visual-bible` (category Planning, JSON, with a schema and sample
  fill-ins) MUST make the bible through `AiGateway.PromptJsonAsync`. That gives the Phase 2 check, one retry and the
  stop note.
- **FR-003**: Brand heroes from Settings MUST replace the bible's characters word for word. `BookVersion.Hero` stays
  as it is today.
- **FR-004**: `colouring.line-art` and `colouring.cover-art` MUST gain `{{VisualBible}}`, with the old wordings
  under `replaces`. The fill-in is empty when a book has no bible, so old books render exactly as today.
- **FR-005**: Gate 1 MUST show the bible and let the owner edit it, or redo it with a note. An edit makes a new
  version and a `HumanEdit` row.
- **FR-006**: The Gate 1 approval MUST record which bible was approved. (Built: the existing `Approval.VersionNumber`
  names the book version, which holds the bible, so the note needs no extra text.)
- **FR-007**: The next book in a series MUST start from the latest Gate-1-approved bible in that series, without an
  AI call.
- **FR-008**: The Gate 1 cost estimate MUST include the bible call. A series book that copies its bible makes no
  call.
- **FR-009**: Existing behaviour stays: all existing tests pass, and books made before this phase open, redraw and
  publish as before.

### Key Entities

- **BookVersion** (existing): gains `VisualBibleJson` (nullable text).
- **VisualBible** (a Core record, not a table): Style, LineRules, Backgrounds, Palette (name and hex), Lighting,
  Characters (name and look), Rules, Avoid. It is read from and written to JSON, with a `PromptText(forCover)`
  helper.
- **PromptTemplate** (existing): one new built-in row, `book.visual-bible`.
- **HumanEdit** and **Approval** (existing): an edit and the Gate 1 approval record the bible.

## Success Criteria *(mandatory)*

- **SC-001**: Every new book reaches Gate 1 with a bible that passes its schema, or stops with a clear note.
- **SC-002**: Every page and cover prompt of a new book contains its bible. Old books' prompts are unchanged
  (tested).
- **SC-003**: The bible is readable and editable on a 390 px screen.
- **SC-004**: `dotnet build` and `dotnet test` pass. There is one additive migration (one nullable column), and no
  new package, interface or table.

## Assumptions

- **Expected AI cost**: one text call per new book. That is about ₹0.5–1 at today's prices (roughly 1,500 words in
  and 600 out), against a ₹150 book limit. A redo costs the same. A series book that copies its bible costs ₹0. The
  pictures cost the same as today, because the prompts grow by only about 80 words.
- The look is written in English, because image models follow English best, whatever the book's language.
- Out of scope: reference pictures (Phase 4), the page engine's consistency check (Phases 5 and 8), cover layout
  (Phase 6), and changing the bible after Gate 1.

## Clarifications

Answered by the owner on 2026-12-20: both recommended answers (1a and 2a).

1. **Where the bible is made**:
   - (a) *recommended*: its own prompt, right after the page list. It costs about ₹0.5–1 per book, can be redone on
     its own and can be edited in Settings.
   - (b) inside the page-list answer. That costs ₹0 extra, but the answer is bigger and harder to check, and the
     bible can't be redone without a new page list.
2. **Series**:
   - (a) *recommended*: the next book in a series starts from the series' last approved bible, with no AI call.
   - (b) every book gets a new bible.
