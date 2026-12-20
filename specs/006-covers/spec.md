# Feature Specification: Front and back covers (Phase 6, compact)

**Feature folder**: `specs/006-covers`

**Created**: 2026-12-20

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

**Input**: Phase 6 of docs/IMPLEMENTATION-ROADMAP.md, in a compact form.

## Why

Most of Phase 6 already exists: the colour cover picture and up to 3 extra options (each kept as its own asset, so earlier covers are never overwritten), code-drawn title, subtitle, author, age badge, brand header, series ribbon, back blurb, "This Book Helps Kids", QR code, the barcode area KDP needs, the spine text rule, the cover editor and the full-cover preview. Since Phases 3 and 4 the cover picture also follows the visual bible and the locked characters' reference pictures. The gap was languages: the owner wants English by default and Tamil when chosen, and the printed fonts (Fredoka, Nunito) have no Tamil letters.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – I can make a Tamil book (Priority: P1)

New idea offers Tamil next to English (English stays the default). The book's words are written in Tamil ({{Language}} in the prompts, Phase 2), and the cover, spine and pages print the Tamil letters correctly.

**Independent Test**: A cover and interior laid out with a Tamil title embed Noto Sans Tamil and render the title with correct Tamil shaping.

### User Story 2 – Covers keep the brand and the characters (Priority: P2)

Unchanged behaviour: cover art follows the visual bible and Dishu and Ruva's locked reference pictures; all words are drawn by code, never by the image model.

**Independent Test**: Existing cover tests (BrandCoverTests, CoverRulesTests) pass.

## Requirements *(mandatory)*

- **FR-001**: Every font family used in the printed book MUST fall back to Noto Sans Tamil (SIL OFL, embedded) for letters it lacks.
- **FR-002**: BookLanguages.Offered MUST include Tamil; English stays the default when none is chosen.
- **FR-003**: Earlier cover pictures MUST stay on file and selectable (already true).

## Success Criteria *(mandatory)*

- **SC-001**: A Tamil title prints with Tamil letters in the cover and interior PDFs.
- **SC-002**: No new package; one font family added with its licence file.
- **SC-003**: dotnet build and dotnet test pass.

## Assumptions and scope

- Separate back-cover artwork, free text positioning and a cover-only approval step are left out of the compact phase: the back already reuses the washed cover art, layout positions are fixed by the brand style, and Gate 2's approval covers the cover.
- Expected AI cost: nothing new.
