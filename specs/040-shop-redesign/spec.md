# Feature Specification: The gift shop, redesigned as a storybook shop with blue doors

**Created**: 2026-12-27 | **Status**: live since 2026-12-27 (PR #102). The landing screen was finalized the same day at the owner's request; that part
**waits for the owner's yes to go live**.

**Input** (the owner's brief with a reference picture, 2026-12-27, in short): a magical storybook shop that stays clear, fast and easy for
parents. Large blue doors open into a warm shop, with the headline "Little gifts. Big adventures." and the button "Explore gifts". Three
cards below: Books, Toys, Return gifts. Keep the real logo and every working feature. No invented products, policies, payment options or
claims. No new selling system. "Do not deploy the website without my approval."

A first redesign the same day (a striped shop front) was replaced by this one before it went live. It is in the Git history.
This replaces the page of [`038-gift-shop`](../038-gift-shop/spec.md); that spec's rules on what the shop may sell and store still stand.

**Vision check: DRIFTING.** Serves V2 only later (a place of our own to sell finished books); the shop is not in `docs/VISION.md`.
Watch: the shop has no real products or rules yet, so it can't sell. Do next: the owner's answers in "What the owner must give".

## Requirements

- **FR-001** The first screen shows the headline, one sentence on what the shop sells, the button "Explore gifts" and a link to our books.
  They never wait for a picture or the doors.
- **FR-002** The doors open once by themselves. They cover no words, and simply stand open for people who ask for less movement or when the
  door pictures can't load.
- **FR-003** Three cards lead to Books, Toys and Return gifts, each with its lowest price.
- **FR-004** Every product shows its picture, price, the word "Sample", and its kind: a PDF to print, or a real thing that is sent.
- **FR-005** A product opens to show what the buyer gets. What we don't know yet is left out, and stays listed in `products.js` for the owner.
- **FR-006** The cart adds, changes and removes things, shows the total, and is kept on the visitor's own device. It stops before
  ordering and says that ordering is not open yet.
- **FR-007** The return gift finder takes age, number of children and budget, and shows one gift for each guest and the total.
- **FR-008** The book turns by finger and with the Front and Back buttons.
- **FR-009** The page shows only facts that are true today: PDF books, delivery of PDFs, prices, privacy. Contact, delivery of toys, ways to
  pay, returns, and terms are left out until the owner gives them (the owner's rule: no unfinished placeholders). Only the cart still says
  that the delivery charge is to be confirmed.
- **FR-010** Works by touch, by keyboard and with a screen reader at 1440, 1280, 1024, 768, 430, 390, 375 and 360 px.
- **FR-011** Old links on the page (`#toys`, `#books`, `#return-gifts`, `#parents`) still work.
- **FR-012** The page stays out of search engines while its products are samples.
- **FR-013** A promotion leads to the return gifts and to the gift finder, whose sums are unchanged.
- **FR-014** "Why choose us" says only what a visitor can check on the page.

## Not in this phase

Checkout and payment, a page for each product, orders and stock, sending the PDF after payment, and the shop's own domain.

## What the owner must give before it can sell

Contact details; terms and conditions; delivery area, time and charge; return and refund rules; ways to pay; real products with prices, photos, sizes and safe
ages (toys for children need the BIS mark); and the colouring book's page count, inside pages and real back cover.
