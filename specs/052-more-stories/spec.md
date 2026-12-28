# Spec 052: many more stories, for story books and colouring books

**Asked by the owner on 2026-12-28:** "Add max story you can added... It will use for story book and colour book", and then "commit push 2 live".

**Vision check: ON COURSE.** Serves V1 (books made automatically from a short input) and V4 (real books that sell). It removes steps: one tap on a
story now starts a story book or a colouring book, where the kind of book had to be changed by hand before. Watch: no sale has shown demand yet, and
most summaries are from memory. Do next: make and sell one book from the library before adding any more stories.

## What it must do

1. The library grows from 200 to 1,369 stories: 401 Indian, 928 from the rest of the world and the same 40 true ones. The first 200 keep their IDs.
2. Every new story is a different story, in our own words, with its source, rights, age, lesson, care note and ready characters, like the first 200.
3. The rights rule is the same: the author died more than 60 years ago and it was published before 1931, or it is an old tale that nobody owns.
   41 new stories without a known printed source, or with an open right, are marked CHECK and can't become a book (60 in all).
4. A story's page has two buttons, **Story book** and **Colouring book**. New book opens with that kind of book chosen. "Make a comic" and
   "Add more stories" are just above. Everything can still be changed in New book.
5. True stories still go into history collections only, so they have the one button "Make a book".

## How it was checked

- `build.py` stops at a missing field, a name used twice, a character that isn't ready or an author who died after 1965.
- The numbers of Aesop's fables (Perry Index), the Jatakas and the Grimm tales up to 185 were compared with published lists. The other summaries are
  from memory, and each story's page says so.
- `StoryLibraryTests`: every free old tale can start as a story book, a comic and a colouring book, and its characters may star in it.
- Not tried with the real AI. The three gates, the estimate and the limits are unchanged.

## Left out

Known characters of today, anything by an author who died after 1965, second tellings and single scenes of a story that is already here.
