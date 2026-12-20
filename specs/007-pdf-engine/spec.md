# Feature Specification: Book composition and PDF engine (Phase 7, compact)

**Feature folder**: `specs/007-pdf-engine`

**Created**: 2026-12-20

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

**Input**: Phase 7 of docs/IMPLEMENTATION-ROADMAP.md, in a compact form.

## Why

The colouring book layout (interior, wraparound cover, spine from the page count) already works and old versions keep their PDFs. Two gaps were left: the paper type was fixed in code (white), so the spine width could not follow a cream-paper choice, and nothing checked the finished PDFs before the owner uploads them to KDP.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – I choose the paper (Priority: P1)

Settings → Book details offers white or cream paper. The spine and the wraparound cover size follow the choice, and the KDP pack shows the paper to pick in KDP.

**Independent Test**: A cover laid out for 40 drawings on cream paper is wider than on white paper and matches PrintSpec.CoverSize.

### User Story 2 – The print files are checked before I upload (Priority: P1)

The KDP upload pack lists measurable checks read from the PDFs themselves: interior page count and size, fonts embedded, pictures present, cover is one page of the right size for the page count and paper.

**Independent Test**: A new draft's print files pass every check; a wrong page count fails its check.

## Requirements *(mandatory)*

- **FR-001**: Paper type MUST be a setting (White or Cream) with its spine thickness per page in PrintSpec.Papers.
- **FR-002**: The cover size and the cover check MUST use the chosen paper.
- **FR-003**: PrintCheck MUST be deterministic (no AI) and read the facts from the PDF file, not from the layout inputs.
- **FR-004**: Old versions keep their PDFs (already true).

## Success Criteria *(mandatory)*

- **SC-001**: The KDP pack shows the print checks and the chosen paper.
- **SC-002**: No new package.
- **SC-003**: dotnet build and dotnet test pass.

## Assumptions and scope

- Layouts for picture storybooks and activity books are left until story books are built (they don't exist yet in the app); bleed stays off and the trim stays 8.5 × 11 in for colouring books.
- PdfInspector reads the uncompressed object dictionaries QuestPDF writes; it is not a general PDF reader.
- Expected AI cost: nothing new.
