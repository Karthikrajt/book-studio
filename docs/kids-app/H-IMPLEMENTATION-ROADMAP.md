# H. Roadmap

Phases carry the brief's numbers (K0 to K13, "K" for kids). In the project's roadmap they take the numbers 70 to 83, because 58 to 63 are in use. Each building phase gets its own
`specs/NNN-kids-…` folder with spec, plan and tasks, and **starts only after the owner approves it**.

Effort is given as the project does it (S, M, L) with the number of pull requests, each small enough to read on a phone. No dates: they depend on approvals and on testing with real phones.

| Phase | Result the owner can see | Size | Pull requests | Waits for |
| --- | --- | --- | --- | --- |
| K0 Audit | [AUDIT.md](AUDIT.md) | S | 1, this one | – |
| K1 Specification | These pages | M | the same | – |
| K2 Base and sign-in | The app opens on a phone: home, crayon box, Grown-ups, Gmail | L | 5 | D2, approval |
| K3 Content and studio | A book published in the studio shows on the phone | L | 5 | K2, D3 |
| K4 Story books | Reading, spots, progress, favourites, languages | L | 4 | K3 |
| K5 Listening | Recorded and AI voices, player, lit words | L | 4 | K4, D5 |
| K6 Colouring | The full canvas | L | 4 | K3 |
| K7 Games | Engine and 14 kinds | L | 6 | K3 |
| K8 My creative world | Gallery, drawing, badges, artwork online | M | 3 | K4, K6, K7 |
| K9 Offline and sync | Downloads, conflicts, space | M | 3 | K8, D6 |
| K10 Ads | Banners in two places, off switch | S | 2 | K4, D4, an AdMob account |
| K11 Safety and quality | Checks, slow phones, TalkBack, law | M | 3 | all before, D7 |
| K12 Release | In the Play Store | M | 2 | K11, Play account, testers |
| K13 Subscriptions | Later | – | – | its own plan |

```mermaid
flowchart LR
  K1 --> K2 --> K3 --> K4 --> K5
  K3 --> K6
  K3 --> K7
  K4 --> K8
  K6 --> K8
  K7 --> K8
  K8 --> K9 --> K11 --> K12
  K4 --> K10 --> K11
  K5 --> K11
  K12 -.-> K13
```

K5, K6 and K7 don't touch the same files and could be done side by side if the owner approves two at once. Only one of them may bring a database migration at a time.

**First useful stop**: after K4 the app is a small, finished reader. It can be given to friends for testing, and it shows early whether children like it. Going on after K4 is a good moment to ask again.

## Changes to the brief's order, and why

| Change | Why |
| --- | --- |
| Phone storage and outbox in K2, not K9 | Everything from K4 on saves into them; adding them later means rewriting |
| The canvas is tried on a cheap phone at the start of K6 | It is the greatest technical risk |
| Testers are looked for during K6 | A new personal Play account needs [12 testers for 14 days](https://support.google.com/googleplay/android-developer/answer/14151465?hl=en-IN) |
| Privacy texts are begun in K2 | Google's sign-in page needs their address |

## What each phase must show

| Phase | Done when |
| --- | --- |
| K2 | Sign in, restart, still signed in; sign out; a second phone; `AccountRule` works in all three ways; the app opens without a network; Android build made by GitHub |
| K3 | Publish, see it on the phone; a draft can't be fetched; release 2 replaces 1; unpublish takes it away; studio and shop tests unchanged |
| K4 | STO-1 to STO-7; carries on where it stopped; spots set in the studio work without an app update |
| K5 | AUD-1 to AUD-8; no voice without approval; cost rows written |
| K6 | COL-1 to COL-8 on the test phone; the original's fingerprint unchanged |
| K7 | ACT-1 to ACT-5; the owner makes a quiz in the studio and plays it on the phone |
| K8 | WOR-1 to WOR-4; drawn on one phone, continued on another |
| K9 | Journey J7 with the server switched off; no artwork lost in 100 cut connections |
| K10 | ADS-1 to ADS-4 with test ads, then one real check |
| K11 | No open serious finding; the lawyer's points dealt with or accepted in writing |
| K12 | The [release list](I-TESTING-AND-RELEASE.md#release) is complete |

## Skills by phase

Before each phase the installed skills are listed again, because they change. "Used" will be written here only after the fact.

| Phase | Meant to be used | State |
| --- | --- | --- |
| K0, K1 | `frontend-design`, `ui-ux-pro-max`, `vision-check` | **Used** |
| K2 to K9 | `speckit-specify`, `speckit-plan`, `speckit-tasks`, `vision-check` before; `code-review` after | Planned |
| K2, K4, K6, K8 | `frontend-design`, accessibility review | Planned |
| K2, K3, K11 | `security-review` | Planned |
| K11 | `impeccable` (audit), `unslop` | Planned; made for web pages, so only their lists of signs help |
| Flutter, canvas, sound, games | No such skill is installed | Work from the packages' documents |

## Costs

| What | Cost | Note |
| --- | --- | --- |
| Google Play developer account | A one-time fee, see Google's sign-up page | Owner |
| AI voice | About ₹13 a story, the first million letters a month free | Estimate in [C](C-TECHNICAL-ARCHITECTURE.md#8-an-ai-voice); inside the monthly ₹9,500 limit |
| Storage service | Not decided (D6) | Needed when artwork and media pass about 15 GB |
| App's words and pictures | Existing artwork | |
| A cheap Android phone for tests | If none is at hand | 3 GB memory |
