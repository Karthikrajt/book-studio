# Feature Specification: The real online shop

**Created**: 2026-12-28 | **Status**: built on the owner's word; live when the owner merges

**Input** (the owner, 2026-12-28): "go not wait for my approval you go head.. once you all the phase let me know.. commit and push.. tomorrow i
will check it", with a full brief: turn the gift shop into a complete shop with accounts, admin portal, Book Studio books, stock,
Razorpay, couriers, orders, GST, emails, reports, security, tests and nine documents, in 14 phases, without redesigning the landing page.

**Vision check: DRIFTING.** Selling approved books in the owner's own shop serves V2 (the book reaches a store without more handwork) and V4
(books that sell). Toys, warehouses, suppliers and couriers are in no part of the vision. The owner asked for all of it in their own words, so it
goes on. Suggested: add the shop to `docs/VISION.md` as V8. **AI cost: none.**

## User stories

1. **A parent buys.** Finds a book or gift, pays, follows the parcel, asks for a return. A PDF can be downloaded at once. With or without an account.
2. **The owner sells an approved book** with one approval and a price.
3. **The team runs the shop** from a phone: stock, orders, parcels, refunds, coupons, texts, each person only their part.
4. **The owner connects companies** without a programmer and sees the truth about each connection.

## Requirements

- **FR-001** The landing page keeps its approved look. Samples show until a real product is on sale, and can't be ordered.
- **FR-002** Only books past all three gates come to the shop. The shop writes nothing in Book Studio.
- **FR-003** Prices, stock, discounts and tax are decided by the server. A payment counts only when Razorpay confirms it to the server.
- **FR-004** The last piece is sold once. Unpaid orders give their things back.
- **FR-005** Orders keep copies of what was bought; nothing sold is ever deleted.
- **FR-006** Customers, team and Book Studio sign in apart. A Google account never becomes an admin by itself.
- **FR-007** Every admin action needs a permission, checked by the server, and important ones are logged.
- **FR-008** No tax rate, delivery charge, return period or policy is invented. The shop can't open until the owner has given them.
- **FR-009** A connection says "Connected" only after a real answer. Secrets are encrypted and never shown.
- **FR-010** Every visible button does something real.
- **FR-011** Tests never call real companies.

## Done when

The journeys in `docs/ecommerce/ECOMMERCE_TESTING_GUIDE.md` pass, Book Studio's own tests still pass, and the nine documents match what is built.

## Open

What the owner has to give, and what was left out: `docs/ecommerce/ECOMMERCE_IMPLEMENTATION_PROGRESS.md`. No real account was tried.
