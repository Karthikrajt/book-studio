# Plan: The whole shop as a demo

- **Same page, more addresses**: `#/books`, `#/product/teddy` and so on. The web server needs no change, and the home page stays as fast as before,
  because the other pages load only when somebody opens one.
- **Rules apart from screens**: `rules.js` (gift packs, stock, orders, requests) and `pricing.js` (smart pricing) know nothing about the
  browser. Later a server runs the same rules, and the browser's copy only shows them.
- **Storage**: `localStorage`, one entry for the cart and one for the demo shop. "Start again" in Reports clears it.
- **No new packages.**

## Risks

- Everybody can open the owner's pages of the demo. They change only that person's own browser, so nothing can be harmed, but real owner's pages
  need a sign-in before any real order is taken.
- Somebody may take the demo for the real shop. Every page says that ordering is not open, and each form asks for made-up details.
