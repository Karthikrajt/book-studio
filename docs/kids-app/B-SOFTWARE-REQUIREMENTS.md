# B. Software requirements

State: **proposed**. "Must" is needed for the first release, "should" may slip, "later" is not in it. The phase is the one in [H](H-IMPLEMENTATION-ROADMAP.md).

## Accounts

| Id | Requirement | Level | Phase | Accepted when |
| --- | --- | --- | --- | --- |
| AUTH-1 | A grown-up can sign in with Google; nobody has to (owner's decision D1) | Must | 2 | A test account signs in on a real phone; the server rejects a statement with a wrong signature, audience, time or nonce |
| AUTH-2 | The server alone decides who someone is; an email address sent by the app counts for nothing | Must | 2 | A request with another person's email opens nothing |
| AUTH-3 | `AccountRule` on the server can switch sign-in to `Off` or `Required` later | Must | 2 | Each of the three values behaves as [C](C-TECHNICAL-ARCHITECTURE.md#5-gmail-sign-in) says, without a new app |
| AUTH-4 | A grown-up check stands before sign-in: a neutral question for the year of birth, with nothing filled in and no hint | Must | 2 | Under 18: no sign-in is offered and the year isn't saved |
| AUTH-5 | Access lasts 15 minutes, is renewed by itself, and a used renewal key never works twice | Must | 2 | Using an old key ends that whole session |
| AUTH-6 | Keys are kept in the phone's protected storage | Must | 2 | They aren't in logs, backups or plain files |
| AUTH-7 | Sign out, and sign out everywhere | Must | 2 | The other phone is signed out at its next request |
| AUTH-8 | Delete the account in the app and on a web page | Must | 2 | All the account's rows and files of the app are gone; backups forget them within 30 days |
| AUTH-9 | Several phones on one account | Must | 2 | Two phones show the same progress after syncing |
| AUTH-10 | Signing in adds this phone's work to the account; it never replaces it | Must | 8 | Work from both places is there |

## Content

| Id | Requirement | Level | Phase | Accepted when |
| --- | --- | --- | --- | --- |
| CON-1 | Only releases the owner approved and published are served | Must | 3 | A test asks for a draft, a withdrawn and a made-up release: all answer 404 |
| CON-2 | A release never changes | Must | 3 | The database refuses a change to a published release |
| CON-3 | An update is a new release; the phone keeps the old one until the new one has fully arrived | Must | 3 | Cutting the network halfway leaves a readable book |
| CON-4 | Unpublishing hides a book within 5 minutes; a downloaded copy goes at the next contact | Must | 3 | Seen on two phones |
| CON-5 | Lists can be filtered by kind, category, age and language, searched, and come in pages | Must | 3 | 500 test books: the first page in under 300 ms on the server |
| CON-6 | A book that leaves Gate 3 (rejected, retired) leaves the app and raises an alert | Must | 3 | As `BookSync` does for the shop |

## Story books

| Id | Requirement | Level | Phase | Accepted when |
| --- | --- | --- | --- | --- |
| STO-1 | Library with featured, popular, new, carry on, history and favourites | Must | 4 | Each row has its rule written down; an empty row isn't shown |
| STO-2 | Turn pages by swipe and by button, with a page-turn movement that the phone's "less movement" setting calms | Must | 4 | 60 pictures a second on the test phone |
| STO-3 | All seven page layouts of the brief | Must | 4 | One sample book holds all of them |
| STO-4 | Text size in four steps, never cut off | Must | 4 | The longest Tamil page fits at the largest size, scrolling if needed |
| STO-5 | Switch language inside the book and stay on the page | Should | 4 | English to Tamil and back |
| STO-6 | Tappable spots: speak, sound, movement, found a hidden thing, go to a page | Must | 4 | Set in the studio, working on the phone without an update |
| STO-7 | Progress: page, furthest page, finished, when | Must | 4 | Kept after the app is killed |

## Listening

| Id | Requirement | Level | Phase | Accepted when |
| --- | --- | --- | --- | --- |
| AUD-1 | Play, pause, again, page back and on, speed 0.75 to 1.25 | Must | 5 | Works from the lock screen too |
| AUD-2 | The page shown is always the page heard | Must | 5 | Also after a jump |
| AUD-3 | Words light up by sentence where timing is known | Should | 5 | Within 0.2 seconds |
| AUD-4 | Sleep timer: 10, 20, 30 minutes or the end of the story, fading out | Must | 5 | With the screen off |
| AUD-5 | Music and voice have their own volume | Must | 5 | Kept for next time |
| AUD-6 | Choose the voice and language when there are several | Must | 5 | Only published ones are offered |
| AUD-7 | AI voices are made by the server, inside the spending guards, and heard by the owner before anyone else | Must | 5 | No path publishes a narration without an approval |
| AUD-8 | A narration whose words have changed is held back | Must | 5 | Editing one page marks that page's clip as old |

## Colouring

| Id | Requirement | Level | Phase | Accepted when |
| --- | --- | --- | --- | --- |
| COL-1 | Fill, brush, pencil, marker, rubber, 14 ready colours and any other, 5 sizes | Must | 6 | Each has its own test |
| COL-2 | Fill answers in under 50 ms and never leaks through a line | Must | 6 | On the test phone, on the busiest drawing |
| COL-3 | The line drawing stays on top and can't be changed | Must | 6 | Its file has the same fingerprint before and after |
| COL-4 | At least 50 steps back and forward | Must | 6 | Memory stays under the limit in PER-2 |
| COL-5 | Zoom 1 to 8 times; two fingers move, one finger draws | Must | 6 | No stray marks when a second finger lands |
| COL-6 | Saved on the phone within 2 seconds of the last stroke | Must | 6 | Killed mid-work, it opens with everything but the last 2 seconds |
| COL-7 | Save a picture to the phone's gallery, after the grown-up check | Must | 6 | 1400 × 1900 PNG |
| COL-8 | "Start again" asks first and can be undone | Must | 6 | |

## Activities

| Id | Requirement | Level | Phase | Accepted when |
| --- | --- | --- | --- | --- |
| ACT-1 | One engine for loading, rules, checking, stars, finishing and sounds | Must | 7 | A new kind adds one rule set, one view and one settings form |
| ACT-2 | The 14 kinds of the brief | Must | 7 | See the table in [C](C-TECHNICAL-ARCHITECTURE.md#10-playing-a-game) |
| ACT-3 | Set up in the studio, tried there before publishing | Must | 7 | Broken settings can't be published |
| ACT-4 | No losing: a wrong answer gets a hint, never a "fail" | Must | 7 | |
| ACT-5 | An unknown kind is hidden by older apps, not a crash | Must | 7 | Tested with a made-up kind |

## My creative world

| Id | Requirement | Level | Phase | Accepted when |
| --- | --- | --- | --- | --- |
| WOR-1 | Gallery: carry on, rename from a list of words, favourite, delete (30 days in the bin), save as a picture | Must | 8 | |
| WOR-2 | Free drawing with backgrounds, stickers, stamps and templates | Must | 8 | Same canvas as colouring |
| WOR-3 | Badges and stars for reading, colouring, playing and making | Must | 8 | Earned offline, never lost, never twice |
| WOR-4 | Artwork syncs for signed-in accounts; a newer or finished picture is never replaced by an older or unfinished one | Must | 8 | The conflict tests in [I](I-TESTING-AND-RELEASE.md) pass |

## Offline

| Id | Requirement | Level | Phase | Accepted when |
| --- | --- | --- | --- | --- |
| OFF-1 | Download a book with its voice, drawings and games | Must | 9 | Everything in it works in flight mode |
| OFF-2 | A broken download carries on | Must | 9 | Also after a restart |
| OFF-3 | Every file is checked against its fingerprint | Must | 9 | A damaged file is fetched again |
| OFF-4 | A storage limit the grown-up can change (1 GB at first); oldest unused goes first, artwork never | Must | 9 | |
| OFF-5 | Changes wait in a list and are sent once, in order | Must | 9 | Sending twice changes nothing |

## Ads

| Id | Requirement | Level | Phase | Accepted when |
| --- | --- | --- | --- | --- |
| ADS-1 | Only for-children, not personal, rating G | Must | 10 | Seen in the ad request; the advertising id isn't sent |
| ADS-2 | Only in the places listed in [F](F-UI-UX-SPECIFICATION.md#ads) | Must | 10 | A test opens every other screen and finds none |
| ADS-3 | The studio can switch all ads off | Must | 10 | Gone at the next start, at most an hour |
| ADS-4 | No ad, no gap, no wait | Must | 10 | Flight mode and blocked ads look finished |

## Studio

| Id | Requirement | Level | Phase | Accepted when |
| --- | --- | --- | --- | --- |
| ADM-1 | A "Kids app" part in Book Studio with books, sounds, activities and settings | Must | 3 | Same sign-in as the studio; customers can't reach it |
| ADM-2 | Draft, review, approved, published, withdrawn, with who and when | Must | 3 | |
| ADM-3 | A phone-sized preview that reads the same release the app reads | Must | 3 | |
| ADM-4 | Works at 390 px wide | Must | 3 | |

## Qualities

| Id | Requirement | Accepted when |
| --- | --- | --- |
| PER-1 | Opens in under 3 seconds on the test phone (3 GB memory) | Measured cold, ten times |
| PER-2 | Colouring stays under 250 MB of memory for 30 minutes | No steady growth |
| PER-3 | First install under 60 MB | The size the store shows |
| SEC-1 | HTTPS only, no secret in the app | The built app is searched for keys |
| SEC-2 | Uploads are checked for real type and size, and never run or shown as a web page | Harmful samples are refused |
| PRI-1 | Without an account the app sends us no name, id or anything a child made | Traffic is recorded and read |
| PRI-2 | The app asks for no location, camera, microphone or contacts | The permissions list |
| ACC-1 | Everything that matters is at least 56 px to touch, text contrast at least 4.5 to 1, works with TalkBack | Checked on every screen |
| LAN-1 | The app's own words in English and Tamil | No words written inside the code |
| REL-1 | The server can be down and downloaded things still work | Tested with the server off |
| COM-1 | Nothing in Book Studio or the shop changes its behaviour | All their tests pass unchanged |
