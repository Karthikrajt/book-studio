# E. API

State: **proposed**, except `GET /config`, `/auth/*`, `GET /me`, `DELETE /me` and `PUT /me/preferences`, which are built (K2-01, K2-02, K2-05). Base: `https://dhiruvs.in/api/mobile/v1`. JSON, UTF-8, HTTPS only.

## The brief's addresses

| Brief | Becomes | Why |
| --- | --- | --- |
| `/auth`, `/home`, `/books`, `/activities`, `/artwork`, `/config` | The same (`/artworks`) | |
| `/stories` | `/books?kind=story` | One library, one shape |
| `/pages` | Inside `/books/{id}` | A page is never needed alone; one call instead of 16 |
| `/audio` | `/books?voice=true`, and voices inside `/books/{id}` | A voice belongs to a book |
| `/games` | `/activities` | The same thing |
| `/progress`, `/favourites`, `/achievements` | `/sync`, and `GET /me/state` | One call, works offline, sent once |
| `/downloads` | The file list inside `/books/{id}` | What is downloaded stays on the phone |

## Rules for every call

- **Headers**: `App-Version: 1.0.0`, `Accept-Language: ta` or `en`, and when signed in `Authorization: Bearer …`. Cookies are ignored.
- **Lists**: `page`, `size` (at most 50), `q`; the answer is `{ items, total, page, size }`, as in the shop's API.
- **Errors**: RFC 9457, as in the shop's API, plus a fixed `code` for the app. `detail` is a sentence for people.
- **Keeping**: lists and books have an `ETag`; asking again with `If-None-Match` answers 304. Lists may be kept 5 minutes, files for ever.
- **Changes** stay compatible: fields are added, never renamed or removed. Anything else is `/v2`. `/v1` lives as long as an app version that is still allowed uses it.
- **Description** for machines isn't served: this page is the list, and a test compares it with the addresses in the code.

| Status | `code` | The app does |
| --- | --- | --- |
| 400 | `invalid` (with `field`) | Shows the sentence |
| 401 | `signed_out`, `expired` | `expired`: renews once. `signed_out`: shows Grown-ups |
| 403 | `accounts_off`, `blocked` | Carries on without an account |
| 404 | `not_found` | Takes it out of the library |
| 409 | `newer_version` (with `current`) | Keeps both pictures |
| 413 | `too_big`, `full` | Says what to delete |
| 426 | `update_app` | Asks for an update; downloaded things still open |
| 429 | `slow_down` (with `Retry-After`) | Waits |
| 500, 503 | `broken`, `closed` | Uses what is on the phone |

| Limit | For one address | For one session (later, with syncing) |
| --- | --- | --- |
| Reading | 600 a minute | 300 a minute |
| Sign-in | 30 a minute | – |
| Syncing | – | 30 a minute |
| Saving pictures | 300 a minute | – |

## Addresses

| | Address | Account | What it does |
| --- | --- | --- | --- |
| GET | `/config` | no | Remote settings, features, server time |
| POST | `/auth/google` | no | Swap Google's statement for a session |
| POST | `/auth/refresh` | renewal key | New pair of keys |
| POST | `/auth/logout` | yes | End this session; `?all=true` ends all |
| GET | `/me` | yes | Name, email address, preferences, phones; pictures and space used online |
| PUT | `/me/preferences` | yes | A small JSON object, at most 4,000 letters |
| DELETE | `/me` | yes | Delete the account, with a fresh statement of Google's for the same person: `{ idToken, nonce }` |
| GET | `/home` | no | Rows of the home screen: picked by the owner, much loved, newest, stories, colouring. A row without books is left out |
| GET | `/books` | no | 24 at a time. Filter: `kind age language q page` |
| GET | `/books/{id}` | no | The published copy with its pages, and the same book in other languages |
| GET | `/files/{hash}` | no | A picture, by its fingerprint. Phones keep it for ever |
| GET | `/activities` | no | All games of today as cards: `id kind name language ageFrom ageTo books picture`. They are few, so the phone filters them itself |
| GET | `/activities/{id}` | no | The whole game: `across level rounds picture things questions places spots games`. Each kind fills only its own. 404 when one of its books left the app |
| POST | `/sync` | yes | What this phone knows; answers with what is true now |
| GET | `/artworks` | yes | All own pictures, also those in the bin: `id book page name finished favourite version changedAt deletedAt` |
| PUT | `/artworks/{id}` | yes | Save a version. The phone makes the id |
| DELETE | `/artworks/{id}` | yes | Into the bin for 30 days: `?basedOn=4`. 409 when another phone changed it since. Saving it again brings it back |
| GET | `/artworks/{id}/steps` | yes | Own files only: the picture as it was sent |
| GET | `/artworks/{id}/thumb` | yes | Own files only: the small picture |
| POST | `/counts` | no | Sums of a day, no id |
| GET | `/kids-files/{hash}` (outside `/api`) | no | A published file, straight from Nginx |

## Examples

### Sign in

```http
POST /api/mobile/v1/auth/google
{ "idToken": "eyJ…", "nonce": "q3f…", "adult": true, "consentVersion": "2027-01",
  "device": { "name": "Redmi Note", "platform": "android" } }

200
{ "accessToken": "CfDJ8…", "expiresIn": 900, "refreshToken": "k7Qe…",
  "account": { "name": "Meena", "isNew": true } }
```

The phone never sends an email address. Wrong statement: 401 `signed_out`. An address that has a shop password: 400 `invalid` with "Sign in to the shop once and link Google there".

### Settings

```http
GET /api/mobile/v1/config

200
{ "accountRule": "optional", "googleClientId": "1234….apps.googleusercontent.com", "minAppVersion": "1.0.0", "phoneVoice": true, "serverTime": "2027-03-01T08:00:00Z",
  "features": ["standard"], "filesUrl": "https://dhiruvs.in/kids-files/",
  "ads": { "on": true, "places": ["stories_list", "colouring_list"], "minSecondsBetween": 120 },
  "badges": [{ "key": "stories_5", "count": "stories", "at": 5 }] }
```

### One book

```http
GET /api/mobile/v1/books/0193…
If-None-Match: "9f2c…"

200
{ "id": "0193…", "release": 2, "releaseId": "0194…", "kind": "story", "name": "Bear's Lost Button",
  "ages": [3, 6], "language": "English", "languages": [{ "language": "Tamil", "id": "0195…" }],
  "ai": "Pictures and voice made with AI, checked by a person",
  "cover": { "small": "a1…", "large": "b2…" },
  "pages": [
    { "number": 1, "layout": "interactive", "text": "Bear looked under the mat.", "textPlace": "bottom",
      "picture": { "small": "c3…", "large": "d4…", "ratio": 1.0 },
      "spots": [{ "x": 0.72, "y": 0.55, "r": 0.09, "kind": "speak", "label": "Bear", "say": "Hello!", "sound": "e5…" }],
      "colouring": { "book": "0196…", "page": 4 }, "activity": null }
  ],
  "voices": [{ "id": "0197…", "name": "Grandpa", "ai": false, "clips": [{ "page": 1, "file": "f6…", "ms": 2310 }] }],
  "music": "a7…", "bytes": 6120334 }
```

Sounds come from `/files/{hash}` like pictures, also in parts (`Range`). A book without `voices` can be read by the phone's own voice when `phoneVoice` in `/config` is true.

### A page to colour

```json
{ "number": 4, "drawing": { "lines": "11…", "map": "12…", "width": 1400, "height": 1900, "areas": 37 } }
```

### Sync

```http
POST /api/mobile/v1/sync
{ "reading": [{ "book": "0193…", "page": 7, "furthest": 9, "finishedAt": null, "at": "2027-03-01T07:40:00Z" }],
  "favourites": [{ "book": "0193…", "on": true, "at": "2027-03-01T07:41:00Z" }] }

200
{ "refused": [],
  "reading": [{ "book": "0193…", "page": 7, "furthest": 12, "finishedAt": "…", "at": "2027-03-01T07:40:00Z" }],
  "favourites": [{ "book": "0193…", "on": true, "at": "2027-03-01T07:41:00Z" }],
  "books": [{ "id": "0193…", "kind": "story", "name": "Bear's Lost Button", "cover": "a1…" }] }
```

The same news may come twice, or late: the later page, the larger "furthest", the first "finished" and the later heart count. `refused` holds books the server doesn't know. `books` holds the covers of those that are in the app now.

### Sums of a day

```http
POST /api/mobile/v1/counts
{ "counts": [{ "measure": "opened", "book": "0193…", "count": 3 }] }

204
```

### Save a picture

```http
PUT /api/mobile/v1/artworks/01b0…
{ "basedOn": 4, "book": "0193…", "page": 4, "name": "w:sun", "finished": false, "favourite": true, "steps": "H4sI… (base64)", "thumb": "iVBO… (base64)" }

200 { "version": 5 }
409 { "code": "newer_version", "current": { "version": 5, "savedAt": "…", "finished": true } }
```

## Not in this API

Anything of the studio or the shop, prompts, costs, drafts, names of AI models, print files. A test lists every mobile address and compares it with the table above, as the shop's tests do for theirs.
