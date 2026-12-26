# Feature Specification: Half-price pictures

**Status**: Built 2026-12-26. Approved by the owner in the project chat on 2026-12-26 ("Yes... Half price overnight"), as a
choice for each book.

## What and why

Pictures are about 85% of a story book's AI cost. OpenAI draws at half price when it may take up to 24 hours (its Batch
API). The owner can choose this for a book at Gate 1. The drawing model stays the same, so the look does too.

## User stories

1. **I choose it for one book (P1).** Gate 1 shows "Half-price pictures", off at first, with the estimate for both choices.
   After the idea is approved the choice is fixed.
2. **The book goes on by itself (P1).** All pages are ordered at once. The book says that it waits for up to 24 hours. When
   the pictures are drawn, the checks, the cover and the print files follow without a tap. A faulty page is redrawn
   once, also at half price, which can take another day.
3. **Nothing is paid for twice (P1).** After a restart, a stop or "Try again", ordered pictures are not ordered again.
4. **If the service refuses (P1),** the pages are drawn at the normal price, the refused order costs nothing, and the owner
   gets one alert with the reason.

## Requirements

- **FR-001**: Only a book's pages and their automatic redraws wait. The sample, the chart, the cover and the owner's own redraws
  are drawn at once at the normal price.
- **FR-002**: The spending limits are checked and a Cost row is written before each order; it holds half the usual estimate, and
  then the real cost.
- **FR-003**: Not offered for story collections, because the owner approves them story by story and each story would wait a day.
  Not offered for other AI services with the same API.
- **FR-004**: The three gates are unchanged. No new prompt and no new package.

## Money (estimate)

16-page story book with Dishu and Ruva, redraws included: page pictures from about ₹144 to ₹72. The cover, the chart, the words
and the checks (about ₹39) stay the same. A full redraw at the normal price is only paid when the service refuses.

## Known limits

- OpenAI's pages disagreed on 2026-12-26: its [price page](https://developers.openai.com/api/docs/pricing) lists the half price for
  `gpt-image-2.6-flare`, its model page said "Not supported", and its
  [Batch guide](https://developers.openai.com/api/docs/guides/batch) named only the 2.5 models. One developer reported on
  2026-12-25 that 2.6 Flare worked. Pictures made from character pictures were not confirmed for 2.6. The first real book settles it;
  user story 4 covers a "no".
- An order that OpenAI accepted while the app was cut off can't be found again. It stays on record at its highest cost.

## Vision check

Vision check: ON COURSE
Serves: V4 (real books that sell): a book pays back its AI cost with fewer sales.
Helps: about 40% less AI cost for a story book, with one tap at Gate 1.
Watch: a book can take one to two days, so it doesn't suit a festival that is close. The price is not confirmed with a real order.
Do next: the first real sale, which needs no code.
