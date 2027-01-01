# D. Database design

State: **proposed**, except `Settings`, `Accounts`, `Sessions`, `Titles`, `Releases` and `ReleaseFiles`, which are built (the classes in `Core/Kids` and the migrations are the exact truth). Schema `kids` in the same PostgreSQL database, with `KidsDbContext` and its own migrations in `Infrastructure/Kids/Migrations`.
No existing table is changed.

## The brief's tables

| Brief | Becomes |
| --- | --- |
| Book, BookVersion, BookPage, PageAsset | **Exist**: `Books`, `BookVersions`, `Pages`, `Assets` |
| StoryContent | **Exists**: `Pages.Text`, `StoryParts` |
| StoryLocalization | **Exists**: a book with `EditionOfId` |
| CharacterReference | **Exists**: `Characters` |
| UserAccount | **Exists**: `shop.Users`; the app's own facts in `kids.Accounts` |
| PageRelationship | New: `PageExtras` |
| PublishingRecord | New: `Releases` |
| AudioTrack, AudioSegment, Narrator | New: `Narrations`, `NarrationClips`, `Narrators` |
| Activity | New: `Activities` |
| UserDevice | New: `Sessions` |
| UserReadingProgress, UserActivityProgress, UserFavourite, UserAchievement, UserArtwork | New: `ReadingProgress`, `ActivityProgress`, `Favourites`, `Achievements`, `Artworks` |
| AudioGenerationJob | No table: Hangfire keeps jobs, `Costs` keeps the money |
| AudioConfiguration | No table: `Settings` |
| ActivityConfiguration, ActivityAsset | No table: `Activities.ConfigJson`, and files of its release |
| ActivityType | No table: a list in code, because each kind needs code |
| UserPreference | No table: `Accounts.PreferencesJson` |
| DownloadRecord | On the phone only. What someone downloaded is not our business |
| Subscription, Plan, Entitlement, Transaction | **Later**. Not created |

31 in all: 8 exist, 12 new, 7 without a table, 4 later. Ten more small tables are needed: `Titles`, `Categories`, `TitleCategories`, `ReleaseFiles`, `Sounds`, `Accounts`, `SyncedLines`, `ArtworkVersions`, `DailyCounts` and `Settings`.

## How they hang together

```mermaid
erDiagram
  Books ||--o| Titles : "picked for the app"
  Titles ||--o{ Releases : "published as"
  Activities ||--o{ Releases : "published as"
  Releases ||--|{ ReleaseFiles : uses
  Titles }o--o{ Categories : "TitleCategories"
  Titles ||--o{ PageExtras : adds
  Titles ||--o{ Narrations : "read in"
  Narrators ||--o{ Narrations : reads
  Narrations ||--|{ NarrationClips : has
  Titles |o--o{ Activities : "belong to"
  ShopUsers ||--o| Accounts : "uses the app"
  Accounts ||--o{ Sessions : "signed in on"
  Accounts ||--o{ ReadingProgress : keeps
  Accounts ||--o{ ActivityProgress : keeps
  Accounts ||--o{ Favourites : keeps
  Accounts ||--o{ Achievements : earns
  Accounts ||--o{ Artworks : makes
  Artworks ||--|{ ArtworkVersions : "saved as"
```

## Rules for all tables

- Ids are `uuid` version 7, as everywhere in Book Studio. For artwork the **phone** makes the id, so it exists offline.
- Times are `timestamptz` in UTC. Enums are stored as text of at most 40 letters, as in `BookStudioDbContext`.
- Links into other schemas (`BookId`, `UserId`) are plain ids without a database link, as `shop.BookOffers.BookId` is today. A nightly job looks for lost ones.
- A `?` means "may be empty". PK is the main key, FK a link, UQ unique, IX an index.

## Content

### Titles

Built with fewer columns than below: name, text, ages, "show first", the KDP Select tick and whether a copy is being made. What children see stands in the release itself, so a typed change never shows before it is published.
`Categories` and publishing at a set time wait until there are enough books to need them.

One thing in the app's library: a story, a colouring book or both. Kept until the owner deletes a title that was never published.

| Column | Type | |
| --- | --- | --- |
| Id | uuid | PK |
| BookId | uuid | UQ. The Book Studio book |
| Kind | varchar(40) | `Story`, `Colouring`, `Comic` |
| Name, Blurb | varchar(200), varchar(1000) | Blurb starts from the approved listing |
| Language | varchar(40) | |
| OriginalBookId | uuid | IX. Same for all languages of one book |
| AgeFrom, AgeTo | smallint | Check: 0 ≤ from ≤ to ≤ 18 |
| Theme | varchar(200)? | For "you may like" |
| Featured, Sort | boolean, int | |
| Visible | boolean | |
| CurrentReleaseId | uuid? | FK Releases |
| FirstPublishedAt | timestamptz? | IX with Visible, for "new" |
| Opens30Days | int | From `DailyCounts`, for "popular" |

Search uses `ILIKE` on `Name`, as the shop does. A search index can come when there are thousands of titles.

### Categories, TitleCategories
`Categories`: Id, Name, NameTamil?, Icon, Sort, Active. Slug is UQ. `TitleCategories`: TitleId + CategoryId, PK both, deleted with either.

### PageExtras
What the owner adds to a page for the app. The book itself stays as printed.

| Column | Type | |
| --- | --- | --- |
| TitleId, PageNumber | uuid, int | PK both, FK Titles |
| Layout | varchar(40) | One of the eight layouts |
| SpotsJson | jsonb | At most 20 spots: place, size, kind, what happens |
| EffectsJson | jsonb? | Movement and sound of the whole page |
| ColouringTitleId, ColouringPage | uuid?, int? | The matching page to colour |
| ActivityId | uuid? | FK Activities, set to empty when deleted |

### Releases

Built: the states are `InReview`, `Published`, `Withdrawn` and `Replaced`. Approving and publishing are one tap, so there is no separate `Approved`. A copy nobody published is deleted when a new one is made; one that was published is kept for ever.

The fixed copy. **A published row is never changed** except its state; a trigger in the database refuses anything else.

| Column | Type | |
| --- | --- | --- |
| Id | uuid | PK |
| TitleId, ActivityId | uuid?, uuid? | FK. Check: exactly one is set |
| Number | int | UQ with TitleId, UQ with ActivityId |
| BookVersionNumber | int? | Which approved version it was made from |
| State | varchar(40) | `InReview`, `Approved`, `Published`, `Withdrawn`, `Replaced` |
| ManifestJson | jsonb | Everything the phone needs |
| ManifestHash | char(64) | The `ETag` |
| MinAppVersion | varchar(20) | |
| AiDisclosure | jsonb | Copied from the listing; voice added |
| PublishAt | timestamptz? | IX where state is `Approved` |
| PreparedBy, ApprovedBy | varchar(256) | |
| PreparedAt, ApprovedAt?, PublishedAt?, WithdrawnAt? | timestamptz | |

Kept for ever: it is the proof of what children saw.

### ReleaseFiles
ReleaseId + Hash, PK both. Role (`Picture`, `Cover`, `Lines`, `Map`, `Voice`, `Sound`), Variant, Page?, Type, Bytes, Width?, Height?, DurationMs?. IX on Hash, to know when a file is unused.

## Sound

### Narrators
Id, Name, Kind (`Recorded`, `Ai`), Language, Provider?, Voice?, Style?, Speed numeric(3,2), ConsentBy?, ConsentAt?, Active. Check: a recorded voice has its consent.

### Narrations
Id, TitleId FK, NarratorId FK, Language, BookVersionNumber, State (`Draft`, `Making`, `Ready`, `Approved`, `Stopped`), Problem varchar(300)?, ApprovedBy?, ApprovedAt?, CreatedAt. UQ: TitleId + NarratorId + BookVersionNumber.

### NarrationClips
Id, NarrationId FK, PageNumber, Sentence, Words text, WordsHash char(64), FilePath varchar(500), DurationMs, RedoCount (check 0 to 3). UQ: NarrationId + PageNumber + Sentence. A recorded page is one clip with `Sentence` 0 and optional `MarksJson`.

### Sounds
Music and effects. Id, Name, Kind (`Music`, `Effect`), FilePath, DurationMs, Source, Licence, Active. **Source and licence must be filled in.**

## Activities

Id, Kind varchar(40), Name, Instructions varchar(300), InstructionsSound?, AgeFrom, AgeTo, Difficulty (1 to 3), ConfigJson jsonb, TitleId? FK, PageNumber?, CategoryId? FK, Theme?, Sort, Visible, CurrentReleaseId?, CreatedAt, UpdatedAt. IX: Visible + Kind, TitleId.

## Accounts

| Table | Columns | Keys | Kept |
| --- | --- | --- | --- |
| Accounts | UserId, CreatedAt, AdultConfirmedAt, ConsentVersion, PreferencesJson jsonb | PK UserId | Until deleted |
| Sessions | Id, UserId, KeyHash, OldKeyHash?, Turn, TurnSeen, StatementHash, DeviceName, Platform, AppVersion, CreatedAt, LastUsedAt, EndedAt?, EndReason? | PK Id, FK UserId, UQ KeyHash, UQ StatementHash, IX OldKeyHash, IX UserId | Ends after 60 quiet days or a year; deleted 30 days after signing out, at the next sign-in |
| ReadingProgress | UserId, TitleId, LastPage, FurthestPage, VoiceMs, FinishedAt?, ListenedAt?, OpenedAt, ChangedAt | PK UserId + TitleId, IX UserId + ChangedAt | Until deleted |
| ActivityProgress | UserId, ActivityId, BestStars (1 to 3), TimesDone, FirstDoneAt, ChangedAt | PK UserId + ActivityId | Until deleted |
| Favourites | UserId, Kind, TargetId varchar(64), Removed, ChangedAt | PK UserId + Kind + TargetId | Removed ones 90 days |
| Achievements | UserId, Key varchar(60), EarnedAt | PK UserId + Key | Until deleted |
| SyncedLines | UserId, LineId uuid, At | PK UserId + LineId | 90 days |

Stars aren't stored as a sum: they are counted from finished things, so they can't go wrong.

### Artworks, ArtworkVersions

| Artworks | Type | |
| --- | --- | --- |
| Id | uuid | PK, made by the phone |
| UserId | varchar(450) | IX with ChangedAt |
| Kind | varchar(40) | `Colouring`, `Free` |
| ReleaseId, Page | uuid?, int? | The drawing it is based on. That release's files stay as long as the artwork |
| Name | varchar(80) | Picked from a list of words, not typed, so no child's name lands here |
| Finished | boolean | |
| Version | int | The newest one; checked on every save |
| Favourite, ChangedAt, DeletedAt? | | Really deleted after 30 days |

`ArtworkVersions`: ArtworkId + Number PK, BasedOn int, FilePath, ThumbPath, Bytes int, Hash char(64), SavedAt, SessionId?. The newest five are kept, and always the newest finished one.

## Other

- `DailyCounts`: Day, Measure, Target, PK all three, Count bigint. Has no column a person could be found with.
- `Settings`: Key PK, Json, UpdatedAt, UpdatedBy. Holds `AccountRule`, ads and their places, sign-in, featured rules, smallest app version, badge list.

## On the phone (SQLite)

| Table | Holds |
| --- | --- |
| `titles`, `categories`, `activities` | The library as last seen |
| `releases`, `files`, `release_files` | What is stored, fingerprint, size, last used, state (`waiting`, `part`, `ready`, `bad`) |
| `downloads` | Queue, order, tries |
| `reading`, `activity_results`, `favourites`, `badges` | As on the server, with `owner` = this phone or an account |
| `artworks`, `artwork_versions` | Where the files are, version, last version the server has |
| `outbox` | Line id, kind, content, made at, tries |
| `settings` | Remote settings as last seen, and this phone's own |

`owner` is what makes "no account" and "signed in" the same design. Signing in changes the owner of this phone's rows to the account and puts them in the outbox. Signing out asks first if something isn't synced yet.

## Migrations

1. One migration for each phase that needs it, only adding. They run when the web app starts, as today.
2. The previous release must still work after it, because a failed deploy goes back without the database.
3. The checklist in `docs/deployment/PRODUCTION-READINESS.md` applies: read the SQL, take a backup, look at the site after.
4. `shop.Users` gets no new column.
5. Risk: deleting a customer in the shop leaves rows here. The shop's delete therefore also calls the kids part, and the nightly job finds what slipped through.

## Deleting an account

In one go: end all sessions; delete artwork files, then all rows; if the person has no orders, addresses or password in the shop, also the `shop.Users` row, otherwise it stays for the shop and the app says so. Database copies are kept 14 nights, so the last trace is gone after about two weeks.
