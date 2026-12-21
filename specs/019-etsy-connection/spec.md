# Feature Specification: Etsy shop connection and sales import

**Feature folder**: `specs/019-etsy-connection`

**Created**: 2026-12-21

**Status**: Approved 2026-12-21 (the owner said "1 ok" to building the Etsy connection), built

**Input**: the open item left by Phase 9: "Etsy shop connection (OAuth) and sales import".

## Why

Etsy drafts were only pretended: the real client needed a refresh token and shop id typed into the server's
environment file, which the owner can't do from the phone. Etsy sales had to be typed in by hand on Money.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – I connect my Etsy shop from Settings (Priority: P1)

Settings → Etsy shop shows the callback address to add to the Etsy app, takes the keystring and shared secret, and
has **Connect Etsy shop**. Etsy's own sign-in page opens; after **Allow access** the owner comes back to Settings and
sees "Connected" with the shop's name.

**Independent Test**: With a fake Etsy, Connect sends the keystring, the callback and a PKCE challenge; the return
with the right state saves the shop; a wrong or reused state is refused.

### User Story 2 – Approved books become real Etsy drafts (Priority: P1)

Once connected, the publishing slot creates a real draft listing with the cover and the Letter and A4 PDFs. Drafts
are never activated: the owner presses Publish in Etsy.

**Independent Test**: With a fake Etsy, a draft call makes the listing, uploads the files and images, and the newest
refresh token is used next time.

### User Story 3 – Etsy sales arrive on Money by themselves (Priority: P2)

Every morning at 6:30 AM (India), and with **Import sales now** in Settings, paid Etsy orders are imported, one sale
per order line, linked to the book whose listing sold. Running it again never counts a sale twice.

**Independent Test**: Two order lines are imported, one linked to a book, then a second run adds nothing.

## Requirements *(mandatory)*

- **FR-001**: Only the admin (first account) can save keys, connect or disconnect (constitution: secrets).
- **FR-002**: The shared secret and the refresh token MUST be stored encrypted with ASP.NET Core data protection and
  never shown again or logged (hard rule 6, the same exception as the AI key).
- **FR-003**: The sign-in MUST use OAuth 2.0 with PKCE (S256) and a single-use state that expires in 15 minutes.
- **FR-004**: Only drafts are created; nothing skips the three gates (hard rule 1). Publishing still runs only from
  scheduled slots of books in Queued.
- **FR-005**: Sales are deduplicated by Etsy's transaction id (unique index).
- **FR-006**: Tests use a fake Etsy; no test calls the real store (hard rule 7).

## Success Criteria *(mandatory)*

- **SC-001**: The owner connects the shop from the phone without touching the server.
- **SC-002**: No new package. **SC-003**: `dotnet build` and `dotnet test` pass.

## Assumptions and scope

- Etsy must accept the callback `https://<server IP>/etsy/callback`. Its docs require https and an exact match but
  don't say whether an IP address is allowed. If Etsy refuses it, a domain name is needed (a later decision).
- Revenue is the item price times quantity, before Etsy's fees, taxes and shipping.
- KDP has no sales API; KDP sales are still typed in on Money.
- Expected AI cost: none.
