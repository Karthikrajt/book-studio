# Feature Specification: Centralised prompt management (Phase 2)

**Feature folder**: `specs/002-prompt-management`

**Created**: 2026-12-20

**Status**: Draft, waiting for the owner's approval ("approve Phase 2")

**Input**: Phase 2 of `docs/IMPLEMENTATION-ROADMAP.md`: extend `PromptTemplate` (not a new prompt system) with a
category, system and user text, model settings, an output format and JSON schema, `{{Variable}}` fill-ins next to
today's `{name}` ones, an answer validator in `PromptLibrary`, a "try this prompt" button with its cost shown, and
side-by-side version comparison in Settings. Adds a `{{Language}}` variable, the first step to Tamil. Recommended in
`docs/architecture/PHASE-0-REPORT.md` section H.3.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – A bad AI answer never spoils a book (Priority: P1)

Every prompt that expects JSON (page list, listing, idea suggestions, text check) has a stored schema. The answer is
checked against it before anything is saved. If it doesn't fit, the app asks once more (a guarded, paid call); if the
second answer is also wrong, the step stops with a clear note on the book saying which field was wrong.

**Why this priority**: today a page list with a missing field or a wrong type can throw deep in parsing, or quietly
save a half-empty book. Phase 3 (visual bible) depends on answers that are known to be valid.

**Independent Test**: a fake text model that returns `{"pages": "oops"}` once and then a good answer: the book still
reaches Gate 1, two cost rows are recorded. With two bad answers, the book stops with "The AI's answer didn't match
the expected format: pages must be a list".

**Acceptance Scenarios**:

1. **Given** a page-list answer missing `pages`, **When** Gate 1 is prepared, **Then** one retry is made and, if it
   is valid, the book continues as today.
2. **Given** two invalid answers in a row, **When** Gate 1 is prepared, **Then** nothing is saved to the book, the
   status note names the problem, and an alert is raised.
3. **Given** a valid answer, **When** it is checked, **Then** behaviour and cost are exactly as today (no extra call).

---

### User Story 2 – I can see what a prompt does before books use it (Priority: P1)

In Settings → AI prompts, each prompt has a **Try it** button. I see the estimated cost first, then the filled-in
prompt, the AI's answer, whether the answer matches the expected format, and what it cost. Text, picture and check
prompts can all be tried (a picture prompt shows the picture).

**Why this priority**: editing a prompt today is blind: I only find out it is wrong when a real book fails.

**Independent Test**: with fake models, "Try it" on `colouring.page-list` shows a valid answer, ₹0 cost and a "matches
the expected format" line; a Cost row with purpose "prompt test" and no book is written.

**Acceptance Scenarios**:

1. **Given** a prompt with sample fill-ins, **When** I press Try it, **Then** I see the estimate and must confirm
   before a paid call is made.
2. **Given** the monthly limit is reached, **When** I press Try it, **Then** nothing is called and I see the usual
   limit message.
3. **Given** I am editing unsaved wording, **When** I press Try it, **Then** the unsaved wording is tried, without
   saving a version.

---

### User Story 3 – I can compare two versions of a prompt (Priority: P2)

Under "Earlier versions", I can pick any two versions and see them side by side (stacked on the phone) with added
words highlighted green and removed words struck through red, plus which books and pictures each version made.

**Acceptance Scenarios**:

1. **Given** versions 2 and 4 of a prompt, **When** I compare them, **Then** the changed words are marked.
2. **Given** a version used by 3 books, **When** I look at it, **Then** I see "Used for 3 books, 87 pictures".

---

### User Story 4 – Prompts are organised and carry their own settings (Priority: P2)

Prompts are grouped by category (Ideas, Planning, Drawing, Covers, Checks, Listings, Service tests). A text prompt
can have a separate system part (the standing instructions) and its user part, a temperature and an answer length
limit, all editable and versioned together.

**Acceptance Scenarios**:

1. **Given** the Settings screen, **When** I open AI prompts, **Then** they are grouped under category headings.
2. **Given** a prompt with a system part, **When** it is sent, **Then** the provider receives a system message and a
   user message; without one, the request is exactly as today.
3. **Given** I change only the temperature, **When** I save, **Then** a new version is made and the old one kept.

---

### User Story 5 – Each book has a language, ready for Tamil (Priority: P3)

New idea has a **Language** choice (English by default). Prompts that write words for the book get a `{{Language}}`
fill-in, so the AI writes in that language. In this phase only English can be chosen for print: Tamil letters need
the Tamil font that Phases 6–7 add (see Clarifications).

**Acceptance Scenarios**:

1. **Given** a new book, **When** I don't change anything, **Then** its language is English and every prompt reads
   exactly as it does today, apart from the language line.
2. **Given** an older book (made before this phase), **When** it is regenerated, **Then** it uses English.

### Edge Cases

- A prompt the owner edited is never changed by an upgrade: the new fields start empty for it (behaviour unchanged),
  and the built-in system parts and schemas are only added to prompts still on a built-in wording (the existing
  `replaces` rule).
- `{{Language}}` and `{language}` are both accepted; `{{Name}}` is matched without caring about capitals. An unknown
  fill-in is left in place and listed as a warning when saving, as today.
- Wording that removes a fill-in the code needs still shows the existing warning; saving a schema that isn't valid
  JSON is refused.
- Image and vision prompts have no schema (vision answers keep their own fixed pass/notes format).
- Old assets keep their recorded `PromptKey` and `PromptVersion`; old versions are never edited.
- "Try it" never touches a book, never moves a status and never counts towards a book's limit (it counts towards the
  monthly limit).

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `PromptTemplate` MUST gain optional `Category`, `SystemText`, `Temperature`, `MaxOutputTokens`,
  `OutputFormat` (text, JSON, image, vision) and `JsonSchema` fields, all versioned with the wording.
- **FR-002**: `PromptTemplate.Render` MUST fill `{{Name}}` (case-insensitive) as well as `{name}`, and never turn
  `{{Name}}` into `{value}`.
- **FR-003**: `PromptLibrary` MUST validate a JSON answer against the prompt's schema (types, required fields, list
  sizes, text length) and return the problems in plain words. No new package: a small checker for the subset of JSON
  Schema the built-in schemas use.
- **FR-004**: Every caller that parses a JSON answer (`PrepareIdeaAsync`, `ListingBuilder`, idea suggestions) MUST validate first, retry once on an invalid answer through `AiGateway`, and stop with a clear note if
  the retry is also invalid.
- **FR-005**: `TextRequest` MUST carry the optional system text and temperature; `OpenAiClient` sends them only when
  set. Fakes ignore them. Requests without them are byte-for-byte as today.
- **FR-006**: Settings MUST offer Try it (estimate, confirm, answer, validation, actual cost) for every prompt, using
  sample fill-ins stored with the prompt, through `AiGateway` with purpose "prompt test" and no book.
- **FR-007**: Settings MUST compare any two versions of a prompt word by word, and show how many books and assets
  each version made.
- **FR-008**: Settings MUST group prompts by category and let the owner edit the system part, temperature and answer
  length with the wording.
- **FR-009**: New idea MUST offer a Language (English default; stored in the existing `Book.Language`), and the
  built-in prompts that write book text MUST include `{{Language}}`.
- **FR-010**: Existing behaviour stays: all existing tests pass; books made before this phase open, regenerate and
  publish as before.

### Key Entities

- **PromptTemplate** (existing): gains the fields in FR-001 and `SampleValues` (JSON of example fill-ins for Try it).
- **Book.Language** (existing column, already "English"): now chosen on New idea.
- **Cost** (existing): "prompt test" rows with no book.

## Success Criteria *(mandatory)*

- **SC-001**: An invalid JSON answer never reaches the database: covered by tests for every JSON prompt.
- **SC-002**: The owner can try any prompt from the phone in under a minute and see its cost before paying.
- **SC-003**: Two versions of any prompt can be compared on a 390 px screen.
- **SC-004**: `dotnet build` and `dotnet test` pass; one additive migration; no new package, interface or table.

## Assumptions

- **Expected AI cost**: ₹0 extra per book when answers are valid. An invalid answer costs one more text call
  (about ₹0.5–2). Try it costs what one call costs (about ₹1 for text, about ₹5 for a picture at today's prices) and
  only when the owner presses it.
- The owner reviews on a phone; Settings stays one page with collapsible sections.
- Out of scope: the visual bible (Phase 3), reference images (Phase 4), Tamil fonts and layout (Phases 6–7), prompt
  A/B testing, sharing prompts between installs.

## Clarifications

Questions for the owner before or at approval (the plan assumes the recommended answer):

1. **Tamil in this phase**: (a) *recommended*: the Language field is added and wired, but only English is offered
   until Phases 6–7 add the Tamil font; (b) offer Tamil now for the text and Gate 1, knowing the print files will
   show empty boxes until Phase 6–7.
2. **Invalid answers**: (a) *recommended*: retry once automatically, then stop; (b) stop at once and let the owner
   restart.
