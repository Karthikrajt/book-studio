# Feature Specification: The gift shop, redesigned as a storybook shop with blue doors

**Created**: 2026-12-27 | **Status**: plan approved by the owner on 2026-12-27 and built as a preview. **Not approved to go live.**

**Input** (the owner's brief with a reference picture, 2026-12-27, in short): a magical storybook shop that stays clear, fast and easy for
parents. Large blue doors open into a warm shop, with the headline "Little gifts. Big adventures." and the button "Explore gifts". Three
cards below: Books, Toys, Return gifts. Keep the real logo and every working feature. No invented products, policies, payment options or
claims. No new selling system. "Do not deploy the website without my approval."

A first redesign the same day (a striped shop front) was replaced by this one before it went live. It is in the Git history.
This replaces the page of [`038-gift-shop`](../038-gift-shop/spec.md); that spec's rules on what the shop may sell and store still stand.

**Vision check: DRIFTING.** Serves V2 only later (a place of our own to sell finished books); the shop is not in `docs/VISION.md`.
Watch: the shop has no real products or rules yet, so it can't sell. Do next: the owner's answers in "What the owner must give".

## Requirements

- **FR-001** The first screen shows the headline, one sentence on what the shop sells and one button. They never wait for a picture or the doors.
- **FR-002** The doors open once by themselves. They cover no words, and simply stand open for people who ask for less movement or when the
  door pictures can't load.
- **FR-003** Three cards lead to Books, Toys and Return gifts, each with its lowest price.
- **FR-004** Every product shows its picture, price, the word "Sample", and its kind: a PDF to print, or a real thing that is sent.
- **FR-005** A product opens to show what the buyer gets. What we don't know yet is marked "To be confirmed".
- **FR-006** The cart adds, changes and removes things, shows the total, and is kept on the visitor's own device. It stops before
  ordering and says that ordering is not open yet.
- **FR-007** The return gift finder takes age, number of children and budget, and shows one gift for each guest and the total.
- **FR-008** The book turns by finger and with the Front and Back buttons.
- **FR-009** Delivery, payment, returns, privacy and contact each have a place. Missing facts are marked, never made up.
- **FR-010** Works by touch, by keyboard and with a screen reader at 1440, 1280, 768, 430, 390, 375 and 360 px.
- **FR-011** Old links on the page (`#toys`, `#books`, `#return-gifts`, `#parents`) still work.
- **FR-012** The page stays out of search engines while its products are samples.

## Not in this phase

Checkout and payment, a page for each product, orders and stock, sending the PDF after payment, and the shop's own domain.

## What the owner must give before it can sell

Contact details; delivery area, time and charge; return and refund rules; ways to pay; real products with prices, photos, sizes and safe
ages (toys for children need the BIS mark); and the colouring book's page count, inside pages and real back cover.
