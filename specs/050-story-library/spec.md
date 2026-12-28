# Spec 050: story library

**Asked by the owner on 2026-12-28:** a list of 200 old stories to retell and sell in India and the USA, big and small ones, "added in our
project", like the character library. **Approved the same day** by a card: "Build the Story library in Book Studio, as in the plan?" "Yes, build it".

**Vision check: ON COURSE.** Serves V1 (books made automatically from a short input) and V4 (real books that sell). Watch: famous tales have many
rival books, and no sale has shown demand yet. Do next: make one book from a well-known Indian story and see how it sells.

## What it must do

1. Ideas has a page Stories: 200 stories, with search and filters for big or small, Indian, world or true, age, best kind of book and rights.
2. A story's page shows the story, its source, its rights and what to be careful with.
3. "Make a book" opens New book with the story, the kind of book, the age and the characters filled in. Everything can be changed. The three gates,
   the estimate and the limit per book are the same as for every book. Looking around uses no AI.
4. A big story is one book: picture story, comic or colouring book (also with example). Small stories can also be ticked, up to 15, for one story
   collection; fewer than 3 and the AI suggests the rest.
5. A story marked CHECK (19 of 200) can be read, but not made into a book until its source is found.
6. The 40 true stories go into a story collection of the kind History only. Names are approved and facts ticked at Gate 1, as before.
7. A story that already has a book shows a mark. Rejected and retired books don't count.
8. The writer gets our own summary, is told to write a new version without anything from a film or a modern book, and gets the care note.

## Choices

- **Names.** The rule on known characters stands: only characters marked ready in the character library keep their names, at most four for each story.
  Everybody else is called by what they are ("the king"). Each story lists its characters by hand (`data/story-library/source`). In a picture
  story, comic or colouring book they are the book's library characters. A story collection is a story book too, so its stories may name theirs.
- **Which story.** A line of a collection belongs to a story when it has the story's name. Another idea typed in its place is an ordinary story.
- **Age.** The book starts at the age of its oldest story.
- Sky Kite Squad and superhero outfits are not offered in a book with a library story.

## How

`data/story-library` (sources, `build.py`, `stories.json`, packed into the app), `ClassicStory`, `ClassicStories` and `StoryLibrary` in Core,
`LibraryCast` for the words sent to the AI, `Book.LibraryStoryIds` (one new column), and the prompts `library.tale`, `library.tale-pages` and
`library.true-story`, which the owner can change in Settings. No new package, service or kind of paid call.

## Not in this phase

- Trending stories: the daily topic search does that. Hit films, cartoons and modern books: they are not free to use.
- A comic or picture book about one real person: it needs a change of the history rule, which is the owner's decision.

## Checks

`StoryLibraryTests` (the data, which story fits which book, what the writer gets, what is refused). By hand: every new screen at 390, 820 and
1280 px in Chrome. Not tried with the real AI.
