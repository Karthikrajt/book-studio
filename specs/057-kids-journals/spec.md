# Feature Specification: Kids' journals and trackers (Phase 57)

**Feature folder**: `specs/057-kids-journals`

**Created**: 2026-12-31 | **Status**: planned, waits for the owner's approval. Nothing is built. **Advice: build it last, and only after a learning or
puzzle book is on sale.**

**Input** (the owner, 2026-12-31): plan the other book types too. The reel lists journals, planners, log books and travel books separately; one
page maker covers all four, for children.

## In one line

A write-in book for ages 6 to 12 with a new question or small drawing task on every page. The app draws the pages; AI writes the questions and
draws one sheet of small pictures and the cover.

## The four books

| Book | What a page has | Reel's kind |
| --- | --- | --- |
| **My happy days journal** | Three good things today, a question, a box to draw in, faces for how I feel | Journals |
| **My reading log** | Book, writer, stars to colour, my favourite part, draw a character | Log books |
| **My week planner** | Seven days, a habit row to tick, one goal; no dates, so it never goes old | Planners, trackers |
| **My travel journal** | Packing list, today I saw, ate and learned, draw the place, a travel game | Travel |

100 pages to write on, **104 printed pages**, both sides printed.

## Vision check

**Vision check: DRIFTING**

- **Serves:** V4 only in part: they are children's books, but there is little of a story or picture in them.
- **Helps:** low AI cost, and they could suit return gifts in the shop.
- **Watch:**
  - One seller guide calls gratitude journals and weekly planners full of near-equal titles. Demand for ours is a guess.
  - Amazon counts prompt journals, planners and log books as low-content: no free ISBN, no series and no wider distribution. Without an ISBN buyers
    can't look inside.
  - Amazon takes only 2 new titles a week for each format. A journal would use a place that a stronger book could have.
- **Do next:** wait for the first sales of learning or puzzle books, then decide.

## Money (estimates)

About **₹15 to ₹25** of AI cost a book (one picture sheet, the cover, the questions). **$3.15** earned per paperback at $9.99 on Amazon.com, before tax
and ads. The reel's $11.99 would earn $4.35, if buyers pay it.

## Requirements

- **FR-001** "Journal or tracker" is its own choice in New book, with the four books above and ages 6-8, 7-9 or 9-12.
- **FR-002** Every page has its own question or task. No question comes twice in a book.
- **FR-003** Questions are kind and safe: nothing about weight, dieting, looks, illness or family trouble, no secrets, and no asking for an address,
  school or phone number. The first page says a child can talk to a grown-up they trust when a feeling is heavy.
- **FR-004** The KDP pack says how to mark the book as low-content, that it has no free ISBN, and leaves out the series.
- **FR-005** Dishu and Ruva are on the cover. Own label, lines and price in Settings. At most 110 printed pages.
- **FR-006** All other books, the three gates, the spending guards and the store caps stay as they are.

## Not planned at all

- **Recipe books.** Every recipe must be cooked and checked by a person; a wrong one can harm (allergies, heat). AI can't do that check.
- **Self-improvement books.** Text for adults with advice we can't check, far from children's picture books.
- Journals, budget and fitness planners for adults: the most crowded kind, and outside the vision.
