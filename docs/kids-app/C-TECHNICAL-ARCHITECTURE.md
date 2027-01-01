# C. Technical architecture

State: **proposed**, except where a box or sentence says "exists". The 13 numbered sections hold the 13 diagrams of the brief.

## 1. The whole system

```mermaid
flowchart LR
  subgraph Phone
    A[Flutter app] --- L[(SQLite + files)]
  end
  subgraph Server["Server (exists)"]
    N[Nginx] --> W[Web app<br/>+ Kids API<br/>+ Kids screens in /studio]
    W --> DB[(PostgreSQL<br/>+ schema kids)]
    K[Worker<br/>+ queue kids] --> DB
    K --> F[(Files)]
    N -->|published files| F
    W --> F
  end
  A -->|/api/mobile/v1| N
  A -->|/kids-files| N
  A -->|sign-in, grown-ups| G[Google]
  A -->|ads for children| M[AdMob]
  W -->|check statement| G
  K -->|voices| T[Voice service]
  O[Owner] -->|/studio| N
```

New parts carry a "+". There is no new program on the server, no second database and no second admin portal.

| New code | Place | Like today's |
| --- | --- | --- |
| Rules: merging progress, badges, activity settings, release states | `src/BookStudio.Core/Kids` | `Core/Shop` |
| Work: releases, voices, artwork, accounts, jobs, `KidsDbContext` | `src/BookStudio.Infrastructure/Kids` | `Infrastructure/Shop` |
| API and app sign-in | `src/BookStudio.Web/Kids` | `Web/Shop` |
| Owner's screens | `src/BookStudio.Web/Components/Pages/Kids` | `Components/Pages/Books` |
| The phone app | `mobile/` | new |
| App checks and builds | `.github/workflows/mobile.yml` | `shop.yml` |

## 2. The phone app

```mermaid
flowchart TD
  subgraph Presentation
    S[Screens] --> C[Cubits]
  end
  subgraph Domain
    U[Rules and models<br/>no Flutter, no network]
  end
  subgraph Data
    R[Repositories] --> Q[(SQLite: Drift)]
    R --> FS[(Files)]
    R --> API[API client: Dio]
    OB[Outbox + sync] --> Q
    OB --> API
  end
  C --> U
  C --> R
  subgraph Shared
    AU[Session] --- EN[Entitlements] --- CF[Remote settings] --- LG[Log without names]
  end
  C --> Shared
  API --> AU
```

**Screens read the phone, never the network.** A repository shows what is stored and refreshes it behind. That one rule gives offline use, quick screens and one place for errors.

| Need | Choice | Version seen 2027-01-01 | Why |
| --- | --- | --- | --- |
| Flutter / Dart | Stable channel, fixed in the repository | 3.50.4 / 3.14.4 | Newest stable |
| State | `flutter_bloc`, Cubits; full BLoC only for the player and canvas | 9.1.4 | Asked for |
| Navigation | `go_router` | 18.2.1 | Asked for. One guard holds `AccountRule` |
| Network | `dio` | 5.12.0 | Renewing access and repeating a call in one place |
| Storage | `drift` on SQLite | 2.36.0 | Typed tables and tested migrations |
| Secrets | `flutter_secure_storage` | 11.2.0 | Android's protected storage |
| Sign-in | `google_sign_in` | 7.2.0 | Google's own |
| Sound | `just_audio` with `audio_service` | 0.10.6, 0.18.19 | Lock screen and background |
| Wi-Fi or mobile data | `connectivity_plus` | 7.3.2 | Downloads over Wi-Fi only; trying again when the network is back. Nothing runs while the app is closed, so `workmanager` isn't needed |
| Ads | `google_mobile_ads` | 9.3.0 | Google's own; must be a version listed for children at release time |
| Putting things together | `get_it` | 9.3.0 | Small; no generated code |
| Game engine | none at first | – | Flutter's own widgets and `CustomPainter` are enough for all 14 kinds. `flame` only if a later game needs it |

Each package's licence is checked when it is added, as the constitution asks. Feature folders are those of the brief, with two joined: `games` into
`activities`, and `artwork` into `creative_world`, because each pair would share all its code.

**Errors** have four kinds only: no network, sign in again, not there any more, something broke. Each has one sentence and one button. **The app's log** holds
the error type, screen, app version and phone model. Never a name, title, address or drawing.

## 3. The server

```mermaid
flowchart TD
  Q[Request] --> H[Nginx] --> G{/api/mobile?}
  G -->|no| E[Shop and studio, unchanged]
  G -->|yes| P[Kids pipeline<br/>no cookies, own limits, own cache rules]
  P --> AU[Access key check<br/>session still valid?]
  AU --> EP[Endpoints] --> SV[Services in Infrastructure/Kids]
  SV --> RU[Rules in Core/Kids]
  SV --> KD[(kids)]
  SV -->|read only| BD[(public)]
  SV -->|accounts| SD[(shop.Users)]
  J[Jobs, queue kids] --> SV
```

Small, tested changes to existing files:

| File | Change |
| --- | --- |
| `Web/Shop/ShopAccess.cs` | `UseShopApi` leaves `/api/mobile` to the kids pipeline, which answers errors in the same RFC 9457 form |
| `Web/Shop/GoogleSignIn.cs` | The check of Google's statement becomes callable for a statement sent by the app. Same checks, same client as audience |
| `Web/Program.cs`, `Worker/Program.cs`, `DependencyInjection.cs` | One line each to add the kids part, its migrations and its queue |
| `Infrastructure/Ai/AiGateway.cs`, `Core/Ai/AiModels.cs` | The sound model and its guarded call |
| `deploy/nginx/bookstudio.conf` | `/kids-files/` served from disk |
| `Infrastructure/Backup/FilesBackup.cs` | Leaves out artwork, which gets its own copy |

**Access keys** (built, K2-02). The short key (15 minutes) holds only the session's number and its end, protected with the data-protection keys the server already
keeps and backs up. It does the job of a JWT without a new package or a new secret. The long key (renewal) is a random number; only its fingerprint is stored, in
`kids.Sessions`. Every request looks the session up, as the shop does with cookies, so signing out and blocking count at once. A used renewal key that comes back ends the
session, with one exception: if its successor was never used, the answer was lost on a weak network, and the phone gets a new pair.

**Memory and processor.** The kids queue has one thread. Cutting pictures into sizes and finding areas happens once, when the owner prepares a release, never when a phone asks.

## 4. Publishing

```mermaid
stateDiagram-v2
  [*] --> Draft: owner picks a book that passed Gates 1 to 3
  Draft --> InReview: Prepare (copy made, checks green)
  InReview --> Draft: Change something
  InReview --> Approved: Owner looked at the phone preview, Approve
  Approved --> Published: Publish now or at a set time
  Published --> Withdrawn: Unpublish, or the book left Gate 3
  Withdrawn --> Published: Publish again
  Published --> [*]: Release n+1 takes its place
```

This comes **after** the three gates and replaces none of them. The checks before "InReview": every picture there, every page's words as in the approved version, no
unsafe page (`BookVersion.UnsafeReason`), spots inside the page, every clip fits its words, every linked activity published.

What is in a release: a list of pages (`ManifestJson`) and files. A file's name is its SHA-256 fingerprint, so the same picture in two releases is stored
once and a phone may keep it for ever. Files nobody uses any more are deleted after 30 days.

## 5. Gmail sign-in

```mermaid
sequenceDiagram
  participant A as App
  participant G as Google
  participant S as Server
  participant D as Database
  A->>A: Grown-up check (year of birth, not saved)
  A->>G: Sign in, with a one-time number
  G-->>A: Signed statement (ID token)
  A->>S: POST /auth/google: statement, number, phone name
  S->>G: Google's public keys (kept for hours)
  S->>S: Signature, issuer, audience, time, number
  S->>D: Find by Google's fixed number for the person, or make the account
  S->>D: New session, only the fingerprint of the renewal key
  S-->>A: Access key (15 min) + renewal key
  A->>A: Renewal key into protected storage
  Note over A,S: Later
  A->>S: POST /auth/refresh
  S->>D: Key used before and its successor in use? End the whole session. Else swap it
  S-->>A: New pair
```

- `AccountRule` comes with the remote settings. `Optional` (the owner's decision): sign-in is offered in Grown-ups only. `Off`: hidden, and existing sessions keep working for 30 days so artwork can be
  brought back to the phone. `Required`: the guard sends everyone to sign-in first; not allowed by Google for a children's app.
- **An email that already has a shop password** isn't joined silently. The existing rule stays (`GoogleSignIn.CustomerAsync`): link Google once in the shop. This stops someone
  who registered another person's address first from getting into their app account.
- Renewal keys last 60 days from last use and 1 year at most.
- Google Cloud needs one more client of the kind "Android" (app id and signing fingerprint) in the shop's project. The server's secret stays on the server.

## 6. Reading a story

```mermaid
sequenceDiagram
  participant C as Child
  participant A as App
  participant L as Phone storage
  participant S as Server
  C->>A: Taps a cover
  A->>L: Is release n here?
  alt not here
    A->>S: GET /books/id (list of pages)
    A->>S: Files of pages 1 to 3, then the rest
    S-->>A: Files, checked by fingerprint
  end
  A->>L: Last page for this book
  A-->>C: Opens there
  C->>A: Turns the page or taps a spot
  A-->>C: Movement, sound or speech
  A->>L: Page, time + a line in the outbox
  A--)S: Later, if signed in: POST /sync
```

Layouts: `TextAndPicture`, `PictureOnly`, `TextWithVoice`, `Interactive`, `Animated`, `WithActivity`, `WithColouring`, and `Comic`, which Book Studio already makes. An
unknown layout falls back to picture plus words. Positions are shares of the picture's width and height (0 to 1), so they fit every screen.

"Animated" means simple movements set by the owner (float, wiggle, grow, sparkle, drift) on a spot or a cut-out picture. Full cartoons aren't planned here.

## 7. A recorded voice

```mermaid
sequenceDiagram
  participant O as Owner
  participant W as Studio
  participant F as Files
  participant P as Phone
  O->>W: New narration: book, language, whose voice, "they agreed" tick
  O->>W: One MP3 or M4A for each page
  W->>W: Real type, at most 10 MB, length, loudness note
  W->>F: Saved, with the fingerprint of the page's words
  O->>W: Listens page by page, optional marks for sentences
  O->>W: Approve
  W->>W: Part of the next release
  P->>W: Gets the release
```

Files are kept as uploaded; no converting program is added to the server. Advice on the screen: mono, 64 to 96 kbit/s, about 0.5 to 0.7 MB a minute.

## 8. An AI voice

```mermaid
sequenceDiagram
  participant O as Owner
  participant W as Studio
  participant K as Worker
  participant G as AiGateway
  participant V as Voice service
  O->>W: Make narration: voice, style, speed
  W-->>O: "About ₹13 for this book"
  O->>W: Yes
  W->>K: Job in the kids queue
  loop each sentence not made yet
    K->>G: Sound for these words
    G->>G: Month and book limits, Cost row first
    G->>V: Words, voice
    V-->>G: Sound
    K->>K: Save clip, its length, its words' fingerprint
  end
  K->>W: Ready, or stopped with a reason and an alert
  O->>W: Listens, redoes a page (3 at most), approves
```

- **`IAudioModel`** in Core, a real one in Infrastructure, a stand-in for tests. No such interface exists today.
- **Sentence by sentence** gives exact times for lighting up words, without needing the service to report them. Clips of a page are played one after another without a gap.
- **Which service (D5)**: Google Cloud Text-to-Speech lists [Tamil among its Chirp 3 HD voices](https://docs.cloud.google.com/text-to-speech/docs/chirp3-hd) and asks
  [$30 a million letters, the first million each month free](https://cloud.google.com/text-to-speech/pricing). Its Tamil should be heard by the owner before deciding.
- **Cost (estimate)**: a 16-page story of about 800 words is some 4,800 letters: $0.14, about ₹13 at the ₹90 rate in `bookstudio.json`. A collection of ten stories of 600 words: about ₹97. Both count
  against the book's ₹300 limit, so a collection may wait for the owner's OK, as it should.
- A safety refusal or a busy service behaves as with pictures: busy is tried again, refused stops with a reason.

## 9. Colouring and saving

```mermaid
flowchart TD
  subgraph SRV["Once, on the server"]
    P[Page drawing 2100 × 2850, exists] --> A4[App size 1400 × 1900]
    A4 --> LN[Lines as see-through picture]
    A4 --> MP[Map: which area each dot belongs to]
  end
  subgraph Phone
    T[Touch] --> Z[Undo zoom: place on the page]
    Z -->|fill| LOOK[Look up the area] --> OPS[List of steps]
    Z -->|draw| STR[Stroke points] --> OPS
    OPS --> UN[Undo and redo move along the list]
    OPS --> SV[Saved within 2 s:<br/>new file, then swap]
    SV --> TH[Small picture]
    SV --> OUT[Outbox]
  end
  LN --> SHOW
  MP --> LOOK
  OPS --> SHOW[Screen, from bottom: background, filled areas, strokes, stickers, lines]
  OUT -->|signed in| S[PUT /artworks/id<br/>with the version it was based on]
  S -->|same base| OK[New version]
  S -->|other base| BOTH[Keep both]
```

| Question in the brief | Answer |
| --- | --- |
| Layers | Paper, then colours in the order of the steps (a fill covers what was drawn in its area, the rubber rubs out both), then the lines. Lines are always on top and are a file nobody writes to |
| Fill | No searching on the phone: the map says which area was touched. Instant, and it can't leak. Areas under 40 dots belong to their neighbour, so nothing tiny is untouchable |
| Own drawings without a map | Free drawing has no lines; fill there paints the background |
| Saved form | A small file of steps (JSON, zipped), not a picture. Expected 10 to 200 KB, at most 2 MB |
| Picture to share | Drawn on the phone when asked. PNG, 1400 × 1900 |
| Memory | Lines 2.7 MB, map 5.3 MB, one flattened picture 10.6 MB, the live stroke 10.6 MB: about 30 MB. Every 25 steps are flattened, and a small picture of that state is kept for undo |
| Accidents | The new file is written completely before it replaces the old one. The one before is kept too |

This has to be proven early: task K6-01 tries it on a cheap phone before the screen is built.

## 10. Playing a game

```mermaid
flowchart LR
  D[Activity: kind + settings JSON + pictures] --> LD[Load] --> CK{Kind and<br/>settings known?}
  CK -->|no| HIDE[Not shown]
  CK -->|yes| RU[Rule set<br/>plain Dart, no screen]
  RU <--> VW[View for the kind]
  VW -->|move| RU
  RU -->|hint, right| FB[Sound and movement]
  RU -->|solved| FN[Finish: 1 to 3 stars] --> PR[Progress + badges on the phone] --> OB[Outbox]
```

Three stars for solving it with no hint, two with some, one for getting there. Always at least one.

| Family | Kinds of the brief | Settings | Ready-made source |
| --- | --- | --- | --- |
| Pieces | Jigsaw | Picture, 2 × 2 to 6 × 6 | Any published page |
| Pairs | Picture matching, word matching, memory cards | 2 to 10 pairs, face up or down | Sticker sheets, flags, things |
| Choose | Quiz, counting, number, alphabet, shape, colour | Question, 2 to 4 answers, sound | `things.json` facts, `SmallPuzzles.Count`, letters |
| Find | Hidden objects | Picture, spots with names | Page pictures; the owner marks the spots |
| Path | Mazes | Columns, rows, seed | `Core/Activities/Maze` |
| Put | Drag and drop, number and letter order | Things, places | Sticker sheets |
| Challenge | Educational challenges | A list of other activities | – |

Seven rule sets make all 14 kinds. Word search and sudoku, which exist in Core, can follow later.

**Adding a new kind**: 1. a settings record with its checks in `Core/Kids/Activities`; 2. a rule set and a view in `mobile/`; 3. a form in the studio; 4. tests for the three; 5. the kind's first app version, so older apps hide it.

## 11. Offline and syncing

```mermaid
sequenceDiagram
  participant A as App
  participant L as Phone storage
  participant S as Server
  A->>L: Change + outbox line, saved together
  Note over A: No network: nothing else happens
  A->>S: Network back: POST /sync (up to 100 lines, each with its own id)
  S->>S: Seen this id? Skip. Else merge by the rule
  S-->>A: What is true now + what other phones changed
  A->>L: Merge, drop sent lines
  loop each changed picture
    A->>S: PUT /artworks/id, based on version 4
    alt server is at 4
      S-->>A: Saved as 5
    else server is already at 5
      S-->>A: 409 and version 5
      A->>L: Keep both: "Balloon" and "Balloon (other phone)"
    end
  end
```

| Thing | Rule when two phones differ |
| --- | --- |
| Reading | Last page: the later time. Furthest page: the larger. Finished: stays finished |
| Favourites | The later change wins, removing included |
| Badges, stars | Both together; never taken away |
| Game results | The best |
| Settings | The later change; text size and volume stay on each phone |
| Artwork | Never merged, never replaced: both are kept. Deleting goes to the bin for 30 days, and a change after the delete brings it back |

"Later" is the phone's clock, corrected by the difference to the server's, and never in the future.

**Downloads**: a book's list of files goes into a queue; three at a time; an interrupted download goes on with the next file; each is checked by its fingerprint; the book
shows as downloaded only when all are there. A new copy comes beside the old one. Limit 1 GB at first; the oldest unused book goes first. Artwork doesn't count and is never cleaned up.

**Without an account** there is no outbox sending at all. Everything stays on the phone, and the app says so to the grown-up.

## 12. Ads

```mermaid
flowchart TD
  SC[Screen with an ad place] --> C{Remote settings:<br/>ads on? place on?}
  C -->|no| NONE[No space kept]
  C -->|yes| E{Entitlement:<br/>free of ads?}
  E -->|yes, later| NONE
  E -->|no| F{Shown too often?}
  F -->|yes| NONE
  F -->|no| R[AdMob request:<br/>child treatment, rating G, not personal]
  R -->|nothing or no network| NONE
  R -->|ad| SHOW[Banner below the list, marked as an ad]
```

- Google's [rules](https://support.google.com/googleplay/android-developer/answer/9893335?hl=en): only ad software on the list for children, no advertising id from children, nothing that invites a wrong tap. If children are the only audience, AdMob
  [sends child-safe ads by itself](https://support.google.com/admob/answer/6223431?hl=en); we mark every request anyway.
- Banners only. No full-screen ads, no ads for a reward, none at start.
- The ad software starts only when the first ad place shows, and not at all when ads are off.
- `app-ads.txt` goes to the main address, where the shop's files are. AdMob's account and money side belong to the owner.

## 13. Future subscription

**Later. Nothing of this is built in the first release except the one class marked "now".**

```mermaid
sequenceDiagram
  participant A as App
  participant E as EntitlementService (now)
  participant ST as Play or App Store
  participant S as Server
  Note over A,E: First release: E answers "free plan" for everyone
  A->>ST: Buy (later)
  ST-->>A: Receipt
  A->>S: Receipt
  S->>ST: Is it real, until when?
  S->>S: Save entitlement and its end
  S-->>E: ads: off, premium: on, until ...
  E-->>A: Ads disappear
  ST--)S: Renewed, cancelled, refunded
```

Every screen asks `EntitlementService` one question, such as `has(Feature.noAds)`, and never looks at a plan. The server sends the list of features in `/config`;
today it is always the free list. If the subscription part fails, the answer is "free plan", and the app works as before.

## Counting without following anyone

Technical reports and use counts are two separate things.

| | What | How | Kept |
| --- | --- | --- | --- |
| Use | App opened, story opened and finished, listened, picture finished, game finished, download failed | The phone adds them up for a day and sends only sums: "story X opened: 3". No account, no phone id, no times. The server adds them to `DailyCounts` | 2 years |
| Technical | Crash, slow start, API error | Error type, place in the code, app version, Android version, phone model | 90 days |

No analytics company is used at first. Google Play shows crashes of installed apps by itself. Without an id, a phone can't be told apart, so "how many children came back" can't be answered. That is the price, and it is the safe side of the law.

## Security

| Danger | Answer |
| --- | --- |
| Made-up identity | Google's signature checked by the server; a number used once |
| Stolen renewal key | Works once; a second use ends the session |
| Somebody else's artwork | Every query holds the account's id; the answer is 404, not 403 |
| Harmful upload | Artwork files are unzipped with a size limit and read as steps; small pictures are drawn anew like shop pictures (`ShopImages`) |
| Flooding | Limits per session and address; 200 pictures and 200 MB an account |
| Copying all books | Possible with any app; the free books are public. Originals in print size never leave the server |
| The studio through the API | The kids endpoints have no admin address at all |
| Links out of the app | Only in Grown-ups, behind a small sum to solve |

## Files

| What | Form | Size (estimate) | Kept by phones |
| --- | --- | --- | --- |
| Story picture | WebP, 1080 and 1600 long side | 120 to 350 KB | For ever |
| Cover | WebP, 320 and 720 | 20 to 90 KB | For ever |
| Lines, map | PNG | 60 to 250 KB each | For ever |
| Voice | MP3 or M4A, mono | 0.5 to 0.7 MB a minute | For ever |
| Music, effects | MP3 or M4A | Under 2 MB, under 100 KB | For ever |
| Small artwork picture | WebP, 400 | 15 to 40 KB | Own account only |

A 16-page story with voice is about 6 MB. Folders: `kids/files/{first two letters}/{fingerprint}` (public, served by Nginx) and `kids/artwork/{account}/{picture}/{version}` (private, only through the API).
A storage service can take over behind `IFileStore` and one address in the settings (D6).
