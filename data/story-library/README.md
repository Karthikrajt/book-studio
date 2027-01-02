# Story library

1,446 old stories that can be retold in our own words and sold in India and the USA ([Phase 50](../../specs/050-story-library/spec.md)
[Phase 52](../../specs/052-more-stories/spec.md) and [Phase 87](../../specs/087-god-library/spec.md)): 478 Indian, 928 from the rest of the world and
40 true ones. 1,365 are free to use and 81 are marked CHECK. The app reads `stories.json`; it is packed into the app when it is built.

| File | What it is |
| --- | --- |
| `source/01-epics.psv` to `17-god-stories.psv` | One line for each story. **Correct mistakes here.** |
| `source/looked-up.txt` | Stories whose facts or first source were looked up online on 28 December 2026 or 2 January 2027 |
| `source/in-character-library.txt` | Stories whose main characters were already checked online for the character library |
| `build.py` | Checks every line and writes `stories.json` |

To rebuild: `python3 build.py`. A line has these parts, with `|` between them: ID, how well known (0 to 100), name, where it comes from, source,
reason it is free (`T` traditional, `A:author:year died`, the dates of a real person, or `?` for CHECK, with the reason behind it when it isn't a missing source), age, who is in it, the story in three sentences, lesson,
best kind of book, sensitive parts, size (`B` or `S`) and the numbers of its characters in the
[character library](../character-library/README.md), the most important first.

- Never change or reuse an ID: books keep the IDs of their stories. A new story gets the next free number.
- The summaries are our own words. Never paste the text of a book, a translation or a film here.
- Add only a story that is really another story: not a second telling, a chapter or a scene of one that is here already.
- Summaries avoid the words that `ContentSafety` blocks (such as war, witch or ghost), because the AI repeats them on pages, where they fail the check.
- How far a story was looked up is on its page. The numbers of the Perry Index (Aesop), the Jatakas and the Grimm tales up to 185 were compared with
  published lists. Most other summaries are from memory, so look a story up before its book is sold.
- Only characters that are ready to use in the character library may be listed. They are the only ones that keep their names in a book.
- **CHECK** means that no printed source from before 1931 was found for this exact tale, or a right is unclear. It can be read, but not made into a
  book. When a source is found, put it in the line and change `?` to `T` (for the first 200: take the name out of `CHECK` in `build.py`).

These are research notes, not legal advice. Free means: the author died more than 60 years ago (India) and it was published before 1931 (USA), or
nobody owns the tale. A film, a modern translation and a modern retelling of it have their own copyright.
