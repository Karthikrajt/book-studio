# I. Testing and release

State: **proposed**.

## Kinds of test

| Where | Tool | What | When |
| --- | --- | --- | --- |
| Rules in Core | xUnit, in the existing test project | Merging, badges, game settings, release states | Every pull request |
| Server and database | xUnit with a real PostgreSQL, as `ShopSite` does today | API, sign-in with a stand-in for Google, publishing, deleting, limits | Every pull request |
| App's rules and storage | `flutter test` | Undo and redo, fill, outbox, games, migrations of the phone's database | Pull requests that touch `mobile/` |
| App's screens | Widget tests and comparison pictures | Every screen, English and Tamil, 360 and 800 px, double text size | The same |
| Whole app | `integration_test` on an Android emulator at GitHub against a real server with made-up data | The nine journeys | Before a phase ends |
| Real phones | By hand, with the list below | Feeling, sound, memory | Before a phase ends |

Tests never call real AI, Google, AdMob or stores. `mobile.yml` runs only when `mobile/` or the kids parts of the server change. The app can't be built for Android inside Claude's cloud machine today, because Android's download address isn't allowed there; GitHub builds it.

## The nine journeys

| | Journey | Test |
| --- | --- | --- |
| J1 | First opening | New phone, no network, then network; no question asked; nothing personal sent |
| J2 | Gmail | Right statement: in. Wrong signature, audience, number, time; blocked; cancelled; under 18: not in, each with its sentence. What was on the phone is in the account |
| J3 | Read | Open, turn to 7, kill the app, open: page 7. Second phone: page 7 |
| J4 | Listen | Pages follow the voice; timer ends with the screen off; a call pauses it |
| J5 | Colour | Fill, draw, kill the app 1 second after saving: all there. Undo 50, redo 50: same picture |
| J6 | Play | Solve each of the 14 kinds; stars and badge once, also when sent twice |
| J7 | Offline | Download, flight mode, read, hear, colour, play; back online: all synced |
| J8 | Publish | The steps of [G](G-ADMIN-WORKFLOW.md); a draft can't be fetched at any step |
| J9 | Later: subscription | Only: `EntitlementService` answers "free plan" and everything works |

## The hard cases

| Case | Must happen |
| --- | --- |
| Two phones change one picture offline | Two pictures, none lost |
| An old phone sends an unfinished picture over a finished one | Both kept, the finished one first |
| Deleted on one, changed on the other | It comes back |
| Phone full | "No space", the last good file untouched |
| Killed while saving | The file before opens |
| Renewal key used twice at the same moment by the app itself | One waits for the other; nobody is signed out |
| A stolen renewal key is used | The session ends, the person signs in again |
| The phone's clock is a year ahead | Progress isn't stuck in the future |
| Release replaced while it downloads | The old one stays readable |
| A release with an unknown layout, game or field | Shown simply, hidden, ignored |
| A Tamil page with the longest words at double size | Nothing cut off |
| 30 minutes of colouring | Memory doesn't grow steadily |

## Phones to try

A cheap one with 3 GB memory (the one that counts), a middle one, a tablet, the oldest Android version we allow. Flutter's own smallest version sets that one; it is fixed in K2.

## Release

### Before the first upload
- [ ] Decisions D1 to D7 answered
- [ ] Play developer account; app id fixed (D4)
- [ ] Signing with Google Play; the upload key in GitHub secrets and a copy in a safe place of the owner
- [ ] Builds for [Android 16 (API level 36)](https://developer.android.com/google/play/requirements/target-sdk) or what Google asks by then
- [ ] Android client for Gmail sign-in with the store's fingerprint

### Store page
- [ ] Target ages, as the app really is. This decides which rules apply
- [ ] Data safety form: what is collected with and without an account
- [ ] Privacy text, in the app and at a fixed web address, in English and Tamil
- [ ] [Delete-account page on the web](https://support.google.com/googleplay/android-developer/answer/13327111?hl=en) and in the app
- [ ] Content rating, "contains ads", AI statement
- [ ] Icon, pictures from the real app, short and long text in both languages

### Law and rules, to be confirmed by someone qualified
| Question | Why it is open |
| --- | --- |
| Is a grown-up's own account with a child's progress in it "a child's data" under DPDP, and what proves consent enough? | Child means under 18; no company for proving consent was [registered in November 2026](https://bestmediainfo.com/mediainfo/mediainfo-digital/dpdp-rules-targeted-ads-children-under-18-may-2027-brands-12916938) |
| Are not-personal ads by AdMob to children in order after 13 May 2027? | Targeted ones are forbidden; technical data still reaches Google |
| Does COPPA apply if the app is offered in the US? | If so, [the changed rule](https://www.federalregister.gov/documents/2025/04/22/2025-05904/childrens-online-privacy-protection-rule) counts. Starting in India only avoids the question at first |
| Will Google see the app as "primarily for children"? | Then `AccountRule` must be `Off` |
| Do all pictures, fonts, music and voices have rights for an app? | Books were made for print and PDF |

### The way out
1. Internal test: the owner and family.
2. Closed test: at least 12 people for 14 days without a break, if the account is a new personal one.
3. Review by Google: days to more than a week.
4. Production in India, 10% of people, then 50%, then all, each step after two quiet days.

### Watching
Server: the uptime check also asks `/api/mobile/v1/config`. Studio: failed jobs, disk over 80%, syncing errors raise alerts on Today and the phone. App: crashes in the Play Console, looked at daily in the first two weeks.

### Going back
| Problem | Do |
| --- | --- |
| A bad book | Unpublish: gone in 5 minutes |
| Ads or sign-in | Switch off in the settings: at most an hour |
| The server | It goes back by itself when a deploy fails its health check. The API only ever gains fields, so old apps keep working |
| The app | Stop the rollout, and send the version before with a higher number. A phone's app can't be taken back, so steps of 10% matter |
| The phone's database | Changes only add, and are tested from every released version |

### Live when
All of K12's checks are ticked, no serious fault is open, a copy of the server's files and database was brought back once as a trial, and the owner said yes.
