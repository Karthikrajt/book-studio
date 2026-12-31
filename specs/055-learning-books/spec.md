# Feature Specification: Kids learning books (Phase 55)

**Feature folder**: `specs/055-learning-books`

**Created**: 2026-12-31 | **Status**: approved by the owner on 2026-12-31 (decision card: "Build the full book"). Built 2026-12-31.

**Input** (the owner, 2026-12-31): a list of "Top 10 KDP products" from an Instagram reel. Of the kinds Book Studio can't fully make,
kids learning books (counting, tracing, alphabet) were recommended first. The owner answered "Ok plan it".

## In one line

A write-in book for ages 3 to 7: trace A to Z, numbers 1 to 20 and first words, with a picture to colour for each letter. **The app
draws every letter and number itself**; the AI only draws the small pictures and the cover.

How pages could look: [`sample-pages.png`](sample-pages.png) (a sketch, not made by the app).

## Vision check

**Vision check: ON COURSE**

- **Serves:** V1 (books made automatically) and V4 (real books that sell): a new kind of children's book from the same short input.
- **Helps:** one low-cost AI run fills about 106 pages, and the same file can be a printable for Etsy and Gumroad.
- **Watch:**
  - Demand is a guess. The reel is an advert, and no sale of ours shows it. One real book on sale would settle it.
  - Many publishers sell this kind of book. Ours differs by the theme and by Dishu and Ruva.
  - The letter pages are nearly the same in every such book. Amazon can object to near-copies, so make a few clearly different
    books, not a long row of them.
  - Stories as videos (V3) is still not started and is a bigger part of the vision. This phase should stay small.
- **Do next:** build it, make one book, print one proof copy and let a child use it before making a second.

## What is in the book

The owner ticks the parts; all three are ticked at first.

| Part | Pages | What a page has |
| --- | --- | --- |
| Warm-up | 4 | Lines, waves and zigzags to trace (exists today). Always in the book |
| **Letters** | 52 | Two pages a letter: capital, then small. A big letter with numbered arrows and a start dot, rows to trace, a picture to colour and its word |
| Letter games | 6 | Draw a line from each letter to the picture that starts with it |
| **Numbers** | 20 | 1 to 20: a big number with arrows, rows to trace, and that many things to count |
| Counting | 6 | Count and write (exists today) |
| **First words** | 12 | Three words a page to trace, each beside its picture |
| **All parts** | **100** | |

With 3 pages in front, 2 answers pages and the certificate, the printed book has **106 pages**. Amazon's print price is the same for
24 to 110 pages, so a full book costs no more to print than a thin one. The book must stay at 110 pages or fewer.

These books are printed on both sides, whatever Settings says about blank backs: they are for pencils and crayons, and blank backs
would double the pages and the print cost.

## Money (estimates)

| | |
| --- | --- |
| AI cost of a book with all parts | **about ₹30 to ₹40**: 3 picture sheets, the cover, their checks and the text. The limit for a book is ₹150 |
| Earned per paperback at $9.99 on Amazon.com | **$3.15** (60% of $9.99, less $2.84 print), before tax and ads |
| The same at $6.99, the app's starting price for colouring books | $0.65, because Amazon pays 50% below $9.99 |

So a learning book starts at $9.99, with its own price in Settings. The AI cost is an estimate from the activity book's figures; the
print and royalty figures are the ones in `src/bookstudio.json`, compared with Amazon's help pages on 2026-12-31.

## User scenarios

1. **Start a book.** New book → Kind of book → "Learning book (A–Z, numbers, first words)". I write the idea, such as "farm animals",
   and tick the parts. Ages are 3-5 (first choice), 3-6 or 5-7. I don't choose a page count: the app shows it.
2. **Gate 1.** I see all the pages in order, the word for each letter ("B: Bee"), the page count and the AI cost. I can approve, redo with
   a note or reject. No picture is paid for before this.
3. **Gate 2.** I see every page as printed. A picture that doesn't show its word is flagged. I can have it redrawn with a note (paid, at most 3
   times) or upload my own; the new picture is then used on every page that shows it. I can lock pages, as today.
4. **Gate 3 and stores.** The same as an activity book: KDP pack, Etsy and Gumroad printables, AI-disclosure answers. The listing says what
   the child practises, and promises no school result.

## Requirements

- **FR-001** "Learning book" is its own choice in New book, with parts to tick. At least one part must be ticked.
- **FR-002** Letters and numbers are drawn by the app from its own stroke shapes, never by the AI and never from a copied school font. The
  strokes go in the usual order for simple print letters, with numbered arrows.
- **FR-003** Every letter A to Z and every number 1 to 20 appears, in order, exactly as planned. The AI can't drop, add or move a page.
- **FR-004** The word for a letter starts with that letter. X may be a word that ends in x ("fox"), and the page then says "X is in fox".
  Words have 2 to 8 letters and pass the safety rules. When the AI's word breaks a rule, the app uses its own list.
- **FR-005** Each picture is checked against its word before Gate 2. A wrong picture is flagged on every page that uses it.
- **FR-006** Dishu and Ruva are on the cover, as in How to draw books. The pages have only the small pictures.
- **FR-007** A learning book never has more than 110 printed pages, and is always printed on both sides.
- **FR-008** It has its own cover label, welcome line, closing line and price in Settings.
- **FR-009** Activity books and all other books are planned, drawn, priced and printed exactly as before.
- **FR-010** The three gates, the spending guards and the store caps stay as they are.

## Not in this phase

- **Tamil letters.** Tamil needs its own stroke shapes for 247 letters, and a person who can check them. It would suit your shop, so it is the
  natural next step if the English book works.
- Joined-up handwriting, left-handed editions, sums, sight-word lists, wipe-clean or spiral books.
- Crosswords, 9×9 sudoku and large-print puzzle books for adults (planned as Phase 56).
- Suggestions from the income planner, until one book has sold.

## Success

- One book goes from idea to Gate 3 within the ₹150 limit, with every letter, number and word right.
- The owner's printed proof is easy for a child of 3 to 5 to trace.
