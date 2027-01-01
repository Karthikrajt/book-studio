# Spec 073: books in the kids' app (phase K3)

**Approved by the owner on 2027-01-01** ("Build and merge all" on a decision card; then "Do all the phase. do not wait for me" for the phases after it). Asked for with "Go need plan". Background: [`docs/kids-app`](../../docs/kids-app/README.md).
Phase K2 (the app opens, grown-ups' area, server settings) is built. Until now the app has no books in it.

## What the owner gets

1. In Book Studio, under Books, a new page **Kids app**. It lists the finished books and says which are in the app.
2. Putting a book in the app takes about eight taps on the phone: Add, check name, ages and blurb, Prepare, look at every page, Approve and publish.
3. Within 5 minutes the book is in the app. Children see its cover on home, and in Stories or Colouring, and open it.
4. **A simple reader**: swipe through the pages, picture above and words below. A colouring book shows its pages; colouring them comes in K6.
5. Changing a published book makes a second release. Phones keep the first until the second has arrived.
6. "Take out of the app" works at once. A book that a store turns down, or that is retired, leaves the app by itself and Today says so.

## Rules

- **Only books past all three gates** can be added, and each needs a further approval for the app. Name and time are kept.
- A page that failed its safety check stops Prepare.
- A published release never changes; the database refuses it.
- The app says "Pictures made with AI, checked by a person", from the answers given at Gate 3.
- Nothing about a child is sent or saved. Opening a book needs no account.
- The sharp printing files never leave the server: phones get pictures of at most 1,600 pixels.

Requirements CON-1 to CON-6 and ADM-1 to ADM-4, as numbered in [B](../../docs/kids-app/B-SOFTWARE-REQUIREMENTS.md).

## Which books to give away (decision D3)

The same books are for sale, so the owner picks each one. Nothing gets into the app by itself. Advice: start with a few, and use books that don't sell.

**One Amazon rule to keep**: while a Kindle eBook is in **KDP Select**, its digital form may only be given out through Amazon
([KDP help](https://kdp.amazon.com/en_US/help/topic/GD9PMU58BV24QFZ7), stored copy read on 2027-01-01). The page says printed books may be sold elsewhere. It doesn't name
free apps, so this plan counts the app as giving out. Before a book is published, the studio asks the owner to tick "This book is not in KDP Select". The app can't check that itself.

## Not in it

Touch spots and the other page layouts, progress, favourites and languages side by side (K4), sound (K5), colouring (K6), games (K7), keeping whole books for
use without a network (K9), publishing at a set time (added when it is missed), search by words (when there are more than about 30 books).
Pages seen once stay on the phone and open again without a network, as far as the phone keeps them.

## Cost

No AI calls: ₹0 a book. No new paid service and no new package on the server. One 16-page book takes about 5 MB on the server (estimate).

## Done when

The owner publishes one story and one colouring book in the studio on a phone, sees both in the app, reads the story to the end, takes one out, and it is gone.

## Vision check

```text
Vision check: ON COURSE
Serves: V8 (children's app): without this phase the app has nothing to show
Helps: a finished book gets a second use with about eight taps and no AI cost
Watch: these eight taps are new handwork, so they are kept to one page; books given away may sell less, which only sales can show;
       KDP Select (see above); V3 (videos) and the rest of V5 (daily trends) still wait
Do next: publish one story and one colouring book, and watch a child use them, before K4
```
