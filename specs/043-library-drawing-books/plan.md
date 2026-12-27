# Plan: drawing books with characters of old tales

**Constitution check**: I (extends what exists), II (gates unchanged), III (no new paid call), IV (two new stored prompts),
V (the library exception now covers colouring and how to draw books; amended in this pull request).

- `LibraryStars`: which books, how many, why not, how pages are shared, and who a page names.
- `LibraryCast`: the page plan (`library.draw-plan`, `library.colouring-plan`) and the words for one page's drawing and check.
- `ColouringGenerator`: `PagesOf` puts the AI's pages in the app's order; the drawing, check and cover use the characters' looks.
- `BookWorkflow.TakeOutCharacterAsync`: Gate 1.
- Screens: plus buttons in the character library, "Make a book", New book, Gate 1.
- Database: `Books.LibraryCharacterIds` from 100 to 400 letters. No other change.
