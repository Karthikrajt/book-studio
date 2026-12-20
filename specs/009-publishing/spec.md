# Feature Specification: Publishing engine (Phase 9, compact)

**Feature folder**: `specs/009-publishing`

**Created**: 2026-12-20

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

**Input**: Phase 9 of docs/IMPLEMENTATION-ROADMAP.md, in a compact form.

## Why

Publishing already works: weekly caps from configuration, scheduled slots, the KDP upload pack, and Etsy draft listings through the API. The gaps were a single download for manual upload, store listing limits (title, keyword count and length, description, price) as configuration instead of code, and a visible publishing history.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – I download one package (Priority: P1)

The KDP pack has Download everything (zip): interior PDF, cover PDF, listing.txt with every field and the AI-disclosure answers, and checklist.txt with the print checks and the steps.

**Independent Test**: After all three gates the zip holds both PDFs, listing.txt with the disclosure and checklist.txt; before Gate 3 it is refused.

### User Story 2 – The listing follows the store's limits (Priority: P1)

Gate 3 refuses to save or approve a listing that breaks its store's limits, and says which limit. The limits live in bookstudio.json under Stores.

**Independent Test**: Wrong keyword count, long keyword, long description and low price are each named.

### User Story 3 – I see the publishing history (Priority: P3)

The KDP pack lists every publishing job for the book: when, store and format, slot, status, store id, error.

**Independent Test**: Manual check on the phone.

## Requirements *(mandatory)*

- **FR-001**: The package MUST only be built for books past Gate 3 (hard rule 1) and MUST NOT upload anything.
- **FR-002**: Listing limits MUST be configuration (hard rule 3).
- **FR-003**: AI-disclosure answers MUST be in listing.txt (hard rule 4).
- **FR-004**: Keywords the AI writes MUST be fitted to the store (count and length).

## Success Criteria *(mandatory)*

- **SC-001**: Gate 3 shows the limits in the keyword label.
- **SC-002**: No new package (System.IO.Compression is part of .NET).
- **SC-003**: dotnet build and dotnet test pass.

## Assumptions and scope

- The Etsy shop connection (OAuth) screen is left open: it needs the owner's Etsy app keys and a public callback, and the server has no domain name.
- KDP's minimum price really depends on the print cost; 0.99 is only a floor, KDP shows the exact minimum.
- Expected AI cost: nothing new.
