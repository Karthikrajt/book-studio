# Project notes: decisions so far

These are the decisions from the planning chat, for anyone (or any Claude Code session) picking up the work. `CLAUDE.md` holds the rules; this file holds the reasons and the plan.

## Links

- Full project plan (doc): https://claude.ai/artifact/6kqKauF4xBEcJh8xxWM2Js
- UI design, 13 phone screens and 5 web screens: https://claude.ai/artifact/1reEEnyxh9kcJRUgTqM5hD

## Decisions

| Topic | Decision | Why |
| --- | --- | --- |
| Goal | 1–2 books a day across all stores, every one approved by the owner | Volume through several stores, not just KDP |
| First books | Colouring books (KDP paperback + Etsy printable PDF), then picture stories | Easiest to make and check |
| KDP limit | 2 new titles per format per week (since 21 Sep 2026) | Amazon's cap; the scheduler must respect it |
| Other stores | Etsy, Google Play Books, Draft2Digital (Apple, Kobo), Gumroad | Reach 1–2 releases a day |
| AI rules | Disclose AI use everywhere; owner edits every book | Draft2Digital and Kobo reject fully AI books |
| Budget | ₹15,000 a month in total; plan spends about ₹11,450 | Owner's limit |
| AI spend limit | ₹9,500 a month; ₹150 per colouring book, ₹300 per story book | Stay inside the budget |
| AI models | Paid APIs (no GPU available): cheap image model for line art, better model for covers and story art, cheap text model | Owner has no laptop or GPU |
| Hosting | One Square Brothers VPS, Lite-IN plan (2 vCPU, 4 GB RAM, 50 GB, India, Ubuntu 24.04), running web, worker and database | Cheaper than Hostinger's VPS; shared hosting can't run long jobs |
| Address | `dhiruvs.in` (bought 2026-12-28; steps in `docs/DEPLOY.md`): the gift shop is at `https://dhiruvs.in` and Book Studio at `https://dhiruvs.in/studio`. `https://<server IP>` keeps working, with a Let's Encrypt IP-address certificate (6-day, renewed automatically) | The shop needs a real name before it takes orders. The IP address stays so that deploy checks, Etsy's return address and installed apps don't break |
| Building | Claude Code from the phone; one small task per pull request | Owner works from a phone |
| KDP upload | App builds a copy-ready "upload pack"; owner pastes it into KDP and presses Publish | KDP has no upload API |

## Phase 1 tasks (one Claude Code session each)

1. [x] Solution skeleton, status rules, CI (branch `task-1-skeleton`)
2. [x] VPS setup script and deploy pipeline; test page live at the server's IP with HTTPS
3. [x] Login with 2-factor; only the owner can sign in
4. [x] Data model and migrations (books, versions, pages, assets, approvals, jobs, costs)
5. [x] Job queue, cost tracking and the monthly spend guard
6. [x] AI interfaces with real and fake clients
7. [x] Idea Studio and the Gate 1 screen
8. [x] Colouring generator: page list, line art, clean-up
9. [x] Quality checks for colouring pages
10. [x] Print PDF (8.5 × 11 in, blank backs) and cover
11. [x] Gate 2 review: page flip, redo with a note, lock page
12. [x] Listing builder and the Gate 3 screen
13. [x] KDP listing pack and Etsy draft listing
14. [x] Nightly backup

## Notes from task 1

- NuGet was blocked in the environment that built task 1, so the web project and the xUnit tests were first built by GitHub Actions. Check the CI result on the pull request.
- The Worker uses the ASP.NET Core shared framework for hosting, so it needs no extra package.

## Notes from task 2

- The VPS must run Ubuntu 24.04 or newer: its own packages have the .NET 10 runtime (`aspnetcore-runtime-10.0`), so security updates come through `unattended-upgrades`. Releases are framework-dependent, not self-contained.
- `deploy/setup-vps.sh` sets up the server once; `docs/DEPLOY.md` has the phone steps (script, three GitHub secrets).
- Without `--domain`, the site uses the server's IP with a 6-day Let's Encrypt IP certificate. Ubuntu's certbot is too old for that, so certbot 5.4+ is installed from PyPI in `/opt/certbot` and renewed by `/etc/cron.d/certbot-renew` twice a day.
- GitHub Actions signs in as a `deploy` user that may only run `/usr/local/bin/bookstudio-deploy`. The apps run as `bookstudio` and can't change their own code.
- A failed health check after a deploy rolls back to the previous release automatically.
- PostgreSQL is installed and an empty `bookstudio` database is created; its connection string is in `/etc/bookstudio/bookstudio.env` as `ConnectionStrings__Default`. Task 4 adds migrations; they will need a step in the deploy.
- Data-protection keys are kept in `/var/bookstudio/keys`, so the task 3 sign-in survives deploys.
- `/version` shows the running commit.
- The GitHub repository is public. That's fine as long as no secret is ever committed.

## Notes from tasks 3-14 (one pull request, built while the owner was away)

- Sign-in: Identity on PostgreSQL. The first account needs a one-time code from `/var/bookstudio/setup-code.txt`; every page needs password + authenticator code. Up to 2 people (`Auth__MaxUsers`).
- The web app applies database migrations when it starts, so the deploy script didn't need to change.
- AI is behind `ITextModel`, `IImageModel`, `IVisionModel`. Fake models are the default until keys are set (see `docs/AI-AND-STORES.md`). All paid calls go through `AiGateway`, which checks the spending guards and writes a `Cost` row first.
- Jobs: Hangfire in PostgreSQL (schema `hangfire`). The worker runs them; the web app only queues them. Dashboard at `/jobs` (owner only).
- Generation starts as soon as Gate 1 is approved, not at a fixed night time. With 2 jobs at a time this is fine for 1-2 books a day.
- Images: line art is cleaned to pure black and white at 300 DPI in plain C# (`GreyBitmap`), with StbImageSharp to read files. ImageSharp was dropped because its current versions need a paid licence key to build.
- PDFs: QuestPDF (Community licence). Interior 8.5 x 11 in with blank backs, full cover with spine, printable PDF for Etsy.
- Shared settings (store caps, spending defaults, AI model names) are in `src/bookstudio.json`; environment variables override them.
- Tests that touch the database need PostgreSQL (`TEST_DATABASE`); CI starts one.
- Story books (picture stories, collections) are not built yet; the New idea screen only offers colouring books.

## Notes from the redesign (December 2026)

- The owner asked for a complete redesign of both the app and the books, the company logo on every cover, and a way to edit each page on its own.
- App: new "storybook" look (see CLAUDE.md, UI design). Books are shown by their covers; Gate 2 is a grid of the cover and all pages, and each one opens its own editor.
- Page editor (Gate 2 only): change what the page shows and type a prompt, then "Redraw this page now" or add it to the redraw list. The usual guards apply: at most 3 redraws a page, a spending check before every paid call, and a children's-content check on the new description and prompt. The owner can also upload their own drawing (no AI cost); it is cleaned and checked like AI drawings.
- Cover editor (Gate 2 only): title, subtitle, back text, one of six cover colours (all keep white text at 4.5:1 or better) and which page is on the front.
- Every content change makes a new version and logs a `HumanEdit`. Lock and "redraw list" marks stay on the current version because they don't change its contents.
- Logo: uploaded in Settings (PNG or JPEG, up to 5 MB, at least 200 px), stored in the file store under `branding/`. Books waiting at Gate 2 are laid out again at once; books past Gate 2 keep the files that were approved.
- Book layout: colourful cover with the logo and an age badge, three sample pages on the back, a colour-test page, framed drawings with page numbers, and a certificate at the end. That adds 2 front pages, so the page-count rule in `PrintSpec` changed.
- Pages can't be edited after Gate 2 is approved: that would need a new path back through Gate 2, which the status rules don't have yet.

## Notes from "everything in Settings" (December 2026)

- The owner asked for all book prompts and details to be editable in Settings.
- Settings now has: the logo, **book defaults** (pen name, age range, drawings per book, all four starting prices, back-cover text with {count}/{theme}/{ageRange}, the page editor's quick prompts), **AI disclosure** (the three answers, tools, statement, Etsy download note), **words printed in every book**, and **AI prompts** with friendly names, their fill-ins, and earlier versions to bring back.
- They are saved as one JSON value (`Books:Defaults`) in the Settings table. Before the first save they come from `bookstudio.json` ("Books" section) and the built-in wording; "Reset to starting values" goes back to that.
- The note added when a page fails the automatic checks is now a versioned prompt (`colouring.auto-redraw`), so it is edited with the other prompts. It is added to existing databases when the app starts.
- Still in configuration, not Settings: store caps (hard rule 3), the content-safety word lists, AI model names and prices, and secrets.

## Notes from the sample-book style and AI settings (December 2026)

- The owner shared a sample colouring book for layout only. It uses a franchise's characters, so nothing
  from it is copied: only the structure (page headings, a fact box, a cover banner, a round age badge).
- Each page has a `Name` (printed as "Colour the {name}!") and a `Fact` ("Did you know?" box), both written
  with the page list and editable at Gate 2. The safety check covers subject, name and fact together.
- The page list now invents one original main character (`BookVersion.Hero`); the line-art prompt gets it
  as `{character}` so pages match. A full-colour cover picture (`colouring.cover-art`, checked by
  `colouring.cover-check`) is made once after Gate 1; page 0 on the cover picker means that picture.
- Settings → Page style switches headings, facts, the colour cover and blank backs. Without blank backs a
  book has 3 + n + 1 pages (rounded up to even, at least 24).
- Built-in prompts list older wordings under `replaces`: an install whose active prompt is still an old
  built-in wording gets the new one as its next version at start-up. Prompts the owner edited are kept.
- Settings → AI service: provider, models, prices and the key, admin (first account) only. Saved as JSON
  under `Ai:Service`, the key encrypted with data protection (purpose `BookStudio.AiApiKey.v1`). Web and
  worker share the key ring in `/var/bookstudio/keys`; `AiServiceRefresher` reloads it every 30 seconds.
- Not done yet: a coloured "reference" page before each drawing, as in the sample. It needs an image-edit
  call (colour this exact drawing), which depends on the provider; it would also double the drawing cost.

## 27 December 2026: safety, redraws and story picture sharpness

- A failed picture check ("Vision check") can be accepted only when the AI named its faults and none is `safety`.
  An older check that named no faults may have found something unsafe, so it can't be accepted either; a check the AI
  didn't answer can. Gate 2 approval (and a collection story's picture approval) refuses while any page has a failed
  safety finding (`Page.BlocksApproval`, `BookVersion.UnsafeReason`): redraw the page or upload a picture.
- Character reference pictures: the check names its faults (`PictureIssues.ForCharacterSheet`, kept in
  `Asset.CheckIssues`); "Accept anyway" is refused when the fault may be about safety.
- Automatic redraws after a failed check are counted in `Page.AutoRedoCount` (at most `Page.MaxAutoRedos`, 1 per
  page), not in the owner's `RedoCount`. With the redo limit set to 0 there are no automatic redraws either.
  Pages made before this change still show their earlier automatic redraws in `RedoCount`.
- Settings → Book defaults → "Finer pictures in story books and comics" (`FinerStoryPictures`, on by default): new
  story books and comics start with the finer drawing model at 2048 px (about 240 DPI in print). The owner can still
  switch it off for one book at Gate 1. About ₹100 more for a 16-page picture story.

## 31 December 2026: pictures the drawing service refuses

- OpenAI's safety filter can answer 400 "rejected by the safety system" for a harmless picture. That is about the words of
  the picture, not the key or the settings (`AiServiceException.SafetyRefused`, `PictureRefusal`).
- The app never sends a refused request again by itself, also not at the normal price after a half-price order. The page is
  marked (`PageCheck.Refused`), the other pages are drawn, and the book then stops. After 3 refused pages it stops at once.
- The stopped book shows what each refused page was to show. The owner changes the words (free, a new version and a
  `HumanEdit`, checked for children's safety) and the book goes on, or tries the same words once more.
- A refused redraw keeps the earlier picture and isn't counted. A refused cover leaves page 1 on the cover until Gate 2.
- A refused story chart, sticker sheet or Gate 1 sample still stops the book, with a note that says it is about the words.

## 1 January 2027: design skills for Claude

- The owner asked for five design skills: Frontend Design (here since PR 101), UI UX Pro Max, Taste Skill, Impeccable and
  Unslop. They are in `.claude/skills/`, each with a `SOURCE.md` that says where it came from and what was left out.
- They only guide Claude. `CLAUDE.md` and `docs/DESIGN-SYSTEM.md` win over them, so the colours, fonts and logo stay.
- Impeccable came without its program, which is downloaded ready-built and contacts its maker's website. Taste Skill came as
  its small package, without 120 MB of photos and a script that ran each time Claude stopped.

## 2 January 2027: the story safety check and old tales

- A page of Cinderella was held by the children's safety check. The prompt `check.text-safety` called anything "unkind that
  is not put right" unsafe, which a tale with an unkind stepmother can hardly pass. The prompt now names what holds a story
  (hard rule 5, cruelty, danger to copy), and lists mild moments of old tales as notes (`StoryReview.SafetyNotes`).
- Notes give "passed with warnings": the owner reads them and decides. A failed safety check still can't be approved.
- A Tamil comic about Ganesha was held next, only because his parents and brother were in it: `library.allowed` named Ganesha
  alone. It now allows the other figures of the same tale; a character that somebody owns still holds the story.
- In that comic many bubbles had a Tamil name in front of the words that didn't fit the app's own speaker. The prompts now ask
  for the words only, `ComicRules.WithoutLabels` cleans a new script, and an improved line with a new label is refused.
- A page that the check named shows the reason where the owner changes the picture description.

## 2 January 2027: the printable PDF looks like the owner's tiger sample

- The owner sent the app's printable of the tiger book and a better one made by hand. Every printable now follows the better one (`specs/086-printable-look`).
- Its pages use black only and Nunito, so customers need no colour ink. The KDP paperback keeps Fredoka and its colours.

## 2 January 2027: Tamil comics come out right

- The owner's first Tamil comic had broken letters, words outside their bubbles, bubbles over faces and two pictures in one
  panel. The comic words are no longer SVG text, which doesn't join Tamil letters with their vowel signs: `ComicSheet` holds
  the drawing and the words apart, and the PDF sets the words itself.
- `LetterWidths` has the real letter widths of the two lettering fonts (made with HarfBuzz from the font files). Change it
  when a font changes; a test compares it with a drawn line.
- `BusyAreas` finds open sky by colour, without AI, and `BubblePlacer` puts bubbles there. A place chosen by the owner wins.
- `PanelCutter` notices a white band inside a panel (the service drew one scene twice), keeps the bigger picture, and the
  check "Panels found" fails, so that the page or the panel is drawn again.
- In a Tamil book the headings left as they were in Settings are printed in Tamil (`StoryTexts.For`). Comics on home paper
  fill the sheet up to the printer's margin.
- "Lay out the files again" at Gate 2 applies all this to a finished comic for free.

## 2 January 2027: old books get the newest look

- The owner wanted earlier books brought up to the new covers and pages without paying for the whole book again (`specs/088-update-books`).
- An approved book goes back to Gate 2 instead of changing its files quietly, because what was approved must be what is sold.
- Stores are not changed by the app: the owner uploads the new files to KDP, Etsy or Gumroad. That could be automated for Etsy and Gumroad later.
