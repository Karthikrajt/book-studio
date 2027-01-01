# Where the kids' app stands (2 January 2027)

For whoever goes on with it. The owner said on 1 January 2027: "Do all the phase. do not wait for me" (K3 to K12), and on 2 January that the work goes on from another account.

| Phase | State |
| --- | --- |
| K2 to K4: base, books, story books | In `main` |
| K5 listening, K6 colouring, K7 games | Built, in pull request 154, **not merged** |
| K8 to K12 | Not started |

## Before pull request 154 is merged

- Its checks must be green. The check `phone` (the app on a pretend Android phone, job in `.github/workflows/mobile.yml`) has never passed: the emulator didn't start within 5 minutes. The commit "the pretend phone of the tests starts where it is looked for" tries to fix that. Nobody has seen it work yet.
- K6 and K7 were tested on a computer only: the app's tests (108) and the new server tests. The whole .NET suite passed on K5, and has yet to run on K6 and K7.

## Next: K8, my creative world

Ideas that were thought through but not built:

- **Free drawing** uses the same canvas. A fill there should colour the paper below the strokes, not wipe them as `Painting._paint` does now. Stickers can be one more kind of `Step`.
- **Badges** can be counted on the phone from finished books, pictures and games, and kept once earned. The server only joins the lists of two phones in `/sync`.
- **Pictures of an account**: table `artworks` on the phone already has `version` and `sent`. The server takes a picture only when it is based on the newest version; otherwise both are kept.

## Only the owner can do

- Choose the service for AI voices (D5) and open the accounts for ads and the Play Store.
- A lasting signing key and an Android client in Google Cloud, without which Gmail sign-in doesn't work on a real phone.
- A lawyer's look at the privacy text (D7), and a check of the Tamil words.
- Try colouring on a cheap phone (K6-01).

Books that are in the app already need "Prepare a new copy" before they can be coloured.
