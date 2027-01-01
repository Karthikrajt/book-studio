# Report 081 (2 January 2027)

No serious finding is open. This was a check by Claude with tests, not by an outside expert.

## Security

| Looked at | Result |
| --- | --- |
| Who gets into the server | Every address needs an account's key except ten that are written down by name; a test tries all others with a made-up key |
| Another family's pictures | Every question to the database holds the account's number. A stranger's picture answers like one that doesn't exist. Tested |
| Keys on the phone | The short key lasts 15 minutes and is never saved; the renewal key works once and lies in the phone's protected place. A copied key ends the session. Android's backup is switched off |
| Signing in | Google's signed statement is checked on the server, with a one-time number. Deleting needs Google once more |
| Files that are sent | Size, type and content of a picture are checked; the small picture is made anew by the server |
| Too many requests | Limits for each internet address, tighter for signing in |
| Errors | A failure shows a number for support, never its inside |
| The finished app | GitHub looks for keys and permissions in each build |
| Known holes in packages | None reported for the server on this day |

## Privacy

| Looked at | Result |
| --- | --- |
| Without an account | A test visits every screen and reads every request: book lists, files, games, settings and plain sums. No name, no number of the phone, no drawing |
| Permissions | No camera, microphone, place, contacts or advertising number |
| Ads | Child treatment, rated G, not chosen by behaviour. Google still receives the internet address and technical details ([Google's own list](https://developers.google.com/admob/android/privacy/play-data-disclosure)) |

## Repaired in this phase

1. The privacy page didn't say that pictures, stars and badges are saved with an account, nor what Google gets from an ad. It does now, and there is a Tamil one.
2. The maze was one large nameless button for a screen reader. Now the four arrows speak for it.
3. The app now refuses connections without encryption by its own setting too.
4. A package had added permissions for fingerprint and face, which the app never uses. They are taken out.
5. A picture that was closed and opened again within a moment, on a slow phone, could open without its last marks. Now it waits for them.

## Known and accepted

- Anybody can send wrong sums to the counts, because they come without an account. Each address is limited, one message counts for little, and the sums only order the row "popular".

## Only people can check

- A phone with 3 GB memory: opens in under 3 seconds, colouring for 30 minutes without slowing down.
- TalkBack by somebody who uses it, and the Tamil words by somebody who speaks Tamil every day.
- The law in India (DPDP) and, before the US, COPPA (D7).
