# Turning on real AI and Etsy

Until keys are added the app uses **stand-in AI**: it draws simple placeholder line art, writes placeholder
text, costs nothing and makes no network calls. Every screen and step works, so you can try the whole flow.

## AI: the easy way, in Settings

Sign in with the owner's account (the first one made), open **Settings → AI service**, choose
"OpenAI, or a service with the same API", paste the API key, check the model names and prices, and save.

- The key is stored **encrypted** in the database with ASP.NET Core data protection. The encryption keys
  live in `/var/bookstudio/keys` (only the `bookstudio` user can read them), so a database copy or a
  backup alone can't reveal the API key. Back up that folder too if you want restored backups to keep the key.
- The screen never shows the key again, only its last 4 characters.
- Only the first account can change it. The other account sees what is in use.
- The web app uses it at once; the night jobs pick it up within 30 seconds. No restart needed.
- If the server's encryption keys are lost, Settings says so and asks for the key again.

### Google AI Studio (Nano Banana) as a second drawing service

Optional. On the same screen, paste a key from [aistudio.google.com](https://aistudio.google.com/apikey) (billing must be on: Google has no
free pictures for apps) under "Google AI Studio (Nano Banana)", save, and press **Test the AI service**: it then also draws one picture with
Google (about ₹3.50).

- The key is kept like the other one: encrypted, never shown again, and only the first account can change it.
- **New book** and Gate 1 then ask who draws the pictures, with both prices. The choice ends when the idea is approved, and one service draws
  the whole book. If a sample page is already there, changing the choice draws it again.
- "Use Google for new books" makes Google the start for every new book, also those from the income planner.
- OpenAI still writes and checks everything, and draws the characters' reference pictures. Half-price pictures are only for OpenAI's books.
- When Google refuses or its key is missing, the book stops and says why. It never goes to OpenAI by itself.
- The real cost is worked out from the token counts Google sends back, with the prices under "Google's model and prices".
- Story books are clearly cheaper with Google; colouring books are not, because their pages need Google's larger size to print sharp.
- Only the studio may call Google. Its terms don't allow apps aimed at children, so the children's app must never do so.
- On the server it also works as `Ai__Google__ApiKey` in the env file below.

## The server env file (still works)

Before anything is saved in Settings, the values below are used. Settings overrides them once saved, and
"Use the server file instead" goes back to them. Keys go in `/etc/bookstudio/bookstudio.env` on the VPS
(never in the repository), then:

```bash
sudo systemctl restart bookstudio-web bookstudio-worker
```

## AI (OpenAI, or any service with the same API)

```bash
Ai__Provider=OpenAi
Ai__OpenAi__ApiKey=sk-...
# Optional: other models or another OpenAI-compatible service
# Ai__OpenAi__BaseUrl=https://api.openai.com/v1/
# Ai__OpenAi__TextModel=gpt-6.1-terra
# Ai__OpenAi__VisionModel=gpt-6.1-terra
# Ai__OpenAi__ImageModel=gpt-image-2.6-flare
# Prices used for the spending guards (US dollars), check the provider's price page:
# Ai__OpenAi__TextInputUsdPerMillion=1.00
# Ai__OpenAi__TextOutputUsdPerMillion=5.00
# Ai__OpenAi__ImageMediumUsd=0.05
# Ai__OpenAi__ImageReferenceUsd=0.009   # each character reference picture sent with a drawing
# Ai__UsdToInr=90
```

Settings → AI service shows which provider is in use and whether the key is set (never the key itself).
If a different provider is chosen (for example Claude for text), it is one new class behind `ITextModel`.

Short-lived errors (the service is busy, a server error, a time-out or a lost connection) are tried again up to 3
times, waiting 2, 8 and 30 seconds (or as long as the service asks, at most 60 seconds). Failed calls aren't charged.
Refusals that need a fix (a wrong key or model, a used-up quota, a blocked prompt) stop the book at once with the
provider's reason. Change the numbers on the server with `Ai__OpenAi__Retries`, `Ai__OpenAi__RetryDelaysSeconds__0`
(and `__1`, `__2`) and `Ai__OpenAi__MaxRetryWaitSeconds`.

Before every paid call the app reserves its estimated cost (a cost row marked "(reserved)"), checking the limits and
reserving in one locked step, so two jobs running at once can't both slip under a limit. When the call ends the row
holds the actual cost; a failed call removes it. A row still marked "(reserved)" means the app stopped during that
call: its estimate is kept, because the provider may have charged it.

Spending guards work the same with real AI: the monthly limit (₹9,500) and per-book limits (₹150 colouring,
₹300 for story books and colouring books with a coloured example) are checked before every paid call, and can be changed in Settings. Also set a hard monthly limit
in the provider's own billing page (the plan says ₹10,000).

Picture story books (Phase 14) cost more per page than colouring books, because each page is a colour picture sent
with the hero references and the story picture chart. Rough estimate at medium quality: about ₹7 per story page,
so about ₹168 for a 16-page book with its chart and cover (likely nearer ₹133). That stays under the ₹300 story
limit. Changing words or moving them is free: the app sets the words, not the AI.

Story collections (Phase 15) are made one story at a time, so a book that is stopped only costs what was made so far.

An edition of a finished story book in another language (Book detail, after Gate 2) reuses every picture: it costs
one translation call for a picture story (about ₹1–2), or one for the titles plus one per story for a collection,
and a new cover picture (about ₹6) only when the cover has its words painted in.
Each story is about ₹2 of words plus 2 pictures at about ₹7 each; a 10-story book is about ₹225 at Gate 1 (likely
nearer ₹182 with no redraws). Nothing is spent while a story waits for the owner.

Since Phase 23 every story is also planned before it is written, and checked before you read it: an AI safety check,
a review in eight parts, and at most one automatic improvement of weak pages. Estimates from the listed prices, with
Dishu and Ruva's pictures sent along:

| Book | Before Phase 23 | Now |
| --- | --- | --- |
| Picture story, 16 pages | ₹170 | ₹182 |
| Comic, 16 pages | ₹170 | ₹182 |
| Collection, 10 stories | ₹246 | ₹321 |

A collection of about 10 stories or more is now estimated above the ₹300 story limit. The estimate counts 30% redraws
and long answers, so the real cost is likely lower, but such a book may stop and wait for your OK. "Check this story"
costs about ₹3, and "Improve these words" about ₹3 a page, at most 3 times a page. Free: the app's own story checks,
comparing words, bringing earlier words back and editing by hand. The checks use the same text model as the writing.

### Sky Kite Squad

The anime-style team for comics and colouring books. The children's names and looks are in Settings → Characters; the prompts are
`squad.style`, `squad.page-plan` and `squad.story-rules`. A comic page can carry up to six of their pictures, which adds to its cost.

### Anime style for old tales

The tick **Anime style** in New book, for a colouring book, colouring with example or comic with characters or a story from the libraries. The style is
the prompt `anime.style`. Dishu and Ruva are not in these books. It adds no AI cost.

### Character library

Picture story books and comics can star up to four characters of old tales, chosen under Ideas → Character library. Only
characters marked ready to use can be chosen. The writer, the pictures and the checks are told who they are with the prompts
`library.story-rules` and `library.allowed`; the other figures of the same tale, such as Ganesha's parents, are allowed too. A colouring (also with example) or how to draw book can have up to 30 (choose them with the plus button in the
library): the app shares the pages between them, and the prompts `library.draw-plan` and `library.colouring-plan` ask the AI only for the poses and words. When a drawing book's idea names a well-known character that is not in the book, Gate 1 offers to put it in. A drawing that copies a film's or studio's design still fails the picture check.
The characters are in `data/character-library`, where the README says how to correct one.

### Story library

Ideas → Stories has 1,446 old and true stories. A book made from one sends the writer our own short summary, the names it may keep and the care
note, with the prompt `library.tale` (`library.tale-pages` for the page list of a colouring book, `library.true-story` for the care note in a
history book). This adds a few hundred words to the text calls and no new call. The stories are in `data/story-library`, where the README says
how to correct one or clear one marked CHECK.

Ideas → Gods shows the gods of the character library with their stories. A colouring book about one god sends up to 15 of its stories with the
prompt `library.stories-pages`, in the same page list call. With 15 stories that is roughly 1,500 more words in that call, and no new call.

### Thing library

Ideas → Things has 1,305 real things. In a story, `things.story-rules` tells the writer about the ones the owner chose. In a drawing book,
`things.draw-plan` and `things.colouring-plan` ask the AI only for the scenes, `things.people` tells the drawing and the check which great person
of the past may be shown, and `things.cover` keeps flags and real people off the cover. Flag pages are made by the app and cost nothing.
The things are in `data/thing-library`, where the README says how to correct one.

### Different pages, and books for adults

In a colouring with example book the app gives every page its own view and colours from two lists, `example.views` and `example.colours`
(one a line; in the second, the colour of the character's clothes stands after the `|`). `example.variety-plan` tells the planner and
`example.page-look` tells the drawing. For a book with the age range Adults, `grownup.plan` and `grownup.style` are added to the plan,
the pages and the cover, `grownup.check` makes a picture that looks made for small children fail its check, and `grownup.words` lists the
children's words that the app changes in its other prompts for such a book ("cute cartoon style" becomes "elegant, decorative style"). When you
change one of those prompts, check that list too.

### History books

A story collection of the kind **History** is told by Grandpa or Grandma and may name real people who died more than 60
years ago. At Gate 1 you approve each name and tick the facts; every fact has a link to its page. The words are checked
against your ticked facts, and each story ends with "What is true in this story". Estimates: about ₹217 for 6 stories,
of which up to ₹5.50 a story looks up the facts on the web (OpenAI's web search, $0.01 a search plus tokens).

The years, the number of facts and the names never used (Gandhi, Nehru, Shivaji) are in the `History` section of
`src/bookstudio.json`. The prompts are `history.facts`, `history.people`, `history.rules`, `history.pictures` and
`history.fact-check`. The search price is `Ai__OpenAi__WebSearchUsd`; check it when OpenAI changes its prices.

### Learning books

"Learning book (A–Z, numbers, first words)" in New book makes a write-in book in English (`specs/055-learning-books`). The app draws every letter,
number and word itself (`LearningRules`, `LetterStrokes`). The AI is used for three things only:

- `learning.page-list`: one text call before Gate 1 for the words. A word that breaks a rule is replaced by one of the app's own.
- `activity.sticker-sheet`: 3 sheets of 12 small pictures (1 for a book with only numbers), then the cover.
- `learning.sheet-check`: each picture is checked against its word. A sheet with a wrong picture is drawn once more, and each word gets the
  better of its two pictures. A picture that is still wrong flags its pages.

At Gate 2, `learning.picture` draws one small picture again (paid, one of the page's 3 redraws), or the owner uploads their own (free). It goes
on every page that shows it, except locked pages. The price ($9.99) and the wording are in Settings → Book defaults.

## Changing, trying and comparing prompts

Settings → AI prompts holds every prompt the app sends, grouped by step (Ideas, Planning, Drawing, Covers, Checks,
Listings, Service tests). Each save is a new version; every picture records the version that made it, and old
versions are kept.

- **Edit**: the wording, and for text prompts (under "More settings") the system part, the temperature, the longest
  answer and the expected answer (a JSON schema). A schema that isn't valid JSON is refused.
- **Expected answers**: the page list, the listing, idea suggestions and the text safety check have one. An answer
  that doesn't match is asked for once more; if the second is wrong too, the step stops with a clear note, and both
  calls are charged as normal.
- **Try it**: runs the wording on screen (saved or not) with the prompt's sample fill-ins. It shows the most it can
  cost before it runs, then the answer, the picture or the check result, whether the answer matches, and the real
  cost. Tries count towards the monthly limit and appear on Money as "prompt test: …" with no book. Test pictures
  are kept under `prompt-tests/` in the file store.
- **Compare versions**: two versions word by word, with how many books and pictures each one made.
- **Language**: each book has a language, chosen on New idea. The page list and the listing ask the AI to write in
  `{{Language}}`. Only English is offered until a Tamil font is embedded in the printed books (Phases 6–7).

A new built-in wording reaches a prompt only if the owner never saved that prompt in Settings.

## The look of the book (visual bible)

When an idea is prepared, the app also writes the book's look: style, lines, backgrounds, cover colours and light,
characters, rules and things never to show (prompt "Look of the book", one text call, about ₹0.5–1). The brand's
heroes from Settings are always its characters, word for word. The next book in a series starts from the look of the
series' last book approved at Gate 1, with no call.

Gate 1 shows it under "Look of the book". **Edit** saves a new version and records your change; **New look** asks
the AI again with your note (one call). After Gate 1 the look can't change. Every page drawing gets the look without
the colours (pages are black and white); the cover gets the colours and light too. Books made before the look
existed are drawn exactly as before.

## Picture test

Settings → Picture test draws five fixed short books with the app's normal drawing code: the "before" set now, later
sets after the drawing code changes. It shows the estimate first, counts towards the monthly limit, and all sets
together stop at ₹600. The test books are retired from the start, so they can't be published. If a set stops, "Continue
where it stopped" draws only the missing pictures. It needs the real AI and locked pictures of Dishu and Ruva.

## What a picture really costs

After each drawing the app reads the token counts the service sends back and records the real cost, using the model's
token prices (`Ai:OpenAi:ImageModels`; defaults for `gpt-image-2.6` are in `ImageModelFacts`). For a model without known
token prices the list price from Settings is recorded. The check before a call still uses the Settings prices, which
are rounded up; pictures bigger than 1024 × 1536 are estimated higher. Settings → AI service also says what the drawing
model can do (reference pictures and sizes). Each picture keeps its size, quality, cost and time.

## Half-price pictures

Gate 1 has a box "Half-price pictures" (not for story collections). The book's pages are then ordered through OpenAI's Batch
API: half the price, drawn within 24 hours. The worker asks every 10 minutes, for free, and the book goes on by itself when all
pages are drawn. An automatic redraw is ordered too. The chart, the cover and your own redraws are drawn at once at the normal
price. If OpenAI refuses an order, nothing is charged for it, the page is drawn at the normal price, and Today shows why. Ordered
pictures are kept in the table `PictureOrders`, so a restart never orders one twice.

## Characters and their reference pictures

Settings → Characters lists the brand's and each series' characters. A draft can be changed; **Make reference
pictures** draws 4 views (front, side, full body, expressions; about ₹18 in all), each checked, and each can be redrawn
with a note up to the redo limit. **Approve and lock** works once all 4 passed. A locked version never changes: **New
version** starts a draft copy. Dishu and Ruva are added once as drafts.

Every page and the cover of a book that uses locked characters is drawn with their pictures (the drawing goes to the
image service's edit endpoint, `images/edits`). A brand book (Settings has brand heroes) uses the locked brand
characters; a series book also uses its series' characters. The versions are fixed on the book's first drawing.
Settings → Books → "Character pictures sent with each page drawing" sets how many per character: 0 (cover only),
1 (full body, the default) or 2 (full body and face), at most 4 in all. Each picture adds about ₹0.8 to a drawing.
Books without locked characters, and books drawn before any were locked, are drawn exactly as before.

## Etsy (draft listings and sales)

Connect the shop from the phone, in **Settings → Etsy shop**:

1. On **etsy.com/developers**, create an app (or open Your apps). Add the **callback address** that Settings shows,
   exactly as shown: `https://<server address>/etsy/callback`.
2. Paste the app's **keystring** and **shared secret** in Settings and press **Save Etsy keys**. The secret is stored
   encrypted (like the AI key) and never shown again. Only the owner's account can do this.
3. Press **Connect Etsy shop**, sign in at Etsy and press **Allow access**. Book Studio asks to read and write
   listings, read the shop's name and read its sales (`listings_r listings_w shops_r transactions_r`).

After that, each approved book's Etsy slot creates a real **draft** listing with the cover, up to 4 real inside
pages and the Letter and A4 PDFs. A failed upload carries on with the same listing; after three failures, press **Try
again** on the book. Etsy takes files up to 20 MB. Listings don't renew by themselves, because Etsy charges for each renewal.

**Automatic release**: the switch "Publish on Etsy by itself after Gate 3" is off at first. While it is off, you check each
draft and press Publish in Etsy. When it is on, Gate 3 says that the listing goes live by itself, when, and what Etsy
charges; approving it there is your OK. Before the slot you can press **Hold** on the book, and later **Take off Etsy**.
A listing with no AI statement, PDF, cover or page previews never goes live. "How to draw" books stay drafts, because
Etsy bans guides made with AI (`KeepAsDraft` in `bookstudio.json`).

Paid Etsy orders are imported to
Money every morning at 6:30 AM (India) and with **Import sales now**; each order line is counted once. Revenue is the
item price times the quantity, before Etsy's fees and taxes.

The app refreshes the sign-in itself (Etsy changes the refresh token each time and the newest is kept, encrypted). If
it stops working (for example after 90 days without any Etsy call), press **Connect again**.

Before anything is saved in Settings, these server values still work as a fallback:

```bash
Etsy__ApiKey=<keystring>:<shared secret>
Etsy__RefreshToken=<refresh token from connecting outside the app>
Etsy__ShopId=<your shop id>
# Etsy__TaxonomyId=1874   # category for the listing
# Etsy__FirstImportDays=90  # how far back the first sales import looks
```

Without a connection, publishing to Etsy is pretended and the Today screen says so.

## Gumroad

1. In Gumroad, open **Settings → Advanced**, create an application (any name, redirect address `http://127.0.0.1`), choose
   **Full access** and press **Generate access token**.
2. Paste the token in **Settings → Gumroad** and press **Save token**. It is stored encrypted and never shown again.
3. Press **Try an upload**. The app makes a small test product, adds a PDF and pictures, reads it back and deletes it. It
   is never on sale.

While Gumroad is connected, every book gets a Gumroad listing at Gate 3 (price in Settings → Book defaults, $5 at first).
After approval the app makes the product with the Letter and A4 PDFs, the cover and up to 4 real inside pages. With
**Publish on Gumroad by itself after Gate 3** off, it stops as a draft and you press Publish in Gumroad. With it on, Gate 3
says so and the book goes on sale; **Hold** and **Take off Gumroad** are on the book. The switch can be turned on only after
the test upload has worked. A failed upload carries on with the same product, 3 tries in all, then **Try again**.
Fees, limits and the 8 new books a week are in `bookstudio.json`.

A book that already passed Gate 3 has **Sell on Gumroad too** in its Publishing list, with its own approval. Gumroad sales
come in every morning at 6:40 AM India time, or with **Import sales now**. Refunded sales are taken out again. Buyers'
names and email addresses are never read or kept.

Books can be put on sale only after a payout method (PayPal, for new accounts in India) is set in Gumroad.

## Income planner

Ideas → **Income planner** proposes books to make, every Monday at 8:00 AM India time, until two are waiting. Nothing is
made until you press **Make this book**, and that book still waits at Gate 1. The switch on that page turns the Monday run
off. The prompt is **Income plan** (`income.plan`) under Settings → Prompts.

What a copy earns is worked out by the app, not by AI, from the `Fees` of each format in `src/bookstudio.json`
(royalty, printing, listing and payment fees) and the dollar rate `Ai__UsdToInr`. Check them when a store changes its
fees. The festival dates are in the `Planner` section of the same file; add the next year's dates before they run out.

## Store rules

Weekly caps and week start times are in `src/bookstudio.json` (`Stores`), not in code. KDP: 2 new titles per
format per week, the week starts Sunday 00:00 UTC (5:30 AM Monday in India). Any value can be overridden on the
server, for example `Stores__0__WeeklyCaps__Paperback=1`.

**KDP day:** when a slot opens, Today shows the book under "Ready for KDP". Its page has five steps in KDP's order, with
copy buttons and the files. Tick each step; the ticks stay if you leave. "I published it in KDP" appears once the slot is
open. The app never signs in to KDP and never asks for your Amazon password.
