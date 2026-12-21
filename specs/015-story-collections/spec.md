# Feature Specification: Story collection books, made story by story (Phase 15)

**Feature folder**: `specs/015-story-collections`

**Created**: 2026-12-21

**Status**: Built 2026-12-21 (the owner said "Go head" after Phase 14 shipped). Builds on Phase 14 (picture story
books), which it reuses. See "Build notes" in [plan.md](plan.md) for what changed from this plan.

**Input**: The owner, 2026-12-21: the colourful picture story book is planned on its own (Phase 14). A book of
several stories is planned separately: the owner gives the concept for each story; each story is made first and
approved before the app goes on to the next; and the story picture chart is kept the same until the last story.
The owner added: bedtime stories are **just an example**, so this plan works for any kind of story book.

## Why

A story collection is several short stories in one book: bedtime stories, stories with a good habit or value,
festival stories, everyday adventures, first-learning stories, or anything the owner chooses. It is the
`StoryCollection` book type that is already in the database and switched off on New book. It differs from a picture
story book in three ways:

- **The owner gives the idea for every story**, not just the book.
- **Story by story**: one story is written and drawn, the owner approves it, and only then does the app make the
  next one. Money is never spent on story 5 while story 4 is still wrong, and the owner can change the next
  concepts after reading the earlier stories.
- **One picture chart for the whole book**: Dishu, Ruva, every other character, the places and the key things are
  fixed once, at the start, and every picture in every story is drawn with that chart until the last page.

## Kinds of story book

The owner picks a **kind** for the book. The kind only sets the tone, length and checks the writer follows; the
flow is the same for every kind. Kinds are a list in Settings (`BookDefaults.StoryKinds`), so the owner can edit
them or add new ones without code. The starting list:

| Kind | Tone and ending | Extra check |
| --- | --- | --- |
| Bedtime | calm and gentle, ends with the characters falling asleep safe and happy | nothing exciting or loud at all |
| Good habits and values | a small everyday problem, kindness or sharing solves it | the lesson is shown, not preached |
| Festivals | an Indian festival through the brothers' day (Pongal, Diwali, Onam…) | customs described respectfully and correctly |
| Everyday adventures | fun, curious, a little surprising, always safe | no danger, no getting lost alone |
| First learning | numbers, colours, shapes or animals inside the story | the facts are correct for the age range |
| Custom | the owner's own description of the tone | only the usual safety check |

## Flow

```mermaid
flowchart TD
    A([New book: Story collection<br/>kind, theme, ages, language]) --> A2[You type a concept for each story<br/>or ask for suggestions to fill gaps]
    A2 --> C[Look of the book, about ₹1<br/>colours suit the kind<br/>Dishu and Ruva locked]
    C --> D{{Gate 1: kind, concepts, story order,<br/>pictures per story, estimated cost}}
    D -- Redo with a note --> A2
    D -- Reject --> R([Rejected])
    D -- Approve --> P[Story picture chart for the whole book<br/>about ₹6]
    P --> Q{{You approve the chart}}
    Q -- Redraw with a note --> P
    Q -- Use this chart --> S[Story N: write the words<br/>from your concept, about ₹2<br/>in the tone of the kind]
    S --> SC[Check: safe for children,<br/>fits the kind, both heroes, length]
    SC --> W{{You approve story N's words}}
    W -- Redo with a note,<br/>or edit the words --> S
    W -- Approve --> PI[Draw story N's pictures<br/>2 by default, about ₹7 each<br/>always with the chart]
    PI --> PC[Check each picture<br/>against the chart]
    PC --> PW{{You approve story N's pictures}}
    PW -- Redraw one picture --> PI
    PW -- Approve --> N{More stories?}
    N -- Yes: next concept,<br/>you can change it first --> S
    N -- No --> H[Draw the cover, about ₹7]
    H --> I[Lay out the book<br/>contents page, each story<br/>starts on a new page]
    I --> J{{Gate 2: final look at the whole book}}
    J -- Reopen one story --> S
    J -- Reject --> R
    J -- Approve --> L{{Gate 3: listing}}
    L -- Reject --> R
    L -- Approve --> O([KDP pack and Etsy draft,<br/>then Live])
```

A rendered copy of this diagram is in `docs/architecture/story-collection-flow.png`.

## User Scenarios & Testing *(mandatory)*

### US1 – I choose the kind, give the concept for every story and approve the plan (Priority: P1)

On **New book** I choose **Story collection**, pick the kind (for example Bedtime or Festivals), and type the book's
theme ("Festival days with Dishu and Ruva"), the age range, the language (English by default, Tamil if I pick it)
and one line for each story, for example:

1. Dishu and Ruva help Grandma draw the Pongal kolam.
2. Ruva's first Diwali sparkler, held with Appa.
3. The Onam flower carpet that the rain almost washed away.

I can leave lines empty and tap **Suggest the rest** (one text call, about ₹1); suggestions only fill empty lines
and I can change them. 6 to 15 stories; 10 by default.

**Gate 1** shows the kind, the theme, the numbered concepts in order, pictures per story (1 to 3; 2 by default),
the characters that will go on the chart, and the estimated cost. Approve, Redo with a note, or Reject. Nothing has
been drawn yet.

**Independent test**: a book with 10 concepts reaches Gate 1 with 10 story slots in my order and my words, the
kind, an estimate, and no image call.

---

### US2 – One picture chart for the whole book (Priority: P1)

Exactly as in Phase 14 (US2a): after Gate 1 the app draws one **story picture chart** (Dishu and Ruva from their
locked pictures, every other character named in my concepts, the main places and key things, in the book's
colours). I approve it or redraw it with a note. Every picture in every story is drawn with this chart and both hero
pictures, and checked against it, until the last story. Characters that first appear in a later concept are added
to the chart before that story (one chart redraw, shown to me for approval; earlier stories keep their pictures).

---

### US3 – Each story is made and approved before the next one starts (Priority: P1)

For each story, in order:

1. **Words**: the app writes the story from my concept in the tone of the kind (about 400 to 700 words for ages 3–6,
   a five-minute read; short sentences). The story is checked for children's safety, the kind's extra check, both
   heroes present, and length.
2. **I read the words**: Approve, Redo with a note ("make Ruva braver"), or edit the words myself (a `HumanEdit`,
   free).
3. **Pictures**: only after I approve the words, the app draws the story's pictures (the opening picture and one
   inside picture by default), each with the chart, each checked.
4. **I look at the pictures**: Approve, or redraw one picture with a note (about ₹7, cost shown).
5. The story is **approved and locked**, and the app moves on to the next concept. Before it does, I can change,
   reorder or delete the upcoming concepts.

While a story waits for me, the book shows **Waiting for you: story 3 words** on Today and on the book page, and
I get the usual alert. Nothing is spent while it waits.

**Independent test**: with fake models, a 3-story book writes story 1 and stops; no story-2 call happens until
story 1's words and pictures are approved; editing story 1's words makes a `HumanEdit` with no AI call; approving
story 3 starts the cover and layout.

**Acceptance scenarios**:

1. **Given** story 2's words are waiting, **When** I change concept 3, **Then** story 3 is written from the new
   concept.
2. **Given** a story's words have had 3 redos, **When** I ask for a 4th, **Then** it is refused (hard rule 2), and I
   can edit the words myself instead.
3. **Given** the next story would pass the ₹300 book limit, **When** the app reaches it, **Then** it stops and asks
   for my OK, as for every book.
4. **Given** the kind is Bedtime, **When** a story has a loud chase, **Then** the kind's check fails it before I see
   it, and it is rewritten once automatically.

---

### US4 – A finished collection with a contents page (Priority: P1)

After the last story the app draws the cover (with the Phase 14 / PR #39 cover rules) and lays out the book in the
Phase 14 square colour format: title page, copyright and dedication, "Meet Dishu and Ruva", a **contents page** with
each story's title and page number, then each story starting on a right-hand page with its opening picture, its
words in large Nunito (or Noto Sans Tamil) with the inside picture placed between paragraphs, and a short closing
line chosen by the kind (for Bedtime, "Goodnight"). The back matter is the same as Phase 14.

**Gate 2** is a final look at the whole book: every story was already approved, so it shows the cover, the contents
and each story, and lets me reopen one story (which goes back through US3 for that story only). Gate 3 and
publishing are the same as every book.

## Requirements

- **FR-001** "Story collection" (the existing `StoryCollection` type) becomes selectable on New book, with a kind.
- **FR-002** Kinds, their tone, closing line and extra check are data in `BookDefaults.StoryKinds`, editable in
  Settings; adding a kind needs no code.
- **FR-003** Book status moves are unchanged: the story-by-story loop runs inside `Generating`; per-story approvals
  are recorded but do not replace Gates 1, 2 and 3.
- **FR-004** No story's words are written before the previous story is approved; no story's pictures are drawn
  before its words are approved.
- **FR-005** Every picture is drawn with the book's approved chart and both hero pictures, from the first story to
  the last.
- **FR-006** All paid calls go through `AiGateway` (₹300 story limit, monthly limit, 3 redos per picture and per
  story's words, cost row first).
- **FR-007** Story words are set by the app, never painted; only the cover may have painted words (constitution
  1.1.0).
- **FR-008** New prompts are versioned rows editable in Settings; new book wording ("Contents", closing lines) is in
  `BookDefaults`.

## Costs (₹, at today's settings)

Picture with the chart and both hero pictures about ₹7.2 (with its check); story words about ₹2; checks under ₹1.
The kind does not change the cost.

| Item | Cost |
| --- | --- |
| Concept suggestions (only if asked) | about ₹1 |
| Look of the book, listing, checks | about ₹3 |
| Story picture chart | about ₹6.4 |
| 10 stories × words | about ₹20 |
| 10 stories × 2 pictures | 20 × ₹7.2 = ₹144 |
| Redraw allowance (30% of pictures, estimate only) | about ₹43 |
| Cover | about ₹7.2 |
| **Estimate shown at Gate 1** | **about ₹225** |
| Likely real cost with no redraws | about ₹182 |

- 1 picture per story: about ₹130. 3 pictures per story: about ₹320, above the ₹300 limit, so the app asks for my OK
  before it passes ₹300 (or I raise the limit in Settings).
- A redo of a story's words: about ₹2. A picture redraw: about ₹7.2. Editing words myself: free.
- Because stories are made one at a time, a rejected book only costs what was made so far.

## Out of scope

- Audio or read-aloud versions; Kindle eBooks (as Phase 14).
- Mixing a picture-story book and a collection in one book.

## Questions for the owner (answered before building)

1. **Concepts**: you type each story's concept, with "Suggest the rest" for empty lines (recommended), or the app
   proposes all of them for you to edit?
2. **Approval per story**: approve the words and then the pictures of each story (recommended, as you asked), or
   only the words, with the pictures checked at Gate 2?
3. **Stories and pictures**: 10 stories with 2 pictures each (recommended, about ₹225)?
4. **Kinds**: is the starting list above right (Bedtime, Good habits and values, Festivals, Everyday adventures,
   First learning, Custom)?

## Success criteria

- **SC-001** No story is written or drawn before the one before it is approved (tests prove it).
- **SC-002** Every picture in the book was drawn with the same approved chart (recorded on each asset).
- **SC-003** A 10-story book with 2 pictures each costs under ₹230 in AI calls on average.
- **SC-004** A new kind added in Settings works without a code change.
- **SC-005** All existing tests pass; every new rule has tests.
