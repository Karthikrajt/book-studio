# Feature Specification: Picture story books (Phase 14)

**Feature folder**: `specs/014-picture-story-books`

**Created**: 2026-12-20

**Status**: Draft, waiting for the owner's approval. Nothing is built before the owner says "approve Phase 14".

**Input**: The owner asked for "a plan for the story book, with a flow diagram" (project thread, 2026-12-20). Build on
the colouring-book flow that already works: the three gates, the visual bible (Phase 3), the locked heroes Dishu and
Ruva (Phase 4), the page engine (Phase 5), the cover engine with AI-painted cover words (Phase 6 and PR #39,
constitution 1.1.0), the PDF engine (Phase 7), quality checks (Phase 8), publishing (Phase 9) and cost tracking
(Phase 10). English is the default language; Tamil can be chosen per book.

## Why

Colouring books are made end to end today. The "Picture story" type is already in the database and on the New book
screen, but it is switched off ("Picture story (later)"). A picture story book needs things a colouring book doesn't:

- **A real story**: a beginning, a problem and a happy ending, told in short sentences that suit the age range,
  with Dishu and Ruva as the heroes in every book.
- **Full-colour pictures** that keep the two brothers looking the same on every page, and that leave a calm area
  for the words.
- **Words on the page**, set by the app in a child-friendly font (Nunito for English, Noto Sans Tamil for Tamil),
  never drawn by the picture model.
- **A different print format**: a square, full-colour, full-bleed book instead of a black-and-white 8.5 × 11 in
  colouring book.

The most important money rule: **the owner reads and approves the whole story before a single picture is paid
for.** Writing the story costs about ₹2; the pictures are about 95% of the cost.

## Flow

```mermaid
flowchart TD
    A([New book: Picture story<br/>idea, ages, language, story pages]) --> B[Write the story<br/>AI text, about ₹2<br/>title, pages, words, scene per page]
    B --> C[Look of the book<br/>visual bible, about ₹1<br/>Dishu and Ruva locked]
    C --> D{{Gate 1: read the story<br/>every page's words and scene<br/>estimated cost shown}}
    D -- Redo with a note --> B
    D -- Reject --> R([Rejected])
    D -- Approve --> P[Story picture chart<br/>heroes, other characters,<br/>places and things, about ₹6]
    P --> Q{{You approve the chart}}
    Q -- Redraw with a note --> P
    Q -- Use this chart --> E[Draw each page in full colour<br/>about ₹7 a page<br/>chart and hero pictures sent each time<br/>calm area left for the words]
    E --> F[Check each picture<br/>heroes look right, no letters,<br/>words area clear, safe for children]
    F -- Failed --> G[Redraw once automatically] --> F
    F -- Passed --> H[Draw the cover<br/>AI paints title words, about ₹6<br/>cover check reads them back]
    H --> I[Lay out the book<br/>square 8.5 × 8.5 in, full colour<br/>words set by the app]
    I --> J{{Gate 2: review the draft<br/>page by page}}
    J -- Edit words, move words,<br/>redraw a picture, lock --> E
    J -- Reject --> R
    J -- Approve --> K[Write the listing<br/>about ₹1]
    K --> L{{Gate 3: listing<br/>cover, blurb, keywords,<br/>prices, AI disclosure}}
    L -- Reject --> R
    L -- Approve --> M[Queue within the KDP weekly cap]
    M --> N[KDP upload pack<br/>and Etsy draft]
    N --> O([Live])
    O -. optional, any book past Gate 2 .-> T[Make a Tamil edition<br/>same pictures, words translated<br/>about ₹10] --> J
```

A rendered copy of this diagram is in `docs/architecture/picture-story-flow.png`.

## User Scenarios & Testing *(mandatory)*

### US1 – I can start a picture story and read the whole story before paying for pictures (Priority: P1)

On **New book** I choose **Picture story**, type an idea (for example "Dishu and Ruva lose their kite on Pongal
morning"), the age range, the language (English by default, Tamil if I pick it) and the number of story pages
(16 by default; 12 to 24).

The app writes the story (one text call) and the book's look (the visual bible). **Gate 1** then shows:

- the title and a one-line summary;
- every story page: its words, and a short description of the picture ("Dishu points at the kite stuck in the
  neem tree; Ruva holds the string, mouth open");
- where the words will sit on that page (top or bottom);
- the estimated AI cost for the whole book.

I can **Approve**, **Redo with a note** ("make it funnier", "add Grandma") or **Reject**. A redo rewrites the
story only; no picture has been paid for yet.

**Independent test**: with the fake text model, a Picture story idea produces a version with N pages that all have
words and a picture description, a Gate 1 estimate, and no image call or image cost row.

**Acceptance scenarios**:

1. **Given** a 16-page story for ages 3–5, **When** the story is written, **Then** every page has 1 to 3 short
   sentences (at most 25 words for ages 3–5, 40 for ages 6–8), and the story check passes.
2. **Given** the story names a known character, brand or real person, or has scary, violent or romantic content,
   **When** it is checked, **Then** the book stops before Gate 1 with the reason, and I can redo it with a note.
3. **Given** Dishu or Ruva is missing from the story, **When** it is checked, **Then** the check fails: both
   heroes appear in every book (owner decision, 2026-12-20).
4. **Given** I chose Tamil, **When** the story is written, **Then** the words are in Tamil and the picture
   descriptions stay in English (for the picture model), and Gate 1 shows both.

---

### US2 – Every page gets a full-colour picture where Dishu and Ruva look the same (Priority: P1)

After Gate 1, the worker draws one full-colour picture per story page. Each drawing uses the visual bible and the
locked reference pictures of Dishu and Ruva, so their faces, hair and clothes (Dishu's red polo with the grey
elephant, Ruva's yellow tee with the blue car) stay the same. The prompt asks for a calm area (sky, grass, wall) at
the top or bottom of the picture where the words will go, and for **no letters or words** in the picture.

Each picture is checked by the vision model: are both heroes who should be there present and dressed right? Is
there any text in the picture? Is the words area calm? Is it safe for children? A failed picture is redrawn once
automatically, exactly as colouring pages are today, and counts towards the page's 3 redos.

**Independent test**: with fake models, generating a 16-page approved story makes 16 picture assets, 16 checks,
cost rows before each result is used, and moves the book to `DraftReady`.

**Acceptance scenarios**:

1. **Given** the monthly or per-book limit would be passed by the next picture, **When** the worker reaches it,
   **Then** it stops and tells me, as for colouring books.
2. **Given** a picture fails the check twice, **When** drawing ends, **Then** the page is flagged at Gate 2 with the
   reason; the book is not stopped.

---

### US2a – A story picture chart keeps everything the same until the last page (Priority: P1)

Right after Gate 1, before any page is drawn, the app makes one **story picture chart**: a single picture that shows
Dishu and Ruva (from their locked pictures), every other character in the story (for example Grandma, the puppy),
the main places (the house, the market street) and the key things (the red kite), all in the book's colours.

The chart is shown to me with **Use this chart** or **Redraw with a note**. No page is drawn until I approve it.
Then the chart is sent with **every** page picture, from the first page to the last, together with the heroes'
pictures, and the picture check compares each page against it ("Grandma's green sari", "the kite is red").
The chart is saved with the book version, so a redraw weeks later still matches the rest of the book.

**Independent test**: after Gate 1, the book makes exactly one chart picture and waits; after approval, every page
request carries the chart and both hero pictures; redrawing page 14 uses the same chart.

---

### US3 – I review the story book page by page and fix what I don't like (Priority: P1)

**Gate 2** shows the cover and every page as it will print: the picture with its words on it. Flagged pages are
highlighted. On a page ("Gate 2 story page" screen) I can:

- **edit the words** (saved as a `HumanEdit`, so it counts as my creative input; no AI cost);
- **move the words** to the top or the bottom (free);
- **redraw the picture** with my note, or with a new picture description (about ₹6, cost shown first);
- **upload my own picture**;
- see **earlier pictures** and bring one back (free, as in Phase 5);
- **lock** the page.

The cover editor works as it does for colouring books, with "Picture Story" in place of "Coloring Book".

**Independent test**: editing a page's words makes a new book version with a `HumanEdit` row, no AI call, and new
PDFs; the old version is unchanged.

---

### US4 – The app makes print-ready files for KDP and Etsy (Priority: P1)

The interior is a square **8.5 × 8.5 in** full-colour, full-bleed book (KDP's most common picture-book size). The app
lays out:

- a title page, a copyright and dedication page, and a "Meet Dishu and Ruva" page (their locked pictures; no cost);
- the story pages, with words in a soft panel over the calm area of each picture;
- "The End", a "Let's talk about the story" page with 3 questions for grown-ups, and the "This book helps kids"
  box from Settings;
- blank pages only where needed to reach an even page count of at least 24 (KDP's minimum).

The full cover (back, spine, front) uses KDP's colour-paper spine width. The KDP upload pack says "Premium colour,
8.5 × 8.5 in, bleed" and includes the AI-disclosure answers. The Etsy draft offers the same PDF as a printable
download. The print check (Phase 7) checks the new size, bleed and picture resolution.

**Independent test**: a 16-page story makes an interior PDF of 24 pages at 8.625 × 8.75 in (8.5 in square plus bleed) and a cover
PDF whose spine width matches the colour-paper rule; the print check passes.

---

### US5 – I can turn a finished English book into a Tamil edition cheaply (Priority: P3)

On a book that passed Gate 2, **Make a Tamil edition** creates a new book in the same series that reuses every
approved picture, translates the words (one text call, about ₹1–2) and repaints the cover words in Tamil (about ₹6,
checked; if the check can't read them, the cover falls back to words set by the app). The new book still passes
all three gates along the normal path: my "Make a Tamil edition" confirmation is recorded as its Gate 1 approval,
the translation runs as its Generating step, and it lands at Gate 2 so I read every Tamil page before it goes
further.

**Independent test**: making an edition copies the picture assets (no image call), adds one text cost row, sets the
language to Tamil and records the Gate 1 approval.

## Requirements

- **FR-001** "Picture story" becomes selectable on New book. "Story collection" stays switched off.
- **FR-002** Book status moves are unchanged: story books use exactly the same `BookStatusRules` as colouring books.
- **FR-003** No picture is drawn before Gate 1 is approved (US1). The Gate 1 sample picture stays off by default.
- **FR-004** Every story includes Dishu and Ruva, uses their locked reference pictures, and follows the visual bible.
- **FR-004a** No page picture is drawn before the owner approves the story picture chart, and every page picture is
  drawn with it (US2a).
- **FR-005** The words on inside pages are always set by the app, never painted by the picture model
  (constitution IV). Only the front cover may have AI-painted words, under the 1.1.0 exception.
- **FR-006** All paid calls go through `AiGateway` with the existing limits; a story book's limit is the existing
  ₹300 setting.
- **FR-007** All new prompts are rows in `default-prompts.json` / `PromptTemplate`, editable in Settings; new
  book-facing words ("The End", "Let's talk about the story", page labels) are in `BookDefaults`.
- **FR-008** Story text and every picture are checked for children's safety before Gate 2.
- **FR-009** Existing colouring books, their files and their prompts are unchanged.

## Picture costs (₹, at today's settings)

Today's settings: picture $0.05 (medium) plus $0.009 for each of the 2 hero reference pictures, check about $0.003,
and ₹90 to the dollar.

| Item | Calls | Cost |
| --- | --- | --- |
| Story writing | 1 text | about ₹2 |
| Visual bible, story safety check, listing | 3 text | about ₹2 |
| Story picture chart + check | 1 picture + 1 check | about ₹6.4 |
| Story pictures (16 pages, each with the chart and both hero pictures) | 16 pictures + 16 checks | 16 × about ₹7.2 = ₹115 |
| Redraw allowance (30%, in the estimate only) | | about ₹35 |
| Front cover picture with painted words + check | 1 picture + 1 check | about ₹7.2 |
| **Estimate shown at Gate 1** | | **about ₹168** |
| Likely real cost with no redraws | | about ₹133 |

- The chart adds about ₹24 a book (the chart itself, plus about ₹0.8 on every picture that carries it).
- **24 story pages**: about ₹240 estimate. **High picture quality**: about ₹190 for 16 pages.
- Each page redraw: about ₹7.2. Editing words, moving words, bringing back an earlier picture: free.
- **Tamil edition** of a finished book (US5): about ₹10.
- Rewriting the story at Gate 1: about ₹2 each time.
- All of these fit under the ₹300 story-book limit; at about ₹168 a book, the ₹9,500 monthly limit allows about 55
  story books.

KDP's printing cost for premium colour is a store cost (taken from the sale price), not an AI cost; the KDP pack
shows KDP's price calculator link and the suggested ₹/$ prices from Settings (`StoryPaperbackPriceUsd`).

## Out of scope

- Activity books. Story collections are Phase 15.
- Kindle fixed-layout eBooks (KDP Kids' Book Creator is a desktop tool). Paperback PDF and Etsy printable first.
- Audio, read-along and animation.
- Sending the previous page's picture as an extra reference (about ₹0.8 more per page): the story picture chart
  covers this need; a Settings switch can come later if the checks show it is still needed.
- Story collections (several stories of any kind, such as bedtime or festival stories, each approved before the
  next): planned on their own in Phase 15 ([`specs/015-story-collections`](../015-story-collections/spec.md)).

## Honest risk: picture sharpness

A full-bleed 8.75 in page at 300 DPI needs a 2,625-pixel-wide picture. Today's drawing size is 1,024 × 1,536, which
gives about 117 DPI on a full square page (the same limit as today's full-picture covers). The app will ask for the
largest square size the drawing model offers (bigger sizes cost more; the estimate will use the real price) and
enlarge smoothly to 300 DPI. Soft, painterly pictures hide this well, and the words are always sharp because the
app sets them. The print check warns when a picture is below 150 DPI before enlarging. Before building, Part 2 checks
the provider's current sizes and prices on its price page and updates the cost table above.

## Questions for the owner (answered before building)

1. **Page layout**: the words on the picture, every page a picture (recommended); or a words page facing a picture
   page (half the pictures, about ₹75 a book, but looks plainer)?
2. **Book size**: 8.5 × 8.5 in square (recommended) or 8 × 10 in portrait?
3. **Story pages**: 16 by default (recommended), settable from 12 to 24?
4. **Picture quality**: medium (recommended, about ₹168 a book) or high (about ₹190)?

## Success criteria

- **SC-001** A Picture story book goes from idea to KDP upload pack with the three gates and no code changes to the
  status rules.
- **SC-002** The owner sees the full story and the cost before any picture is paid for.
- **SC-003** Dishu and Ruva pass the likeness check on at least 90% of first drawings in the first five real books
  (measured on the Money and quality reports).
- **SC-004** A 16-page book costs under ₹170 in AI calls on average.
- **SC-005** All existing tests still pass; new rules and layouts have tests.
