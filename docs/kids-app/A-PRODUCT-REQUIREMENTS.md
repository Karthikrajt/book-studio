# A. Product requirements

State: **proposed**. Nothing here exists yet.

## The product

Book Studio Kids is a free phone app where children read, hear and colour the brand's own books, play small games about them and keep what they make.
Android first. iPhone later from the same code.

**In one journey:** a child opens a dinosaur story, reads it, hears it, colours the dinosaur, does its puzzle, and finds the picture and a new badge in
My creative world.

## Who it is for

| Person | Wants | So the app |
| --- | --- | --- |
| A child of 3 to 5 who can't read | Pictures, sounds, big things to press | Works without reading: icon, colour and voice on everything |
| A child of 6 to 10 | Choice, finishing things, showing them | Search, badges, a gallery, sharing only through a grown-up |
| A grown-up who hands over the phone | Peace of mind, no surprise costs, works in the car | No chat, no buying, no links without a grown-up check, downloads |
| The owner | One place to work, mostly from a phone | Everything in `/studio`, nothing published without an OK |

## The five parts

| Part | First release |
| --- | --- |
| **Story books** | Library with covers, categories, ages, search and favourites; reader with swipe, text size, languages, tappable things; carries on where it stopped |
| **Colouring books** | Fill, brush, pencil, marker, rubber, any colour, undo and redo, zoom, saved by itself, save as a picture |
| **Listen to stories** | Recorded and AI voices, speed, music and its volume, sleep timer, pages turn by themselves, words light up where the timing is known |
| **Activities and games** | All 14 kinds from the brief, from one game engine |
| **My creative world** | Artwork, stories, badges, collections, free drawing with backgrounds and stickers |

All five must work together: every story can point to its colouring pages and games, and every finished thing lands in My creative world.

## What the first release leaves out

| Left out | Why |
| --- | --- |
| Buying, subscriptions, locked content | The brief. Only a place for it is kept ([C](C-TECHNICAL-ARCHITECTURE.md#13-future-subscription)) |
| Parent, child or family accounts | The brief |
| Chat, public profiles, sharing inside the app, location | Child safety |
| AI that makes things inside the app | Cost, safety and store rules |
| Recommendations from what a child did | Tracking of children. "You may like" uses the book's theme and age |
| iPhone | Later. Apple has its own [rules for children's apps](https://developer.apple.com/app-store/review/guidelines/) on ads and sign-in, to be read then |

## Money

Free, paid for by a few ads. Ads appear only where nothing is being read, heard, coloured or played, and can be switched off from the studio. Nobody can
promise what they earn: ads for children can't be personal, and fewer are on offer. **Real reasons to build the app are the brand and a second use for
finished books.** Whether it also sells books is unknown until it is measured.

## How we know it works

Measured with counts that name nobody ([C](C-TECHNICAL-ARCHITECTURE.md#counting-without-following-anyone)). Targets are a starting guess, to be reset after the first month.

| Question | Measure | First target |
| --- | --- | --- |
| Do stories get finished? | Finished out of opened | 40% |
| Do children make things? | Pictures finished per 100 app openings | 20 |
| Is it solid? | App openings without a crash | 99.5% |
| Is anything lost? | Reports of lost artwork | 0 |

## Journeys

| # | Journey | Ends when |
| --- | --- | --- |
| J1 | Opens the app the first time | Home shows, without any question |
| J2 | A grown-up signs in with Gmail | The server has checked Google's statement, and what was on the phone joins the account |
| J3 | Reads and comes back | The story opens at the same page, also on another signed-in phone |
| J4 | Listens at bedtime | The sleep timer ends the story softly |
| J5 | Colours, is interrupted, carries on | Nothing is missing, even if the phone ran out of battery |
| J6 | Finishes a puzzle | A star flies to My creative world |
| J7 | Is offline on a train | Downloaded things all work and sync later |
| J8 | The owner publishes | The book is in the app within 5 minutes |
| J9 | Later: someone buys Premium | The server checks it and ads stop. Design only |

The matching tests are in [I](I-TESTING-AND-RELEASE.md#the-nine-journeys).
