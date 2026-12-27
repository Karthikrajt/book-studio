# Feature Specification: The whole shop as a demo

**Feature folder**: `specs/041-shop-demo`

**Created**: 2026-12-27

**Status**: Approved by the owner on 2026-12-27 and built as a demo. Not live. The database, real payments and sign-in are not approved yet.

**Input**: the owner's document "Website business requirements", version 1.3 (13 pages, `gift-shop/requirements` in the project files), with the
words "Add this" and "Complete and push it. Do not wait for me. It is a demo for now, no db. We will work on db connection later."

**Reading chosen**: every requirement a visitor or the owner can see and try is built, in the browser only. Whatever needs a server is listed
below as "later" and is never pretended to be safe or real.

**Vision check: DRIFTING.** Serves V2 only later (a place of our own to sell finished books); the shop is not in `docs/VISION.md`.
Watch: no real products, prices or policies yet, so it can't sell. Do next: the owner's decisions below.

## What the demo does

| Document | In the demo |
| --- | --- |
| UX-01, UX-04 | Menu (Books, Return gifts, Add-ons, About us, Help), search, cart, footer, filters by kind, theme, size, language, age, price and stock |
| UX-02 | Home page parts, plus "Have something else in mind?" and questions. The owner can hide and move the parts |
| CAT-01, CAT-02 | A page for each product; the book as a PDF, printed A5 or printed A4 |
| PRICE-01 | A shop price and a separate gift pack price for each thing; every charge, delivery and the total before payment |
| INV-01 | One stock number for both channels, kept for orders, given back on cancelling, low stock warning, no overselling |
| RG-01, PK-01, PK-02 | Gift pack builder in six steps, help by budget, the 26-book rule, pouch or clear cover, three surprise choices |
| RG-02, ORD-01, ORD-02 | Enquiry, offer for 7 days, acceptance, payment, design approval, making, packing, sending. No step can be skipped |
| REQ-01 to REQ-03 | Back-in-stock and product requests, something else, status, demand, second requests marked |
| ENG-01, ENG-02 | Questions with search, a help and complaint form with a number. Reviews say "No reviews yet" |
| PAY-01 | A stand-in for the payment page: works, fails or slow. It asks for no payment details |
| TR-01, TR-02 | Nine policy pages, marked as drafts, each with what the owner still has to decide |
| ADM-01 to ADM-03 | Owner's pages: orders, packing list, requests, products, charges, pages, reports, CSV, list of changes |
| PR-01 to PR-07 | Smart pricing: costs, break-even, suggested price, typed prices of other shops, warnings, approval with a reason |

## Rules

- **FR-001** From 26 books on a buyer may choose a design, a printed name and a photo. At 25 or fewer these go away with their charges, and the
  buyer is told. The rule is in `rules.js` and is checked again when the enquiry is sent.
- **FR-002** Only our own themes can be ordered. Known characters and brands never appear.
- **FR-003** An order keeps the prices it was made with.
- **FR-004** A price from Smart pricing goes on sale only when the owner approves it, with a reason if there is a warning.
- **FR-005** Every price, charge and stock number is a sample and is marked so. Nothing in the demo is a promise.
- **FR-006** What people type stays in their own browser. The demo asks for made-up details, and takes no photos or children's names.
- **FR-007** Buyers never download the owner's pages, and the home page loads no other page's code.

## Changes after the owner used it (2026-12-27)

The owner's words: the home page repeats itself; a product should show how many are in the cart, with remove, on the same page; the cart should
be in categories; there is no way back to the home page.

- **FR-008** The home page shows each thing once: three cards (they open the pages of their kind), the shelf, the book, the party gift finder, a
  question to us, and four questions. Gone: the return gift promotion, "Having a party?", "Why choose us", "Good to know" (its facts are in the
  footer) and the shelf's filter buttons. The book is not on the shelf while it has its own part. Old links still lead somewhere sensible.
- **FR-009** After "Add to cart" the same place shows how many are in the cart, with fewer, more and Remove, never more than the stock: on the
  shelf, the lists, the product page, the details, the book and the party gift finder.
- **FR-010** The cart and the checkout list the products under Books, Add-ons and Return gifts.
- **FR-011** Every inner page has a Home button at the top and at the end; Home is in the menu, and the logo leads there too.

## Later, with a database and a server (each step needs the owner's approval)

- Orders, stock and prices checked and kept on the server; the same rules move there. In the browser anybody could change them.
- Sign-in with a second step for the owner, roles, and private storage of photos.
- A payment company with signed messages and refunds; invoices and tax.
- Emails, SMS or WhatsApp; courier tracking; reviews from real buyers; addresses that search engines can read.
- Automatic prices from other shops, only through allowed ways (PR-05).

## Differences from the document, for the owner to confirm

- "Toys" is now called "Add-ons", as in the document.
- The document names Christmas Adventure, Christmas Coloring Book and Wonder Trail. They are not shown, because we have no covers for them.
- The builder asks which book first and the details later; the child's name and photo are asked for only after an order is accepted.

## What the owner must decide

Real prices and charges, smallest orders, where we deliver, courier, delivery charge and days, ways to pay, advance or cash on delivery, return,
refund and cancellation rules, how long photos are kept, business name, tax and complaint details, phone, WhatsApp and email.
