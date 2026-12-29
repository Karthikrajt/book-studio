# Spec 054: old tales in an anime style

**Approved by the owner on 2026-12-29** (decision card: "Yes, build it and put it live"). The plan is the Claude Doc "Plan: anime-style Jungle Book
colouring book". The owner wanted books that feel like Naruto; known anime characters are owned by others, so old free stories get an anime look of our own.

**Vision check: ON COURSE.** Serves V1 (books made automatically from a short input) and V4 (real books that sell). It is one small choice that reuses
the libraries and the drawing style of the Sky Kite Squad. Watch: no sale has shown demand yet, and the real AI has not drawn this style. Do next:
make and sell one Jungle Book colouring book before adding any other style.

## What it must do

1. New book has the tick **Anime style** when the book has characters or a story from the libraries. It is for colouring books, colouring with example
   and comics, and off unless ticked. Books for adults keep their own grown-up style and don't have it.
2. The tale's own characters star. Dishu and Ruva are not in the book or on its cover, because their locked pictures are in another style. The logo stays.
3. The style is the stored prompt `anime.style`, put first in the look of the book, so every page, the chart and the cover follow it.
4. The checks of pages and covers also fail a picture that copies a known anime, cartoon or film, also one of the same old tale (Disney's films, the
   1989 Jungle Book anime).
5. The style never spreads to other books of the same series.

The three gates, the estimates and the limits are unchanged. No new package or paid call.

## How it was checked

`AnimeStyleTests`, with the stand-in AI. Not tried with the real AI.
