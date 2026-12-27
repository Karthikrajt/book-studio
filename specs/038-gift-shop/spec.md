# Feature Specification: Kids' gift shop, landing page first

**Feature folder**: `specs/038-gift-shop`

**Created**: 2026-12-26

**Status**: Phase A approved by the owner on 2026-12-27 and built. Its page is redesigned in [`040`](../040-shop-redesign/spec.md). Phases B to D are not approved.

**Input** (the owner, 2026-12-26, in Tamil): a separate online shop for customers, not a book website. Books are one category
beside return gifts and toys. It lives in this repository in its own e-commerce folder, linked to Book Studio, on its own domain.
Books start as PDF only. Indian customers come first, with prices in rupees: about ₹50, ₹80 and ₹100, up to about ₹200. The first
job is only the layout: a polished landing page with 3D animation, as a static page.

**Change** (the owner, 2026-12-26, after the first pictures of a toy-like world): not like a site for very small children. It should
look realistic and different. Two calm realistic still looks were turned down too. The owner then asked for more creativity and
better animation, and asked Claude to compare the free tools on GitHub and suggest the best. The answer was the ribbon walk,
which the owner approved for building on 2026-12-27.

**Change** (the owner, 2026-12-27, after trying the ribbon walk on their phone): it was not smooth. They made a short film of their four
children characters with Google Flow, and asked: "Now you have both computer phone video.. it time static page.. with max animation
website with 3d effect... Complete it". So the page now opens with the children, and three doors take the place of the walk.

## Two products in one repository

| | Book Studio | Gift shop |
| --- | --- | --- |
| Who uses it | The owner and their team | Parents who buy |
| Does | Makes and checks books | Shows and sells books, return gifts and toys |
| Where | `src/`, private address | `ecommerce/`, the server's main address for now ([039](../039-shop-address/spec.md)), its own domain later |
| Link | Sends an approved book to the shop | Never reads Book Studio's database, keys or drafts |

## Phase A (this approval): the static landing page

The first page, the ribbon walk, is in the Git history and in the project's files (`gift-shop/ribbon-walk`).

### User Story 1 – The children open the gift (P1)

1. **Given** the page opens, **then** clouds part, the four children open a gift, and the film goes on in a loop. Heading and button show at once.
2. **Given** I scroll, **then** I fly into the picture and clouds close around me.

### User Story 2 – Three doors (P1)

1. **Given** the clouds open again, **then** I see three doors and can choose Books, Toys or Return gifts.
2. **Given** I scroll, **then** I go from door to door, each swings open and its things hop in. Scrolling back plays it backwards.
3. **Given** I scroll slowly, **then** the picture glides, also between two drawn pictures.
4. **Given** I tap "Toys" in the menu, **then** I go straight to that door.

### User Story 2a – I turn a book with my finger (P2)

1. **Given** I drag the book, **then** it turns in 3D and shows its front and back. Without WebGL I see a still picture.

### User Story 3 – I find return gifts quickly (P1)

1. **Given** I choose the age, the number of children and a budget for each child, **then** the gifts that fit show at once, each with its
   total in rupees. In Phase A "Choose" opens a "Coming soon" message.

### User Story 4 – It works on every phone (P1)

1. **Given** the film can't load or the phone's data saver is on, **then** each scene is a still picture and every button works.
2. **Given** "reduce motion" is on, **then** nothing moves by itself or with the scroll.

## Requirements

- **FR-001**: Prices are in rupees. Until there are real products, prices and products are marked as samples and the page is not
  shown to search engines.
- **FR-002**: The owner's logo is used as it is, never redrawn or cut.
- **FR-003**: All 3D objects are our own, made in Blender. No downloaded models, known characters or brands.
- **FR-003b**: The children's film is the owner's, made with Google Flow. Google's mark in it is not cut off or covered on purpose. Whether
  its terms allow use in a shop is **not confirmed**: the owner settles that before the shop opens.
- **FR-003a**: The scenes are display pictures. A product for sale is always shown with a true picture of that product.
- **FR-004**: No accounts, forms with personal details, ads, tracking or cookies.
- **FR-005**: No sound. Nothing flashes more than three times a second.
- **FR-006**: Everything the page loads comes from our own site, with fixed versions.
- **FR-007**: A change to the shop does not redeploy Book Studio, and the shop has no access to its secrets.

## Targets

| What | Target |
| --- | --- |
| Heading and button readable on a mid-range Android phone on 4G | within 2.5 seconds |
| Everything the first screen loads, compressed | under 1 MB |
| The film, loaded after the first screen | under 4 MB on a phone; not loaded with data saver on |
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

None. The page makes no AI calls and its objects are drawn in Blender, which is free.

## Vision check

Vision check: DRIFTING
Serves: V2 (checked books upload themselves) and V4 (real books that sell), by adding a store of our own for Indian buyers.
Helps: Indian families can buy in rupees. A ₹79 sale leaves about ₹77 after the payment fee.
Watch: return gifts and toys are not in `docs/VISION.md`, no book has been sold yet, and a new shop has no visitors until we bring them.
Do next: the owner decides whether the shop joins the vision as V8. Put the first finished book on sale while the landing page is built.
