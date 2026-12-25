# Feature Specification: Gumroad

**Feature folder**: `specs/028-gumroad`

**Created**: 2026-12-25

**Status**: Draft. The owner chose Gumroad as the phase after the automatic release ("Income planner, then Gumroad",
25 December 2026). Building starts when the owner approves this spec and its plan.

**Input**: The owner, 25 December 2026: which stores other than Etsy allow automatic upload, and how do the books earn
money?

## Why

Etsy needs a GSTIN from a shop in India. I found no such rule in the Gumroad pages I read, it charges nothing to list a
product, and its official API can upload a PDF and put it on sale. So it can be the first store where an approved book
goes on sale with no more taps.

**What it does not do:** Gumroad brings almost no buyers at the start. Its marketplace, Discover, shows a product only after
the account has earned $100 from real sales and passed a review, and the product itself has sold once. Until then every
buyer comes from a link the owner shares. The story videos (V3) are the planned way to bring them.

## What Gumroad allows (checked 25 December 2026)

| Question | Finding | Source |
| --- | --- | --- |
| Can the app upload and publish? | Yes. The official API makes a draft, takes files and pictures, publishes and unpublishes. | [Gumroad's own command-line tool](https://github.com/antiwork/gumroad-cli/blob/main/skills/gumroad/SKILL.md) |
| How is a file sent? | Four calls: ask for upload addresses, send the bytes, confirm, attach to the product. The confirm call works only once, and a changed file list replaces the old one. | [Developer's write-up](https://dev.to/coldemailos/uploading-a-file-to-gumroads-v2-api-is-a-4-step-dance-nobody-documents-clearly-1534), second-hand |
| How does the app sign in? | With an access token the owner makes once in Gumroad. No callback address, so the server's IP address is no problem. | [API guide](https://browse.sh/skills/gumroad.com/upload-track-analyze-product-1ho735), second-hand |
| What does a sale cost? | Through the owner's link: 10% + $0.50, plus card processing of 2.9% + $0.30. Through Discover: 30% in all. | [Fees](https://gumroad.com/help/article/66-gumroads-fees.html) |
| How is the owner paid in India? | To PayPal, in dollars, less 2%, once the balance is $100. New accounts in India can't add a bank. | [Getting paid](https://gumroad.com/help/article/13-getting-paid) |
| When does Discover show a book? | After $100 of real sales, a review of about 3 weeks, and one sale of that product. | [Discover](https://gumroad.com/help/article/79-gumroad-discover) |
| Are AI-made books allowed? | The rules ban selling access to AI tools and reselling private-label content. They don't mention books made with AI. | [Prohibited products](https://gumroad.com/prohibited) |

**What one sale earns** at the direct fees, before the 2% PayPal fee and tax:

| Price | The owner keeps | Sales to reach the $100 payout |
| --- | --- | --- |
| $3.00 | $1.81 | 56 |
| $5.00 | $3.56 | 29 |
| $7.00 | $5.30 | 19 |

The fixed $0.80 takes a quarter of a $3 book, so the plan starts Gumroad at $5. The owner can change the price for all
books in Settings and for one book at Gate 3.

**Not known until the first test**: the exact answers of the upload calls, how a cover picture is sent, how many tags are
kept, and whether a new account can publish before Gumroad has looked at it. That is why the first part ends with a
real test upload.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – Connect and test (Priority: P1)

In Settings → Gumroad I paste my access token and press Save. The app shows the name of my account. "Try an upload"
makes a small test product, adds a PDF and a picture, reads them back and deletes it. The test product is never on sale.

**Acceptance**:

1. **Given** a wrong token, **when** I press Save, **then** nothing is saved and I read why.
2. **Given** a working token, **when** I press "Try an upload", **then** I see each step ticked, and no test product is
   left in Gumroad.
3. **Given** a step fails, **then** I see which step and what Gumroad said, and the test product is deleted if one was made.
4. **Given** the token is saved, **then** it is never shown again; only its last 4 characters are.

### User Story 2 – Approved books go on sale by themselves (Priority: P1)

When Gumroad is connected, a finished book gets a Gumroad listing at Gate 3 beside KDP and Etsy: title, description with
the AI statement, tags and price. With "Publish on Gumroad by itself after Gate 3" on, Gate 3 says that approval puts the
book on sale. The app then uploads the Letter and A4 PDFs, the cover and real inside pages, publishes, checks that it is
live and gives me the link.

**Acceptance**:

1. **Given** the switch is on and Gate 3 said so, **when** I approve, **then** the book is on sale and Today has its link.
2. **Given** the switch is off, **then** the app makes a finished draft and I press Publish in Gumroad.
3. **Given** Gumroad isn't connected, **then** books get no Gumroad listing and move on exactly as today.
4. **Given** an upload stops halfway, **when** the app tries again, **then** it finishes the same product.
5. **Given** the AI statement, the PDF, the cover or the page pictures are missing, **then** nothing goes on sale and I am
   told what is missing.
6. **Given** Gumroad says no payout method is set, **then** the product stays a draft and the message tells me to add
   PayPal in Gumroad.
7. **Given** I press Hold before the slot, or "Take off Gumroad" after it, **then** only that listing is affected.

### User Story 3 – Sell the books I already have (Priority: P2)

A book that is already in the stores or live has "Sell on Gumroad too". It opens a Gate 3 page for Gumroad alone, and my
approval there is what allows it.

**Acceptance**: the book's other listings and its status don't change; without my approval nothing is uploaded.

### User Story 4 – Sales come in by themselves (Priority: P2)

Every morning the app reads new Gumroad sales, links each to its book and shows it on Money. The income planner counts
them.

**Acceptance**: the same sale is never counted twice; a fully refunded sale is not counted.

## Requirements *(mandatory)*

- **FR-001**: Only a book approved at all three gates may be put on sale, and only when that approval was given with the
  Gumroad release shown on the page (hard rule 1). The approval records it, per store.
- **FR-002**: The AI statement MUST be in the description before a product is published (hard rule 4).
- **FR-003**: The token MUST be stored encrypted, never logged and never sent to the browser (hard rule 6). Only the admin
  can save or remove it.
- **FR-004**: The product id MUST be saved as soon as Gumroad returns it, before any upload.
- **FR-005**: Fees, limits and any weekly cap MUST be configuration (hard rule 3). Gumroad publishes no cap that I found;
  the plan starts at 8 new books a week, the same as Etsy, to look like a person's shop.
- **FR-006**: The app MUST NOT read or store buyers' names or email addresses.
- **FR-007**: Tests use a fake Gumroad; no test calls the real one (hard rule 7).

## Success Criteria *(mandatory)*

- **SC-001**: With the switch on, a book goes from Gate 3 to a live Gumroad page with no more taps.
- **SC-002**: In tests, a failure at each upload step ends with exactly one complete product.
- **SC-003**: The first real book is checked by the owner on Gumroad before the next is released.

## Assumptions and scope

- AI cost: none, because the description and tags already written for the other stores are used. Store cost: nothing until
  a sale.
- Needed from the owner: a Gumroad account, a PayPal account that can receive money, and the access token.
- Out of scope: discounts, bundles, Gumroad emails and ads, reading payouts, and videos (Phase 31).

## Vision check

```text
Vision check: ON COURSE
Serves: V2 (uploads itself): the first store where an approved book can go on sale with no GSTIN and no more taps
Helps: a second income path that costs nothing until a book sells, and one Gate 3 for every store
Watch: no buyers come by themselves at the start, and money arrives only from $100; sharing links or the story videos
       would settle it. The upload steps come partly from other developers; the test upload settles it
Do next: put one finished book on sale and share its link, before adding a fourth store
```
