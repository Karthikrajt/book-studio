# Classic character library

Characters of old tales, for picture stories and comics ([Phase 37](../../specs/037-character-library/spec.md)). The app reads
`master_characters.json`; it is packed into the app when it is built.

## Files

| File | What it is |
| --- | --- |
| `source/part-*.psv` | The research, one line for each character. **Correct mistakes here.** |
| `sources.psv` | The register of books and traditions: author, year, year the author died, trade marks and film versions to avoid |
| `verified.psv` | What the online check found for each character, with the page |
| `build.py` | Checks every line and writes the files below |
| `master_characters.json`, `master_characters.csv` | Every character with all its fields |
| `character_categories.json` | Counts for each category |
| `copyright_verification.csv` | The copyright position of each character for India, the UK and the US |
| `duplicate_report.csv` | Names that two characters share. Empty means none |
| `REPORT.md` | The final check: counts, what is missing, copyright risks and the 100 best-known characters |

To rebuild: `python3 build.py --final`. It stops when a field is missing, a character is entered twice or a category is below its
target. Add new lines at the end of the last part, so that IDs never move: books keep the IDs of their characters.

## Copyright positions

- **Verified Public Domain**: a known author's character, free in India (60 years after the author's death), the UK (70 years) and the
  US (published before 1931).
- **Traditional Folklore**: a tale that nobody owns, with an old written source or an online page that confirms the tradition.
- **Copyright Status Requires Verification**: the evidence is missing. Not used in books until somebody finds it.
- **Trademark or Design Risk**: old enough, but a company uses the name or the look as a trade mark. Not used without legal advice.
- **Copyright Protected**: still protected in at least one of the three countries. Never used.

Only the first two are ready to use. These are research notes, not legal advice. A film's or studio's design is never free, whatever the
age of the tale. A modern translation or retelling has its own copyright, so stories are always written new.

## Characters with a famous film

The drawing AI knows the film version, so the words here must lead away from it. Describe a look that is true to the tale and
differs from the film in hair or fur, clothes and colours together, and leave out a prop that only the film made famous. Puss in
Boots was once a ginger, green-eyed cat with a feathered hat here, and the cover check rightly refused the picture.

## What was not done

- No character was compared with the original book, page by page. The words were written from knowledge of the source and then checked
  against Wikipedia, which shows that the character and its story exist, not that every detail is right.
- The looks and clothes are new designs for this app where the old tale says nothing about them.
