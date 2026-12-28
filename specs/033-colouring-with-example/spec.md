# Feature Specification: Colouring books with a coloured example

**Feature folder**: `specs/033-colouring-with-example`

**Created**: 2026-12-25

**Status**: Approved by the owner on 25 December 2026 ("Yes but color guide need give").

**Input**: The owner asked for colouring books with characters and film people, with the coloured picture on one side and the
same picture to colour on the other, for all ages. When approving the plan they added a colour guide.

**Changed on 25 December 2026, after the first version was live**: the owner asked for the coloured picture small at the top
and the drawing filling the rest of the same page ("reference book in top small size.. inside of full page"). This replaces
the two facing pages.

**Changed on 28 December 2026** (the owner: "Reference will be top right with colour instead of the full color pic", and "We have
asked for the hanuman.. but it is not coming"): the small coloured picture stands at the top **right**, and the app shows each page
the same way at Gates 1 and 2, not two pictures of the same size. The book can also star characters of old tales from the character
library, as colouring books do (`specs/043-library-drawing-books`).

**Changed again on 28 December 2026**, after the owner's first book with the real AI ("Layout is nice. But all the pages looks
similar with same colors [...] Each page should look different with different colors. Outline should be bold", and "i have seleted adults
but it is look children book"): the layout stays; every page has its own scene, view and colours; outlines are bold; and a book for
adults looks grown-up, with only its own characters (the owner's choice on a decision card).

## User Scenarios & Testing

### User Story 1 – Every page shows its example (P1)

1. **Given** a new book of the kind "Colouring with example", **then** each page to colour has the finished picture
   small at the top right, and the same picture large below it, across the width of the page. The back of the page is blank.
2. **Then** next to the small picture stand the page's name, one fact and a colour guide: up to 8 circles with the names of the colours used in the picture.
3. **Given** 28 or more pictures, **then** the book has at least 72 pages, so that KDP prints it at its cheaper colour
   price. Up to 12 "draw your own character" pages fill the gap.

### User Story 2 – I see a real page first (P1)

1. **Given** the plan is ready, **then** Gate 1 shows one real picture and its drawing, also when samples are switched off in Settings.
2. **Given** Gate 2, **then** the gallery and the page editor show the page as it is printed.
3. **Given** I upload my own colour picture, **then** the page to colour is made from it. A black-and-white picture is
   refused with a clear message.

### User Story 3 – Characters for all ages (P1)

1. **Given** an idea that mentions films or novels, **then** the plan has new characters with that feeling. It never has a
   film star, another real person or a known character (constitution V), except characters the owner chose in the library.
2. **Given** a book at Gate 1 whose idea names a well-known library character (such as Hanuman) that is not in the book, **then**
   the app says so, and one button puts the character in and writes a new page list. The owner's own title stays.

### User Story 4 – No two pages alike, with bold outlines (P1)

1. **Given** a new book, **then** each page is planned and drawn with its own view, colours and colour of the character's clothes.
   No view comes back in the same colours, and a fact is printed once.
2. **Then** the outlines of each drawing are about 1.2 mm thick in print. A book made before gets them, free, with "Lay out the files
   again" at Gate 2.

### User Story 5 – Books for adults look grown-up (P1)

1. **Given** a colouring, how to draw, activity or colouring with example book for "Adults", **then** Dishu and Ruva are not in it
   or on its cover. The logo stays. Picture stories, collections and comics don't change.
2. **Then** its pages and cover ask for a detailed, grown-up drawing style, the cover's badge says "For Adults", and the printed
   words are the ones for adults in Settings. The tagline about the brothers is left out.

3. **Then** no request to the AI for such a book asks for a children's book or a cute, cartoon style: the app changes those words in its own
   prompts first, and a picture that looks made for small children fails its check. (Added the same evening: the grown-up style was only
   added after the children's words, so the AI got both.) The screens say "for adults".

### User Story 6 – The cover's words are never cut (P1)

The owner's first cover for adults lost the top of "Dhi-Ruv's" ("Cover pic problem", 28 December 2026): the app cut the picture to the page's shape
after its check.

1. **Given** a cover with painted words, **then** nothing is cut off its top, and words close to the edge get more sky above them (a quarter
   of an inch inside the printed page). A cover made before is repaired, free, with "Lay out the files again".
2. **Then** the cover check looks at the front as it is printed, and fails when a letter is cut off.
3. **Then** the painter knows which strip at the bottom is cut away and where the author's label stands, so no hand is under it.

## Requirements

- **FR-001**: One paid drawing for each page. The drawing to colour and the colour guide are made by the app, without AI.
- **FR-002**: Every page is checked: outlines kept, no black patches, not empty, not too full, and one AI look at both.
  A failed page is drawn again once by itself, within the normal limit of 3 redraws.
- **FR-003**: The limit per book is the ₹300 one for colour books.
- **FR-004**: The three gates, the Cost rows and the AI disclosure are unchanged.
- **FR-005**: Prompts are stored data (`example.*`); printed words, colour names and prices are in Settings; the printing
  price is in `bookstudio.json`.

## Money

| Product | Price | Kept per copy |
| --- | --- | --- |
| KDP paperback, 72 pages, standard colour | $12.99 | about ₹351 |
| Etsy printable PDF | $4.99 | about ₹354 |

About ₹196 of AI cost for 30 pictures. Two AI pictures for each page would cost about ₹419, and the two would not match.

## Vision check

Vision check: ON COURSE
Serves: V1 (books made automatically) and V6 (print and colour done right): one idea becomes a finished colour book.
Watch: how cleanly the real AI's outlines trace is not known until a first book is made; Gate 1 shows a real page for about
₹6 before the rest is paid for. Demand is a guess until books sell.

## Limits

- Film stars, real people and known characters (other than those of the character library) are left out: constitution V, and the stores remove such books.
- The income planner doesn't suggest this kind of book yet.
