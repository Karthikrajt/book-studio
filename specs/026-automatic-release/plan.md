# Implementation Plan: Automatic release

**Feature folder**: `specs/026-automatic-release` | **Date**: 2026-12-25 | **Spec**: [spec.md](spec.md)

**Status**: Draft, waiting for the owner's approval

## Summary

The existing `Publisher` and `EtsyClient` get one more step: after the draft and its files, the listing is made active
when the owner approved that at Gate 3. The upload becomes resumable. The story books' Kindle dead end is removed and the
KDP page becomes a step list.

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Slots and weekly limits | `Publisher`, `PublishScheduler`, `StoreRule` | hold, release, cancel, try again |
| Etsy calls | `EtsyClient`, `EtsyConnection` | resumable upload, previews, activate, read state, deactivate |
| Worker | `BookJobs.PublishDue`, every 15 minutes | none |
| Gate 3 | `BookWorkflow.ApproveListingAsync`, `GateListing.razor` | records and shows automatic release |
| Listings per book type | `ListingBuilder.Products` | stories: paperback and Etsy printable |
| Previews | the layout code that makes the printable PDF | also saves up to 4 pages as pictures |
| Messages | `Alert`, Today screen | link to the listing or the KDP page |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | No new service, project or package |
| II. Three gates | Gates unchanged. **Needs an amendment**: "Store drafts (Etsy) are drafts" becomes "Etsy listings go live only when the owner's Gate 3 approval says so" |
| III. Spending | No AI calls |
| V. Disclosed | The AI statement is checked again just before activation |
| VI. Configuration | `KeepAsDraft` book types in `Stores` |
| VII. Secrets | Etsy tokens as today; no Amazon password |

The amendment (version 1.2.0) and the matching lines in `CLAUDE.md` go in the pull request that adds activation.

## How the Etsy release works

1. `ApproveListingAsync` sets `PublishJob.AutoRelease` from the switch, the book type and what the page showed. If the
   switch changed while the page was open, approval is refused and the page reloads.
2. In the slot, each step runs only if it isn't done: create the draft and save its id, upload the images, upload the
   PDFs, check the listing, activate, read the state back.
3. Before uploading again, the app asks Etsy which images and files the listing already has.
4. The job is `Live` only when Etsy answers "active"; otherwise the error is kept and tried again as today.

If the server stops between Etsy making the draft and the id being saved, one extra unpublished draft can remain. It
costs nothing and is never activated.

## Files

- `src/BookStudio.Core/Publishing/Listing.cs`, `StoreRules.cs`
- `src/BookStudio.Infrastructure/Publishing/Publisher.cs`, `EtsyClient.cs`, `EtsyConnection.cs`
- `src/BookStudio.Infrastructure/Listings/ListingBuilder.cs`, `Books/BookWorkflow.cs`, `Books/BookFiles.cs`, `Layout/`
- `src/BookStudio.Web/Components/`: `GateListing`, `KdpPack`, `BookDetail`, `Calendar`, `EtsyPanel`
- `src/bookstudio.json`, `CLAUDE.md`, `.specify/memory/constitution.md`, `docs/AI-AND-STORES.md`

## Database, API and UI changes

- **Database**: one additive migration on `PublishJobs`: `AutoRelease` (false by default), `HeldAt` and `StepsDone`
  (both nullable). Existing jobs stay drafts.
- **API, packages, AI prompts**: none.
- **UI**: the switch in Settings; the release line at Gate 3; Hold, Release, Try again and Take off Etsy on Book detail;
  steps on the KDP page.

## Risks

| Risk | Mitigation |
| --- | --- |
| A wrong listing goes live | Switch off by default, Gate 3 text, Hold before the slot, Take off Etsy after |
| Etsy removes a listing for its AI rules | AI statement, real page previews, "how to draw" kept as drafts |
| Etsy refuses the IP address as callback | Found when the owner connects, before activation is used; the fix is a domain name |
| Etsy's rules change | Limits and draft-only types are configuration |
| Deploy rolls back | The migration only adds columns |

## Complexity Tracking

None.
