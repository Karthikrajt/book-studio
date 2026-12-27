# Feature Specification: The shop at the main address, Book Studio at /studio

**Created**: 2026-12-27 | **Status**: approved by the owner on 2026-12-27 and built

**Input** (the owner, 2026-12-27): "It will be part of the book studio. In spec folder handle separately. `<server IP>` this will [be the]
shop. `<server IP>/studio` our book studio will be."

The shop itself has its own spec: [`038-gift-shop`](../038-gift-shop/spec.md). This one covers only the addresses.

**Vision check: DRIFTING.** Serves no part of the vision yet (the shop is not in `docs/VISION.md`); it prepares a place to sell finished
books. The owner chose to go on. Watch: the public and the private site now share one address, see "Limits".

## What changes

| Address | Shows | Who can open it |
| --- | --- | --- |
| `https://<server IP>` | The gift shop's landing page | Everyone |
| `https://<server IP>/studio` | Book Studio | The owner's two accounts, with the authenticator code |

## Requirements

- **FR-001** The main address shows the shop without signing in. It stays out of search engines (`noindex`) while its products are samples.
- **FR-002** Every Book Studio page works under `/studio`, still behind the password and the authenticator code.
- **FR-003** Old Book Studio links (`/books/...`, `/settings`, `/account/...`) go to the same page under `/studio`. Nobody is signed out by the move.
- **FR-004** Etsy's return address stays `/etsy/callback`, so an address already registered with Etsy keeps working.
- **FR-005** `/health`, `/health/ready` and `/version` stay at the main address for the deploy script and the uptime check.
- **FR-006** The owner has nothing to run on the server.
- **FR-007** The shop never reads Book Studio's database, keys or drafts.

## Limits

- Both sites share one address, so a fault in the shop's scripts could reach Book Studio's pages in the owner's browser. The shop is only
  our own plain files today. Before it takes orders or loads scripts from others (Phase B), it should get its own domain.
- If Book Studio is down, the shop is down too.
