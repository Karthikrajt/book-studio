# Implementation Plan: Publishing engine (Phase 9, compact)

**Feature folder**: `specs/009-publishing` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

## Summary

ListingLimits on StoreRule (from configuration) with ListingRules.Problems used at Gate 3 save and approval; ListingBuilder fits keywords; PublishingPackage builds a zip served at /books/{id}/package/{store}; the KDP pack shows the zip link and the publishing history.

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Store rules | StoreRule, bookstudio.json Stores | Listing limits |
| Gate 3 | GateListing.razor, BookWorkflow.ApproveListingAsync | limits checked |
| KDP pack | KdpPack.razor | zip link, history |
| Print checks | PrintChecker | checklist.txt |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| III. Gates | Package only after Gate 3; nothing is uploaded |
| VI. Configuration | Limits in bookstudio.json |
| I. Improve, never rebuild | Publisher and Etsy client unchanged |

## Files

- `src/BookStudio.Core/Publishing/StoreRules.cs`
- `src/bookstudio.json`
- `src/BookStudio.Infrastructure/Publishing/PublishingPackage.cs` (new), `Listings/ListingBuilder.cs`, `Books/BookWorkflow.cs`
- `src/BookStudio.Web/Files/FileEndpoints.cs`, `.../GateListing.razor`, `.../KdpPack.razor`
- Tests: `PublishingPackageTests`

## Database, API and UI changes

- **Database**: none.
- **API**: GET /books/{id}/package/{store} (signed-in owner only, like /files).
- **UI**: Gate 3 keyword label shows the limits; KDP pack: Download everything (zip) and Publishing history.

## Backward-compatibility risks

| Risk | Mitigation |
| --- | --- |
| A store changes its limits | Edit bookstudio.json; no code change |
| Approval now refused for a listing that used to pass | The message names each limit so the owner can fix it at Gate 3 |

## Complexity Tracking

None.
