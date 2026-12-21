# Feature Specification: Activity books (Phase 19)

**Feature folder**: `specs/019-activity-books`

**Created**: 2026-12-21

**Status**: Plan only. Needs the owner's approval ("approve Phase 19") and a confirmed activity list before building.

## Why

The owner asked for "Activity book". `BookType.Activity` already exists but is switched off in New book ("Activity
book (later)"). Activity books (mazes, dot-to-dot, spot the difference, word search…) sell well next to colouring
books on KDP and as Etsy printables, and most puzzles can be made by the app itself, so they cost less in AI than a
colouring book.

## The idea in one line

A mixed puzzle book on one theme, with Dishu and Ruva as the guides ("Help Ruva find Dishu's kite!"). **The app
makes most puzzles itself for free**; the AI only draws the pictures a puzzle is built on, and one **sticker sheet**
of small theme objects per book that the app cuts up and reuses on many pages. An answers section is made by the app.

## Flow

Picture: [`docs/architecture/activity-book-flow.png`](../../docs/architecture/activity-book-flow.png)

```mermaid
flowchart TD
    A([New book: Activity book<br/>theme, ages, language, pages<br/>Mixed or one activity]) --> B[Page plan: an activity per page<br/>titles and theme words, about ₹1]
    B --> C{{Gate 1: page list with<br/>AI picture or Free tags,<br/>estimated cost about ₹100}}
    C -- Redo with a note --> B
    C -- Reject --> R([Rejected])
    C -- Approve --> S[Sticker sheet: 12 small theme objects<br/>one AI picture, about ₹6<br/>app cuts and reuses them]
    S --> F[App makes the free puzzles:<br/>mazes, word search, matching,<br/>counting, tracing, patterns, sudoku]
    S --> P[Picture pages only:<br/>dot-to-dot, spot the difference,<br/>hidden things, colour by number,<br/>other half, about ₹5 each]
    P --> PC[Check each picture:<br/>safe, original, clean lines]
    PC --> M[App builds puzzles from pictures<br/>dots, differences, numbers]
    F --> V[App proves every puzzle:<br/>one maze path, all words placed,<br/>one sudoku answer]
    M --> V
    V -- Fails --> F
    V --> H[Cover with Dishu and Ruva, about ₹7]
    H --> L[Lay out pages and the answers section]
    L --> G{{Gate 2: every page with<br/>its answer}}
    G -- New puzzle, free --> F
    G -- Redraw picture with a note --> P
    G -- Reject --> R
    G -- Approve --> G3{{Gate 3: listing}}
    G3 -- Reject --> R
    G3 -- Approve --> O([KDP pack and Etsy printable,<br/>then Live])
```

## Activity list (to confirm)

| # | Activity | Who makes it | AI cost | Ages |
| --- | --- | --- | --- | --- |
| 1 | **Maze** (square, round or picture-shaped; start and finish are stickers) | App | ₹0 | 3+ (size by age) |
| 2 | **Dot-to-dot** (numbered dots along the outline of a drawing, then colour it) | AI outline + app dots | ~₹5 | 4+ (10–60 dots by age) |
| 3 | **Spot the difference** (two copies of one picture, app changes 3–7 small parts) | AI picture + app changes | ~₹5 | 4+ |
| 4 | **Word search** (theme words with little sticker clues) | App | ₹0 | 6+ (letters only for readers) |
| 5 | **Match the pairs** (draw a line: animal to home, shadow to object, mother to baby) | Stickers + app | ₹0 | 3+ |
| 6 | **Count and write** (how many apples? stickers scattered by the app) | Stickers + app | ₹0 | 3–6 |
| 7 | **Trace the lines and letters** (dotted paths, letters, numbers, theme words) | App | ₹0 | 3–5 |
| 8 | **What comes next?** (picture patterns) | Stickers + app | ₹0 | 3–6 |
| 9 | **Find the hidden things** (a busy scene; find the 6 stickers shown below it) | AI scene | ~₹5 | 4+ |
| 10 | **Colour by number** (app numbers the closed areas of a line drawing) | AI picture + app numbers | ~₹5 | 5+ |
| 11 | **Picture sudoku** (4 × 4 with stickers, 6 × 6 for older) | Stickers + app | ₹0 | 5+ |
| 12 | **Draw the other half** (a symmetric drawing with one half missing, on a grid) | AI picture + app halves | ~₹5 | 5+ |

The page planner picks a mix suited to the age range from the activities switched on in Settings (all on by
default). The owner can also make a one-activity book ("Mazes for 4-year-olds") by picking a single activity in New
book.

## User Scenarios & Testing

### US1 – I can start an activity book (P1)

New book → Kind of book → "Activity book". I choose the theme, ages, language, page count (default 30 activity
pages) and either "Mixed" or one activity. Dishu and Ruva are on the cover; inside they appear as guides on a few
pages (Phase 16 "Cover and a few pages" is the default).

### US2 – Gate 1 shows the plan and cost before anything is paid (P1)

Gate 1 lists every page: its activity, its title ("Help Dishu reach the beach!"), the theme words and whether it needs
a paid picture (a small tag "AI picture" or "Free"). The estimated cost is shown (about ₹100 for 30 mixed pages).
I can change a page's activity, remove a page, Redo with a note, Approve or Reject, as today.

**Independent test**: a 30-page mixed plan for ages 4–6 has no more than 40 % paid pages; the estimate matches the
paid pages × picture and check, plus the sticker sheet, cover and text.

### US3 – The book is made overnight and every puzzle is solvable (P1)

After Gate 1: one sticker sheet (12 objects, cut by the app like the how-to-draw step sheet), the paid pictures, then
the app builds every puzzle. The app proves each one before Gate 2: the maze has exactly one path from start to
finish; every word is placed in the word search; the dot-to-dot dots follow the outline without crossing; the
spot-the-difference count matches the changes; sudoku has one solution. A puzzle that fails is rebuilt for free with
a new seed.

**Independent test**: 1,000 generated mazes, word searches and sudokus are all solvable with exactly one answer.

### US4 – Gate 2: I see each puzzle and its answer (P1)

The Gate 2 grid shows every page with an "Answer" toggle. Per page I can: make a new puzzle (free for app-made
pages), redraw the picture with a note (paid, counts toward the 3 redos), upload my own drawing, change the title
words, or lock it. Answers pages at the back are rebuilt automatically.

### US5 – Same covers, listing and stores (P1)

Same cover designer, Gate 3, KDP pack (8.5 × 11 paperback, black and white) and Etsy printable in Letter and A4 as
colouring books. The listing says "Activity book" and lists the activities inside; AI-disclosure answers as today.

## Requirements

- FR-001 Switch on `BookType.Activity` ("Activity book") in New book; `ActivityKind` enum (the 12 above) and
  `ActivityRules` (which kinds suit which ages, sizes by age, the free/paid split, at most 3 of one kind in a row in a
  mixed book).
- FR-002 Puzzle makers in code, each pure and seeded so a page can be rebuilt exactly: maze, word search, tracing,
  pattern, counting, matching, picture sudoku, plus "from a picture" makers: dots from an outline, differences,
  colour-by-number areas, half drawing. Each returns the puzzle, the answer and a "solvable" proof.
- FR-003 Prompts (versioned rows): `activity.page-plan`, `activity.sticker-sheet`, `activity.picture` (outline,
  scene or symmetric drawing by kind), `activity.vision-check`.
- FR-004 Layout: one activity per page with its title strip and a small hero guide where chosen; answers section at
  the back (several small answers per page); same welcome and last page as colouring books.
- FR-005 Cost: only the sticker sheet, the cover and the "from a picture" pages are paid; all through `AiGateway`,
  with Cost rows, the book limit (₹150, same as colouring) and the 3-redos rule. No new package, service or paid API.
- FR-006 Children's safety and originality checks as today on every AI picture; app-made puzzles use only the
  approved theme words and stickers.

## Out of scope (later, if wanted)

- Cut-and-paste and sticker pages that need special paper; mazes in colour; Tamil word searches (English letters
  only at first; Tamil pages show the other activities).
