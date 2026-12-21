# Feature Specification: Comic story books (Phase 22)

**Feature folder**: `specs/022-comic-story-books`

**Created**: 2026-12-21

**Status**: Draft, waiting for the owner's approval. Nothing is built before the owner approves Phase 22.

**Input**: The owner wrote "Story with comics type..." and sent a photo of a printed Tamil comic ("Like this"):
full-colour pages, about three big panels a page with soft, rounded frames, a narration box in each panel and speech
bubbles in Tamil (project thread, 2026-12-21). The sample is another publisher's book: it is used for **layout and
style only**, never its story, characters or art.

## Why

Picture story books (Phase 14) show one picture and a few lines of words a page. A comic tells the same kind of
story in **panels**: two to four small scenes a page, with **speech bubbles** for what Dishu and Ruva say, short
**narration boxes** ("Next morning…") and the odd **sound word** ("SPLASH!"). Children who read alone love this
format, and it suits Tamil and English equally.

What a comic needs that a picture story doesn't:

- **A comic script**: every page split into panels, each with a scene, a narration line and who says what.
- **Panels**: several scenes on one page, with frames and gutters, in the same art style throughout.
- **Lettering**: many small bubbles and boxes that must be spelled right, in English or Tamil.
- **Bubble placement**: bubbles must sit in empty space and point at the right speaker, never over a face.

## The big decisions in this plan

1. **The app letters every bubble, box and sound word; the AI never paints words inside the book.** AI-painted
   words already had spelling problems on covers, and AI pictures cannot write Tamil at all. App lettering is
   always spelled right, is free to fix at Gate 2, and lets a Tamil edition reuse every picture. This follows
   constitution IV (only the front cover may have AI-painted words, under the 1.1.0 exception).
2. **One AI picture per page, cut into panels by the app.** The picture model paints the page's 3 or 4 scenes as
   one picture with clear white gutters between them; the app finds the gutters, cuts the panels and places each
   one in its own soft, rounded frame, as in the sample. This costs the same as one picture-story page
   (about ₹7) instead of about ₹22–29 for a picture per panel.
3. **Each comic chooses its cast**: **with Dishu and Ruva** (default) or **with its own characters** (for example a
   folk tale with a farmer and a goose, or an animal fable). The owner picks this on New book, like the hero
   presence choice (Phase 16).
4. **The owner approves the whole comic script before any picture is paid for**, then the story picture chart
   (Phase 14), then the pictures are drawn.

## Flow

Picture: [`docs/architecture/comic-book-flow.png`](../../docs/architecture/comic-book-flow.png)

```mermaid
flowchart TD
    A([New book: Comic story<br/>idea, ages, language, pages,<br/>cast: Dishu and Ruva or own characters]) --> B[Write the comic script, about ₹3<br/>every page: 3 or 4 panels, scene,<br/>narration, who says what]
    B --> C[Look of the book, about ₹1<br/>visual bible, cast described]
    C --> D{{Gate 1: read the whole script<br/>panel by panel, estimated cost}}
    D -- Redo with a note --> B
    D -- Reject --> R([Rejected])
    D -- Approve --> P[Story picture chart, about ₹6<br/>every character, places, things]
    P --> Q{{You approve the chart}}
    Q -- Redraw with a note --> P
    Q -- Use this chart --> E[Draw each page, about ₹7<br/>one picture, 3 or 4 scenes, white gutters,<br/>empty space for bubbles, no letters]
    E --> F[Check each page<br/>heroes right, safe, no letters,<br/>where the speakers and empty space are]
    F -- Failed --> E
    F -- Passed --> X[App cuts the panels<br/>and puts them in rounded frames]
    X -- Panels not found --> E
    X --> Y[App letters the page<br/>narration boxes, speech bubbles<br/>pointing at the speaker, sound words]
    Y --> H[Cover, about ₹7<br/>AI paints the title, cover check reads it]
    H --> L[Lay out the book<br/>8.5 × 11 in, full colour]
    L --> G{{Gate 2: every comic page<br/>as it will print}}
    G -- Edit words, move a bubble, free --> Y
    G -- Redraw one panel or the page, about ₹7 --> E
    G -- Reject --> R
    G -- Approve --> G3{{Gate 3: listing}}
    G3 -- Reject --> R
    G3 -- Approve --> O([KDP pack and Etsy printable,<br/>then Live])
    O -. optional .-> T[Tamil edition, about ₹10<br/>same pictures, words translated<br/>and lettered again] --> G
```

## User Scenarios & Testing *(mandatory)*

### US1 – I read the whole comic script before any picture is paid for (Priority: P1)

On **New book** I choose **Comic story**, type an idea ("Dishu and Ruva find a lost puppy at the temple festival"),
the age range (5–8 by default; 4–6 and 8–12 also offered), the language (English by default, Tamil if I pick it),
the number of comic pages (16 by default; 12 to 24) and the **cast**:

- **Dishu and Ruva** (default): the brothers star, with their locked pictures, alongside any other characters the
  story needs;
- **Own characters**: no Dishu and Ruva inside the book. The script invents its own original characters (a farmer
  and his goose, a clever crow, a little girl and her grandmother). Old folk tales and fables are welcome when they
  are free to retell (for example Panchatantra or Aesop); characters someone owns (film, TV, comic or book
  characters, brands) are never allowed. The cover still carries the brand logo printed by the app.

The app writes the comic script in one text call. **Gate 1** shows every page and, inside it, every panel:

- the scene for the picture ("Ruva peeks under the cart; a small brown puppy looks back");
- the narration box, if any ("The festival was loud and bright.");
- each bubble: who says it, the words, and its kind (talk, think, shout);
- a sound word, if any ("WOOF!");
- the estimated AI cost of the whole book.

I can **Approve**, **Redo with a note** or **Reject**. A redo rewrites the script only (about ₹3). I can also switch the cast here.

**Acceptance scenarios**:

1. **Given** ages 5–8, **When** the script is written, **Then** each page has 3 or 4 panels (a page may have 1 big
   "splash" panel or 2 panels for a big moment), each panel has at most 2 bubbles of at most 15 words and a
   narration box of at most 20 words; for ages 4–6 the limits are 1 bubble, 10 words and 12 words.
2. **Given** the script names a known character, brand or real person, or has scary, violent or romantic content,
   **When** it is checked, **Then** the book stops before Gate 1 with the reason.
3. **Given** the cast is Dishu and Ruva and one of them never speaks, **When** it is checked, **Then** the check
   fails. **Given** the cast is own characters, **Then** Dishu and Ruva must not appear, and the script lists every
   character once with a short look (clothes, colours) for the chart.
4. **Given** Tamil, **When** the script is written, **Then** the bubbles and boxes are in Tamil and the scenes stay
   in English for the picture model; Gate 1 shows both.

**Independent test**: with the fake text model, a comic idea gives N pages of panels with scenes and words, a
Gate 1 estimate, and no picture call or picture cost row.

---

### US2 – Each page is drawn once and cut into panels (Priority: P1)

After Gate 1 and the chart (exactly as Phase 14), the worker draws **one full-colour picture per page**: the
page's scenes stacked top to bottom (or the chosen layout) with plain white gutters between them, an empty area
in each scene (sky, wall, floor) for the bubbles, and **no letters anywhere**. The chart goes with every page, and
with the Dishu and Ruva cast both hero pictures go too. With own characters the chart alone keeps every character
the same from the first page to the last.

The vision check (one call per page, as today) answers: are the right heroes there and dressed right, is it safe,
is there any lettering, and, for each scene, **where each speaker is** (left, centre, right) and **where the empty
area is** (top or bottom, left or right). Those answers place the bubbles at no extra cost.

The app then cuts the panels along the white gutters (the same idea as `StepSheet.Cut` for "How to draw"). If it
can't find the right number of panels, or the check fails, the page is redrawn once automatically (counting
towards its 3 redos), then flagged at Gate 2.

**Independent test**: with fake models, a 16-page approved script makes 16 page pictures, 16 checks, cost rows
before each result is used, 3 or 4 cut panels a page and a `DraftReady` book.

---

### US3 – The app letters every bubble and box (Priority: P1)

The app draws, on top of each panel:

- **narration boxes**: a cream box with a thin border in a corner of the panel, as in the sample;
- **speech bubbles**: white rounded bubbles with a black outline and a tail pointing at the speaker; **thought
  bubbles** with little circles; **shout bubbles** with a spiky edge;
- **sound words**: big bold letters with an outline, slightly tilted.

Bubbles go into the empty area the check found, in reading order (left to right, top to bottom), never over a
face. Text is fitted to the bubble: the font shrinks down to a minimum size (9 pt for English, 10 pt for Tamil);
if it still doesn't fit, the page is flagged ("Bubble too full, shorten the words").

Fonts: Nunito Bold for lettering (already embedded), Fredoka for sound words (already embedded), Noto Sans Tamil
for Tamil (already embedded). No new font is needed; a hand-lettered comic font (Comic Neue, SIL OFL) can be
added later if the owner wants that look.

**Independent test**: lettering a panel with two bubbles puts both bubbles inside the empty area, with tails
towards the speakers' sides; text that can't fit at the minimum size flags the page.

---

### US4 – I fix a comic page at Gate 2, mostly for free (Priority: P1)

**Gate 2** shows the cover and every comic page as it will print. On a page I can:

- **edit any bubble, box or sound word** (free; saved as a `HumanEdit`);
- **move a bubble** (nine places in the panel), **switch its tail** to another speaker, or change its kind (free);
- **switch the page layout** among the layouts that fit the same picture (free);
- **redraw one panel** with a note: one picture for that scene only, sized to its frame (about ₹7);
- **redraw the whole page** with a note (about ₹7);
- **upload my own picture** for a panel or the page, bring back an earlier picture (free), or **lock** the page.

**Independent test**: editing a bubble makes a new book version with a `HumanEdit` row, no AI call and new PDFs;
the old version is unchanged.

---

### US5 – Print-ready files for KDP and Etsy (Priority: P1)

- **KDP paperback**: 8.5 × 11 in, **premium colour**, full bleed, the colour-paper spine width; at least 24
  pages (KDP's minimum).
- **Book order**: title page; copyright with the AI disclosure; "Meet Dishu and Ruva" (their locked pictures) or, with own characters, "Meet the characters"
  (cut from the approved chart, no cost);
  the comic pages; "The End"; a free **"Make your own comic"** page of empty panels and bubbles for the child to
  fill (made by the app, no AI cost); the "This book helps kids" box; blanks only to reach an even page count.
- **Etsy printable**: the same pages as US Letter and A4 PDFs (Phase 14/PR #41 printables).
- **Cover**: the colour cover as today (AI-painted title, cover check, logo and ages badge printed by the app),
  with "A Comic Story" where colouring books say "Coloring Book".
- The KDP upload pack says "Premium colour, 8.5 × 11 in, bleed", lists the AI-disclosure answers and the
  category "Juvenile Fiction / Comics & Graphic Novels".

**Independent test**: a 16-page comic makes an interior PDF of 24 pages at 8.625 × 11.25 in (with bleed) and a
cover PDF whose spine matches the colour-paper rule; the print check passes.

---

### US6 – A Tamil (or English) edition for about ₹10 (Priority: P2)

As Phase 14's edition: one text call translates every bubble and box, the app letters them again on the same
panels, and the cover title is repainted and checked. The edition still passes Gate 2 and Gate 3. This is cheap
only because the app letters the words.

## Requirements

- **FR-001** "Comic story" is a new choice on New book (`BookType.Comic`, stored as text like the other types).
- **FR-002** Book status moves are unchanged; comics use `BookStatusRules` exactly as other books.
- **FR-003** No picture is drawn before Gate 1 is approved and the story picture chart is approved.
- **FR-004** Each comic has a cast choice stored on the book: Dishu and Ruva (default; locked pictures and the
  chart on every page picture) or own characters (chart on every page picture, no hero pictures, the check makes
  sure Dishu and Ruva are not drawn). Known characters, brands and real people are never allowed in either.
- **FR-005** Words inside the book are always lettered by the app, never painted by the picture model.
- **FR-006** All paid calls go through `AiGateway`; a comic uses the story-book limit (₹300 by default).
- **FR-007** New prompts are rows in `default-prompts.json` / `PromptTemplate`; new printed words ("The End",
  "Make your own comic", bubble limits, panel layouts) are in `BookDefaults`, editable in Settings.
- **FR-008** Script text and every picture are checked for children's safety before Gate 2.
- **FR-009** Existing books, files and prompts are unchanged.

## AI cost (₹, at today's settings)

Today's settings: picture $0.05 (medium) plus $0.009 for each reference picture (the chart and the two heroes),
check about $0.003, ₹90 to the dollar.

| Item | Calls | Cost |
| --- | --- | --- |
| Comic script (longer than a picture story) | 1 text | about ₹3 |
| Visual bible, safety check, listing | 3 text | about ₹2 |
| Story picture chart + check | 1 picture + 1 check | about ₹6.4 |
| Comic pages (16 pages, 3 or 4 panels each, chart + 2 heroes) | 16 pictures + 16 checks | 16 × ₹7.2 = ₹115 |
| Redraw allowance (30 %, in the estimate only) | | about ₹35 |
| Front cover with painted title + check | 1 picture + 1 check | about ₹7.2 |
| **Estimate shown at Gate 1** | | **about ₹170** |
| Likely real cost with no redraws | | about ₹135 |

- **With own characters** (no hero pictures sent): about ₹5.6 a page, about **₹140** a 16-page book.
- **Per page with Dishu and Ruva: about ₹7.2 (about ₹2.4 a panel).** Redrawing one panel or a page: about ₹7.2.
- **12 pages**: about ₹135. **24 pages**: about ₹245. High picture quality: about ₹8.1 a page.
- Editing words, moving bubbles, changing layouts, the "Make your own comic" page: free.
- Tamil edition of a finished comic: about ₹10.
- At about ₹170 a book, the ₹9,500 monthly limit allows about 55 comics.
- **Not recommended**: one AI picture per panel would cost about ₹22–29 a page, about ₹460 or more for 16 pages, above the
  ₹300 story limit.

KDP's printing cost for premium colour is a store cost taken from the sale price, not an AI cost.

## Honest risk: picture sharpness

One 1024 × 1536 page picture cut into three stacked panels gives each panel about 1024 pixels across 8.5 in (a 2 × 2 page gives 512 pixels across 4.25 in), about
120 DPI (the same as today's picture-story pages and full-picture covers). Comic art with bold outlines and flat
colours enlarges better than soft paintings, and the words stay sharp because the app sets them. The print check
warns below 150 DPI before enlarging. A panel redrawn on its own is sharper (its own picture).

## Out of scope

- Kindle comics (KDP's Kindle Comic Creator is a desktop tool): paperback PDF and Etsy printable first.
- A comic collection of several short comics: can follow the Phase 15 pattern later.
- Free-hand drawn panel shapes: the app offers a fixed set of layouts with soft rounded frames.

## Questions for the owner (answered before building)

1. **Pictures**: one AI picture per page cut into panels (recommended, about ₹170 a book), or one AI picture per
   panel (sharper, about ₹460 a book, above the ₹300 limit)?
2. **Book size**: 8.5 × 11 in like the sample (recommended; the Letter printable is the same size), or 7 × 10 in?
3. **Panels**: 3 or 4 a page like the sample, the script choosing per page (recommended), or up to 6 smaller
   panels for ages 8–12?
4. **Pages**: 16 comic pages by default (recommended), settable from 12 to 24?

## Success criteria

- **SC-001** A comic goes from idea to KDP upload pack through all three gates with no change to the status rules.
- **SC-002** The owner reads the whole script and sees the cost before any picture is paid for.
- **SC-003** No spelling mistakes in bubbles: all inside words are set by the app.
- **SC-004** At least 90 % of first page pictures cut into the right number of panels in the first five comics.
- **SC-005** A 16-page comic costs under ₹170 in AI calls on average.
- **SC-006** All existing tests pass; new rules, cutting and lettering have tests.
