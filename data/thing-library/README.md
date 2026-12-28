# Thing library

About 1,300 things to draw, colour and put in stories: animals, flowers, fruits, vehicles, helpers, festivals, famous
places, all 193 member countries of the United Nations, real flags, and national leaders and great people. The app packs
`things.json` into itself (`ThingFile`); the rules are in `ThingRules`.

- `source/1-…` to `4-….psv`: `name|other names|look|fact|Wikipedia title` under `@Group; kind` lines. The other names
  include Tamil and Hindi ones for the search.
- `source/5-countries.psv`: `name|capital|look|fact|Wikipedia title`. Capitals were compared with Wikidata.
- `source/6-leaders.psv`: `name|other names|born|died|look|fact|Wikipedia title`. A year before Christ is negative.
- `source/7-flags.psv`: `name|country code|colours`, with a page in `flags/` (made by `flags/make.py`).
- `source/checked.psv`: every Wikipedia title that was looked up, and in how many languages it has an article.

Run `python3 build.py` after a change. An entry keeps its number for ever, because books remember it.

**What the online check covers.** That each thing exists under that name, and the leaders' years. The one-line facts are
our own words from general knowledge; the owner reads them at Gates 1 and 2.

**Left out on purpose**

- The Emblems and Names Act 1950 keeps these out of commercial books in India: the Indian national flag, the names and
  pictures of Gandhi, Nehru and Shivaji, the Ashoka Chakra, and Parliament.
- Flags with sacred words or weapons (for example Saudi Arabia, Iraq, Mozambique), and flags whose emblem is too detailed
  to colour well (for example Spain, Mexico, Sri Lanka).
- Buildings and statues that are still protected by copyright in their country (for example the Little Mermaid), and maps.
- People who died less than 60 years ago.
