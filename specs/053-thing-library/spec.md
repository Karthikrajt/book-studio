# Spec 053: more characters, and a thing library

**Asked by the owner on 2026-12-28:** "Add max character you do in the library. After that add animal, flower and national leader, flag and country
and other things which will be useful for the story and colour", and "Once it completed move live".

**Vision check: ON COURSE.** Serves V1 (a book from a few taps) and V4 (animals, flags and countries are subjects parents already buy).
Watch: many rival books on the same subjects, and nothing here shows demand. Do next: make one animal book and one flag book and see how they sell.

## What it must do

1. The character library has 1,083 more characters. Each was looked up on Wikipedia; one that was not found there stays switched off: 1,034 of the new ones can be used, which makes 3,020.
2. Ideas has a page Things: 1,305 real things in 22 groups, with search (also some Tamil and Hindi names) and filters. Looking around uses no AI.
3. Things can be ticked and put into a new book, alone or with characters of the character library:
   - a colouring book (also with example): up to 30 characters and things together;
   - a how to draw book: the same, but no flags, countries or real people;
   - a picture story or comic: up to 5 things that get a part in the story. The heroes stay.
4. A flag page is the real flag, drawn by the app from fixed artwork, in the right shape and colours. The drawing AI is never asked for a flag,
   so the page is exact and free. Each flag has one page.
5. The page prints our own short fact about the thing, not one the AI made up.
6. The three gates, the estimate and the spending limits are the same as for every book.

## Choices, and why

- **Great people of the past** (88) are in colouring books only. The rule is worked out by year: they died more than 60 years ago. Never on the
  cover, never in how to draw books. A true story about one goes through a history book, where the names and facts are approved at Gate 1.
  This is a third exception to hard rule 5, made because the owner asked for national leaders.
- **Left out by law** (Emblems and Names Act, 1950): the Indian flag, the Ashoka Chakra, Gandhi, Nehru and Shivaji.
- **Flags left out** (39 of 193): with sacred words or a weapon, or with a coat of arms too fine to colour.
- **Nothing owned by someone**: no brands, no modern buildings, statues or toys with rights.
- Flags and real people are never on a cover; the cover shows the other things in the book, or a plain scene.

## How

`data/thing-library` (sources, `build.py`, `things.json`, `flags/`, packed into the app), `LibraryThing`, `LibraryThings` and `ThingRules` in Core,
`FlagPicture` in Infrastructure, `LibraryCast` for the words sent to the AI, `Book.LibraryThingIds` (one new column), and the prompts `things.*`,
which the owner can change in Settings. The flag artwork is made from flag-icons 7.10.0 (MIT licence, kept beside it). No new package, service
or kind of paid call.

## Checks

`ThingLibraryTests` and `ThingBookTests`. By hand: the new pages at 390 px in Chrome. Not tried with the real AI.
