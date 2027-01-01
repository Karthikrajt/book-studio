# Book Studio Kids

*Read. Listen. Colour. Play. Imagine.*

The plan for the children's phone app that shows Book Studio's finished books. Asked for by the owner on 2027-01-01.
**Nothing is built yet.** These pages are Phase 0 (audit) and Phase 1 (specification) of the owner's brief.

![First look: home, a story, colouring, listening, a puzzle and My creative world](first-look.png)

*A drawing made for this plan, not a working app. Titles and numbers are made up; the children are from the owner's own pictures.*

## Pages

| | Page | What it answers |
| --- | --- | --- |
| 0 | [Audit](AUDIT.md) | What Book Studio already has, what is missing, risks, questions. **Start here** |
| A | [Product requirements](A-PRODUCT-REQUIREMENTS.md) | What the app is, for whom, and what the first release holds |
| B | [Software requirements](B-SOFTWARE-REQUIREMENTS.md) | Every requirement, numbered, with its acceptance test |
| C | [Technical architecture](C-TECHNICAL-ARCHITECTURE.md) | How it is built, with the 13 diagrams |
| D | [Database design](D-DATABASE-DESIGN.md) | Tables on the server and on the phone |
| E | [API](E-API-SPECIFICATION.md) | Addresses, examples, errors |
| F | [Screens and look](F-UI-UX-SPECIFICATION.md) | Every screen, colours, sizes, words |
| G | [Admin work](G-ADMIN-WORKFLOW.md) | How the owner gets a book into the app |
| H | [Roadmap](H-IMPLEMENTATION-ROADMAP.md) | Phases, order, effort, what waits for what |
| I | [Testing and release](I-TESTING-AND-RELEASE.md) | Tests, store steps, monitoring, going back |
| J | [Task tracker](J-TASK-TRACKER.md) | Every task with its state |

## How to read them

Four words are used the same way everywhere:

- **Verified**: seen in this repository on 2027-01-01 (commit `0d0a931`), with the file named.
- **Proposed**: designed here, doesn't exist yet.
- **Assumed**: a guess to check, with how to check it.
- **Later**: not in the first release.

## Decisions the owner makes

| # | Question | Recommended | Needed before | State |
| --- | --- | --- | --- | --- |
| D1 | Must a child sign in with Gmail to open the app? | Optional, for grown-ups. Google's rules don't allow it to be required ([why](AUDIT.md#the-one-conflict-that-can-stop-the-app)) | Phase 2 | **Decided 2027-01-01: optional, for grown-ups** |
| D2 | Does the app join the vision (`docs/VISION.md`) as a new part V8? | Yes, or decide which of V3 and V5 waits for it | Phase 2 | **Open** |
| D3 | Which books are free in the app, when the same books are sold on Amazon and Etsy? | A book the owner picks, one by one; start with 10 stories and 10 colouring books | Phase 3 | **Open** |
| D4 | The name and the permanent app id | "Book Studio Kids", `in.dhiruvs.kids`. The id can never change after the first upload | First store upload | **Open** |
| D5 | A voice service for AI narration (a new paid service) | Google Cloud Text-to-Speech, because it lists Tamil and OpenAI closes its simple speech models on 6 January 2027 | Phase 5 | **Open** |
| D6 | Where artwork and media are kept once there are many users | The server first, a storage service before a public launch | Phase 9 | **Open** |
| D7 | A lawyer's look at children's data in India (DPDP) and the US (COPPA) | Yes, before the app is public | Phase 11 | **Open** |

## Vision check

```text
Vision check: OFF COURSE until the owner adds the app to the vision
Serves: no part of V1 to V7 by name. Closest is V4 (bring books to buyers online), because the app shows the brand to families
Helps: finished books get a second use, and the brand gets a place on the phone
Watch: no income is proven (children's ads fill less, and no profile-based ads are allowed); it is the largest piece of work so far;
       it comes before V3 (videos) and V5 (daily trends, 1 of 3 parts built); books given away here are also sold elsewhere
Do next: the owner answers D2. Until then only documents are written
```

The owner asked for the app in full knowledge that it is new work (the brief of 2027-01-01). Writing the plan follows that wish. Building waits for
D2 and an approval of Phase 2, as the constitution asks for every phase.
