# Feature Specification: Automatic release

**Feature folder**: `specs/026-automatic-release`

**Created**: 2026-12-25

**Status**: Approved 25 December 2026 (decision card: "Approve, Etsy goes live by itself"). The owner is fine with pasting the
content into KDP themselves

**Input**: The owner, 25 December 2026: book creation is fine now; before any other new feature, finish the pending
part, so that finished books are released automatically, planned with Spec Kit.

## Why

After Gate 3 the app picks a publishing date, but the owner still presses Publish in both stores: Etsy listings stop as
drafts, and KDP is copied by hand. Three gaps also stop books on the way (found by reading the code):

1. Picture stories and story collections get a Kindle listing, but the app makes no Kindle file, and the KDP page can
   mark only the paperback as submitted. The Kindle slot stays open, so these books can't reach "Store review" or "Live".
2. If an Etsy upload fails halfway, the next try makes a second listing instead of finishing the first.
3. After three failed tries there is no button to try again.

## What the stores allow (checked 25 December 2026)

| Store | Finding | What this phase does |
| --- | --- | --- |
| Etsy | The official API can make a listing active once it has an image ([listings tutorial](https://developers.etsy.com/documentation/tutorials/listings)). | Fully automatic after Gate 3. |
| Amazon KDP | We found no official upload API for publishers. The [KDP terms](https://kdp.amazon.com/terms-and-conditions) as we read them don't name automated tools, but say no third party may use the program through your account. | Prepared for the owner, who presses Publish. No robot signs in to KDP: it would need the Amazon password, break when the pages change, and put the only account allowed at risk. |

Etsy rules that shape this phase:

- AI use must be disclosed in the description, and listings made by bots with no human involvement are removed
  ([announcement of October 2026](https://www.etsy.com/seller-handbook/article/1522733284810)). The three gates are the
  human involvement, so they stay.
- A visual download must show a preview of what the buyer gets
  ([image rules](https://help.etsy.com/hc/en-gb/articles/44297885802647-How-Do-Etsy-s-Listing-Image-Requirements-Apply-to-My-Listings)).
  The page doesn't settle whether a download also needs an unedited photo. Today only the cover is uploaded.
- "AI-generated functional guides", including instructions, are banned (same announcement). "How to draw" books may
  count as such; Etsy doesn't say.
- Each listing costs $0.20 and lasts 4 months ([fees](https://help.etsy.com/hc/en-us/articles/115014483627-)).
- A shop in India needs a GSTIN and a Payoneer account, pays a one-time $10 set-up fee, and can't sell to buyers in
  India ([Etsy help](https://help.etsy.com/hc/articles/6742925359255)).

## User Scenarios & Testing *(mandatory)*

### User Story 1 – Every book can finish its journey (Priority: P1)

A story book gets listings only for files that exist: KDP paperback and Etsy printable, no Kindle until the app can make
one. A book already waiting on a Kindle slot can have that slot cancelled. The KDP page handles each format on its own.

**Acceptance**:

1. **Given** a picture story or collection approved at Gate 3, **when** its Etsy and paperback slots are done, **then**
   it moves to Store review.
2. **Given** an older story book with an open Kindle slot, **when** I press "Skip Kindle", **then** the slot is
   cancelled, frees its place in the weekly limit, and the book can move on.

### User Story 2 – Approved books go live on Etsy by themselves (Priority: P1)

Settings → Etsy shop has "Publish on Etsy by itself after Gate 3", off until I turn it on. Gate 3 then says: "Goes live
on Etsy on <date>. Etsy charges $0.20." In that slot the app uploads the cover, inside pages and PDFs, makes the listing
active, checks with Etsy that it is, and shows me the link.

**Acceptance**:

1. **Given** the switch is on, the shop is connected and Gate 3 was approved with that text on screen, **when** the slot
   comes, **then** the listing is active and the Today screen has its link.
2. **Given** the switch is off, **then** the app makes a draft, as today.
3. **Given** a book approved before I turned the switch on, **then** it stays a draft: that approval didn't cover it.
4. **Given** a "how to draw" book, **then** it stays a draft and Gate 3 says why.
5. **Given** no AI statement in the description, no preview or no PDF, **then** nothing goes live and I am told what is
   missing.

### User Story 3 – A failed upload carries on and never doubles (Priority: P1)

**Acceptance**:

1. **Given** the PDF upload fails after the listing was made, **when** the app tries again, **then** it finishes the
   same listing.
2. **Given** the answer to "make it active" is lost, **when** the app tries again, **then** it first asks Etsy for the
   listing's state.
3. **Given** three failed tries, **then** I see the reason and a "Try again" button.

### User Story 4 – I can stop or take back a release (Priority: P2)

Before its slot, "Hold" stops a book's Etsy release and "Release" gives it a new slot. A live listing has "Take off
Etsy", which makes it inactive.

**Acceptance**: a held book is never uploaded; taking a listing off changes only that listing.

### User Story 5 – KDP day takes a few minutes (Priority: P2)

When a KDP slot opens, Today says "Ready for KDP: <title>" and links to the KDP page. That page is a short list in KDP's
own order, each step with its copy buttons, and remembers which steps are done if I leave it.

**Acceptance**: closing the phone halfway and coming back shows the same steps ticked; "I published it in KDP" is
available only once the slot is open.

## Requirements *(mandatory)*

- **FR-001**: Only a book approved at all three gates may be made active (hard rule 1), and only when its Gate 3
  approval was given with automatic Etsy release shown on the page. The approval records this.
- **FR-002**: Weekly limits MUST hold for every slot, including released and retried ones (hard rule 3).
- **FR-003**: The AI statement MUST be in the Etsy description before a listing is made active (hard rule 4).
- **FR-004**: The Etsy listing id MUST be saved as soon as Etsy returns it, before any upload.
- **FR-005**: Previews MUST be pictures of the real printed pages, never new AI pictures.
- **FR-006**: Listings are created without automatic renewal, so Etsy's fee is never repeated without the owner.
- **FR-007**: Which book types stay drafts on Etsy MUST be configuration (constitution VI).
- **FR-008**: Only the admin can change the switch. Each change is logged with who and when.
- **FR-009**: The app MUST NOT sign in to KDP or ask for the Amazon password.
- **FR-010**: Tests use a fake Etsy; no test calls the real store (hard rule 7).

## Success Criteria *(mandatory)*

- **SC-001**: With the switch on, a colouring book goes from Gate 3 to a live Etsy listing with no more taps.
- **SC-002**: Every book type can go from idea to Live in the tests.
- **SC-003**: In tests, a failure at each upload step ends with exactly one Etsy listing.
- **SC-004**: The first real book is checked by the owner on Etsy before the next is released.

## Assumptions and scope

- AI cost: none. Store cost: $0.20 per Etsy listing.
- Needed from the owner: an Etsy shop, its app keys and a connection in Settings. It is not known yet whether Etsy
  accepts the server's IP address as the callback; if it refuses, a domain name is needed.
- Out of scope: Kindle files (EPUB), other stores, and reading KDP's status or sales, which stay typed in.
