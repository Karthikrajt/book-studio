# Feature Specification: Puzzle books (Phase 56)

**Feature folder**: `specs/056-puzzle-books`

**Created**: 2026-12-31 | **Status**: approved by the owner on 2026-12-31 (decision card: "Yes, side by side"). Not started.

**Input** (the owner, 2026-12-31): "Also plan for other book type also.. like two accounts work at same time". Puzzle books were the second
recommendation from the reel's list. How two accounts share the work: [`docs/NEW-BOOK-TYPES.md`](../../docs/NEW-BOOK-TYPES.md).

## In one line

A thick book of word searches, number sudoku and mazes in **large print** for adults, or in a lighter size for ages 8 to 12, with every
answer at the back. The app makes and proves every puzzle; AI writes only the word lists, the titles and the cover.

## Vision check

**Vision check: ON COURSE**

- **Serves:** V1 (books made automatically) and V4 (real books that sell).
- **Helps:** the lowest AI cost of any book in the app, and it reuses the puzzle makers we have for children.
- **Watch:**
  - The vision says children's books. Books for adults were allowed by the owner on 2026-12-28, and this leans further that way.
  - Two seller guides rate puzzle books well, but neither shows sales figures and both writers sell something to publishers. Demand is a guess.
  - A wrong or repeated puzzle brings bad reviews, so the proof matters more than the look.
- **Do next:** one large-print word search book on a clear theme, with a printed proof.

## What is in the book

84 puzzles, one a page, and 14 answers pages: **102 printed pages**, both sides printed. That stays under 110, where Amazon's print price is flat.

| Choice | Puzzles |
| --- | --- |
| Word search only | 84, each with its own small theme |
| Sudoku only | 84 number grids, 9 × 9 |
| Mixed | 36 word searches, 36 sudoku, 12 mazes |

| | Ages 8 to 12 | Adults, large print |
| --- | --- | --- |
| Word search | 12 × 12 letters, 10 words, across, down and diagonal | 15 × 15 letters, 15 words, also backwards on "Hard" |
| Sudoku | 9 × 9, easy | 9 × 9: easy, medium or hard |
| Maze | 15 × 19 squares | 20 × 26 squares |

## Money (estimates)

| | |
| --- | --- |
| AI cost of a book | **about ₹12 to ₹20**: the cover and its check, 84 short word lists, the listing |
| Earned per paperback at $9.99 on Amazon.com | **$3.15**, before tax and ads |

## User scenarios

1. **Start a book.** New book → "Puzzle book". I write the idea ("Indian kitchen", "old Hindi film music" without names of films or people), choose
   the puzzles, the readers and how hard it is. The app shows the page count.
2. **Gate 1.** I see all 84 titles with their words and the cost. I can approve, redo with a note or reject.
3. **Gate 2.** I see each puzzle with its answer. "New puzzle" is free. I can change a word, and the puzzle is made again.
4. **Gate 3 and stores.** As an activity book. The listing says "Large print" only when the letters are 16 points or bigger.

## Requirements

- **FR-001** "Puzzle book" is its own choice in New book, with the puzzles, readers and level.
- **FR-002** Every sudoku has exactly one answer. Every listed word is in its grid exactly once, also backwards. Every maze has one way through.
- **FR-003** No two puzzles in a book are the same, and no word list is used twice in it.
- **FR-004** Words are checked by the app: letters A to Z, 3 to 12 long, no repeats in a puzzle, and the safety rules, also for adults. No brands,
  films or living people. The filled-in letters are checked for a short list of rude words, and the puzzle is made again if one appears.
- **FR-005** Large print: puzzle letters, numbers and the word list at 16 points or more. Answers may be smaller.
- **FR-006** Books for adults never show Dishu and Ruva. Books for ages 8 to 12 have them on the cover.
- **FR-007** The book has its own cover label, lines and price in Settings, and never has more than 110 printed pages.
- **FR-008** An activity book for adults gets the older sizes. Today it wrongly gets puzzles for a 4-year-old.
- **FR-009** All other books, the three gates, the spending guards and the store caps stay as they are.

## Not in this phase

- **Crosswords.** The app can lay out a crossword, but every clue is written by AI, and one wrong clue spoils the puzzle. Worth adding if this
  book sells, with a second check of every clue.
- Tamil and Hindi word searches, other number puzzles, several puzzles on a page, colour pages.

## Success

- 1,000 puzzles of each kind made in tests, all proved.
- One book goes from idea to Gate 3 for less than ₹25 of AI cost.
