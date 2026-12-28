# Story library

200 old stories that can be retold in our own words and sold in India and the USA ([Phase 50](../../specs/050-story-library/spec.md)):
100 Indian, 60 from the rest of the world and 40 true ones. The app reads `stories.json`; it is packed into the app when it is built.

| File | What it is |
| --- | --- |
| `source/1-epics.psv` to `4-true.psv` | One line for each story. **Correct mistakes here.** |
| `source/looked-up.txt` | Stories whose facts or first source were looked up online on 28 December 2026 |
| `source/in-character-library.txt` | Stories whose main characters were already checked online for the character library |
| `build.py` | Checks every line and writes `stories.json` |

To rebuild: `python3 build.py`. A line has these parts, with `|` between them: ID, how well known (0 to 100), name, where it comes from, source,
reason it is free (`T` traditional, `A:author:year died`, or the dates of a real person), age, who is in it, the story in three sentences, lesson,
best kind of book, sensitive parts, size (`B` or `S`) and the numbers of its characters in the
[character library](../character-library/README.md), the most important first.

- Never change or reuse an ID: books keep the IDs of their stories. A new story gets the next free number.
- The summaries are our own words. Never paste the text of a book, a translation or a film here.
- Only characters that are ready to use in the character library may be listed. They are the only ones that keep their names in a book.
- **CHECK** means that no printed source from before 1931 was found for this exact tale, or a right is unclear. It can be read, but not made into a
  book. When a source is found, put it in the line and take the name out of `CHECK` in `build.py`.

These are research notes, not legal advice. Free means: the author died more than 60 years ago (India) and it was published before 1931 (USA), or
nobody owns the tale. A film, a modern translation and a modern retelling of it have their own copyright.
