# Feature Specification: The gift shop, redesigned as a shop you walk into

**Created**: 2026-12-27 | **Status**: asked for by the owner on 2026-12-27 and built as a preview. **Not approved to go live.**

**Input** (the owner's brief, 2026-12-27, in short): review and redesign the shop's page so that it is professional, memorable and
appealing to children and parents, like stepping into a storybook or a toy shop. 3D only where it helps. Parents must see quickly what is
sold, the price, what they receive, and how to get help. "Do not invent products, testimonials, policies, delivery promises or payment
options." Do not replace the brand's look without discussing it. "Do not publish or deploy without asking me."

It replaces the page of [`038-gift-shop`](../038-gift-shop/spec.md); that spec's rules on what the shop may sell and store still stand.

**Vision check: DRIFTING.** Serves V2 only later (a place of our own to sell finished books); the shop is not in `docs/VISION.md`.
Watch: the shop has no real products or rules yet, so it can't sell. Do next: the owner's answers in "What the owner must give".

## What was wrong with the page before

- The first price came after more than eight screens of scrolling, and the page was almost 14 screens long.
- The film and the doors looked good but told a parent little about what is sold.
- A PDF book and a real toy looked alike. There was no cart.

## Requirements

- **FR-001** The first screen says what the shop sells and shows two ways in: the shelf and the return gifts.
- **FR-002** Three doors lead to Books, Toys and Return gifts, each with its lowest price.
- **FR-003** Every product shows its picture, price and kind: a PDF to print, or a real thing that is sent.
- **FR-004** A product opens to show what the buyer gets. What we don't know yet is marked "To be confirmed".
- **FR-005** The cart adds, changes and removes things, shows the total, and is kept on the visitor's own device. It stops before
  ordering and says that ordering is not open yet.
- **FR-006** The party helper takes age, number of children and budget, and shows one gift for each guest and the total.
- **FR-007** Delivery, payment, returns, privacy and contact each have a place. Missing facts are marked, never made up.
- **FR-008** Works by touch and keyboard, with a screen reader, and calmly for people who ask for less movement.
- **FR-009** Old links on the page (`#toys`, `#books`, `#return-gifts`, `#parents`) still work.
- **FR-010** The page stays out of search engines while its products are samples.

## What the owner must give before it can sell

Contact details; delivery area, time and charge; return and refund rules; ways to pay; real products with prices, photos, sizes and safe
ages (toys for children need the BIS mark); the colouring book's page count, inside pages and real back cover; and a yes that the Google
Flow film may be used in a shop.
