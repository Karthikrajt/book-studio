# Running the kids' app

For the owner. Nothing here happens by itself: only you can put the app into the store.

## Before the first upload

Do these in this order. The app can be tried out on your own phone without any of them, except signing in.

1. **Say yes to the name and the id** (D4): "Book Studio Kids" and `in.dhiruvs.kids`. The id can never change after the first upload.
2. **Open a [Play developer account](https://play.google.com/console/signup).** Google asks for a fee once and for proof of who you are.
3. **Make the upload key**, once, on a computer with Java:

   ```
   keytool -genkeypair -storetype PKCS12 -keystore upload.p12 -alias upload -keyalg RSA -keysize 4096 -validity 10000
   ```

   Keep `upload.p12` and its password in a safe place outside this project, and never send them in a chat. If the key is lost, Google can change it, but that takes days.
4. **Give it to GitHub** (repository, Settings, Secrets and variables, Actions, Secrets):
   - `KIDS_UPLOAD_KEY`: what `base64 -w0 upload.p12` prints
   - `KIDS_UPLOAD_PASSWORD`: the password
5. **Build the app**: GitHub, Actions, "Kids app for the Play Store", Run workflow. Leave "test ads" on. The file is under "Artifacts" when it is done.
6. **Upload it to the internal test** in the Play Console and let Google keep the signing key.
7. **Gmail sign-in**: in Google Cloud, in the project of the shop, make an OAuth client of the kind Android with the id `in.dhiruvs.kids` and the SHA-1 fingerprint that the Play Console shows under App integrity. Without it everything works but signing in.
8. **Fill in the store's forms** from [store-forms.md](../../specs/081-kids-check/store-forms.md) and the texts from [store-page.md](store-page.md), after the lawyer's look (D7).

## Testers

A new personal account needs a closed test with [at least 12 people who stay in it for 14 days without a break](https://support.google.com/googleplay/android-developer/answer/14151465?hl=en-IN) before Google allows the real release. Ask a few more than 12. Each needs a Gmail address and an Android phone.

## The nine journeys to try by hand

| | |
| --- | --- |
| 1 | Install, open, read a story to its end |
| 2 | Hear a recorded story with the screen off; take a call in between |
| 3 | Colour a page, close the app, go on |
| 4 | Draw something new with stickers, name it, find it in the gallery |
| 5 | Play one game of each kind |
| 6 | Keep a book, turn on flight mode, read and colour it |
| 7 | Sign in, draw, sign in on a second phone and find the picture |
| 8 | Delete the account; the picture on this phone stays |
| 9 | Install the next version over this one; everything is still there |

## Real ads

1. Open an [AdMob](https://admob.google.com) account and add the app. Make two banners: Stories and Colouring.
2. In AdMob, in the app's settings, block sensitive categories too.
3. GitHub, Secrets and variables, Actions, **Variables** (these numbers are public): `ADMOB_APP_ID` (with `~`), `AD_STORIES` and `AD_COLOURING` (with `/`).
4. Studio, Books, Kids app, App settings: write the publisher number (`pub-...`) and save. Open `https://dhiruvs.in/app-ads.txt` and look whether it is there.
5. Build with "test ads" off. Turn ads on in Studio. Never tap your own ads: Google closes accounts for that.

## Releasing

India first, to 10% of people, then 50%, then all, each after two quiet days. Look at "Android vitals" in the Play Console every day in the first two weeks.

Each new version: a higher number in `mobile/pubspec.yaml` and `mobile/lib/shared/version.dart` (a test compares them). The number that the store counts goes up by itself.

## When something is wrong

| What | Do |
| --- | --- |
| A book | Studio, Books, Kids app, the book, "Take out of the app". It is gone from the lists in five minutes and from phones within a day |
| Ads or sign-in | Switch them off in App settings. Phones follow within an hour |
| The server | GitHub opens the issue "Book Studio is down" when the kids' app gets no answer for three minutes. What is on the phones still works |
| The app | Stop the rollout in the Play Console, then send the version before with a higher number |
| An old app that must go | App settings, "Oldest app that may be used" |
| A lost picture | The server has a weekly copy of all pictures ([BACKUP.md](../BACKUP.md)) |
