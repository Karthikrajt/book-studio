# Feature Specification: Kids' gift shop, landing page first

**Feature folder**: `specs/038-gift-shop`

**Created**: 2026-12-26

**Status**: Draft. Waiting for the owner's approval. Nothing is built.

**Input** (the owner, 2026-12-26, in Tamil): a separate online shop for customers, not a book website. Books are one category
beside return gifts and toys. It lives in this repository in its own e-commerce folder, linked to Book Studio, on its own domain.
Books start as PDF only. Indian customers come first, with prices in rupees: about ₹50, ₹80 and ₹100, up to about ₹200. The first
job is only the layout: a polished landing page with 3D animation in a children's style, as a static page.

## Two products in one repository

| | Book Studio | Gift shop |
| --- | --- | --- |
| Who uses it | The owner and their team | Parents who buy |
| Does | Makes and checks books | Shows and sells books, return gifts and toys |
| Where | `src/`, private address | `ecommerce/`, its own domain |
| Link | Sends an approved book to the shop | Never reads Book Studio's database, keys or drafts |

## Phase A (this approval): the static landing page

Pictures: [computer](pictures/landing-page-computer.jpg), [phone](pictures/landing-page-phone.jpg).

### User Story 1 – The gift box opens (P1)

1. **Given** the page opens, **then** the heading, the text and the "Shop now" button can be read and tapped before any 3D has loaded.
2. **Given** the 3D has loaded, **then** the lid lifts once, the toys rise and the train leaves the box. It lasts under 4 seconds and
   does not repeat.

### User Story 2 – The gift train shows what we sell (P1)

1. **Given** I scroll, **then** the train and camera move along the track to three stops: Books, Toys, Return gifts. Scrolling back
   takes the train back.
2. **Given** I stop anywhere, **then** the picture stands still and can be read.
3. **Given** I tap "Books" in the menu, **then** I go straight to that stop.

### User Story 3 – I find return gifts quickly (P1)

1. **Given** I choose the number of children and a budget for each child, **then** the button names my choice ("Show 20 gifts").
   In Phase A it opens a "Coming soon" message.

### User Story 4 – It works on every phone (P1)

1. **Given** no WebGL, a failed 3D file or the phone's data saver, **then** each scene is a still picture and every button works.
2. **Given** "reduce motion" is on, **then** nothing moves by itself or with the scroll.

## Requirements

- **FR-001**: Prices are in rupees. Until there are real products, prices and products are marked as samples and the page is not
  shown to search engines.
- **FR-002**: The owner's logo is used as it is, never redrawn or cut.
- **FR-003**: All 3D objects are our own simple shapes made in code. No downloaded models, known characters or brands.
- **FR-004**: No accounts, forms with personal details, ads, tracking or cookies.
- **FR-005**: No sound. Nothing flashes more than three times a second.
- **FR-006**: Everything the page loads comes from our own site, with fixed versions.
- **FR-007**: A change to the shop does not redeploy Book Studio, and the shop has no access to its secrets.

## Targets

| What | Target |
| --- | --- |
| Heading and button readable on a mid-range Android phone on 4G | within 2.5 seconds |
| Everything the first screen loads, compressed | under 1 MB (three.js and GSAP are about 185 KB of it) |
| Movement on the owner's phone | smooth, at least 30 pictures a second |
| Lighthouse, phone | accessibility at least 95, performance at least 80 |

## Later phases (each needs its own approval)

- **B – Selling PDF books**: product pages, cart, Razorpay checkout, download link. Book Studio gets one more store, "Our shop",
  with its own tick at Gate 3, like Etsy and Gumroad.
- **C – Return gifts and toys**: stock, packing, delivery, party quantities.
- **D – Buyers in the USA**: prices in dollars and advertising.

## Known facts for the later phases

- Razorpay's standard UPI fee is 2% plus 18% GST on the fee: ₹1.86 on a ₹79 PDF.
- Toys for children under 14 need the BIS ISI mark in India, and this covers shops and online sellers too. Buy only marked toys.
- Not checked yet: what tax applies to the owner's PDFs and gifts, and prices from gift suppliers.

## AI cost

None. The page makes no AI calls and its objects are made in code.

## Vision check

Vision check: DRIFTING
Serves: V2 (checked books upload themselves) and V4 (real books that sell), by adding a store of our own for Indian buyers.
Helps: Indian families can buy in rupees. A ₹79 sale leaves about ₹77 after the payment fee.
Watch: return gifts and toys are not in `docs/VISION.md`, no book has been sold yet, and a new shop has no visitors until we bring them.
Do next: the owner decides whether the shop joins the vision as V8. Put the first finished book on sale while the landing page is built.
