# Implementation Plan: Gumroad

**Feature folder**: `specs/028-gumroad` | **Date**: 2026-12-25 | **Spec**: [spec.md](spec.md)

**Status**: Approved 25 December 2026

## Summary

A second `IStoreClient` beside Etsy. The slots, retries, Hold and safety checks of Phase 26 stay as they are; the parts
that name Etsy learn which store they speak about.

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Slots, retries, Hold, take off | `Publisher`, `PublishScheduler` | messages and links by store |
| Store calls | `IStoreClient` | new `GumroadClient` |
| Release switch | `EtsyRelease` | becomes `StoreRelease`, one switch per store; the saved Etsy switch keeps working |
| Encrypted token | the way `EtsyConnection` does it | new `GumroadConnection`: one token, no sign-in pages |
| Listings | `ListingBuilder.Products` | one Gumroad listing, only when connected |
| Gate 3 | `GateListing`, `BookWorkflow.ApproveListingAsync` | what goes live, per store |
| Sales | `EtsySalesImporter`, `Sale` | new `GumroadSalesImporter`; same table |
| Profit | `SaleProfit`, `Stores` fees | a Gumroad row in `bookstudio.json` |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | One new client, connection and importer; `EtsyRelease` is widened, not copied |
| II. Three gates | Gates unchanged. **Needs an amendment** (1.3.0): the sentence on Etsy listings covers "a store with an official API" |
| III. Spending | No AI calls |
| V. Disclosed | The AI statement is checked again just before publishing |
| VI. Configuration | Fees, limits and weekly cap in `Stores` |
| VII. Secrets | Token encrypted, admin only. The amendment also names store keys, which the text left out when Etsy was added |

## How a release works

1. Create the product as a draft and save its id.
2. Send each PDF: ask for upload addresses, send the bytes, keep the receipt, confirm, attach. If confirming fails, that
   file starts again from the first call.
3. Send the cover, up to 4 real inside pages, and a square small picture made from the cover.
4. Check what Gumroad now holds against what the book needs.
5. Publish and read the state back. The job is `Live` only when Gumroad says so.

On a retry the app first asks Gumroad whether the product still exists and then does only the steps it hasn't finished,
which it remembers itself. It always sends the complete file list, because Gumroad deletes files that are left out.

## Database, API and UI changes

- **Database**: `AddStoreUrl`, one empty-by-default column on `Listings` for the public page Gumroad gives. `PublishJob.AutoRelease`, `HeldAt` and `StoreId` are already per listing, and `Store.Gumroad`
  exists. "Sell on Gumroad too" (part 3) records its approval in the existing `Approval` rows.
- **Packages, AI prompts, outside API of the app**: none.
- **UI**: Settings → Gumroad (token, test, switch), the Gumroad card at Gate 3, link and "Take off Gumroad" on Book
  detail, "Sell on Gumroad too", Gumroad sales on Money.

## Pull requests

1. **Connect and test**: token, "Try an upload". The owner runs it once. What Gumroad really answers is written into the spec.
2. **On sale by itself**: listing, Gate 3, upload, publish, Hold, take off, constitution 1.3.0.
3. **Books I already have, and sales**: "Sell on Gumroad too", the daily import, docs.

The owner asked on 25 December 2026 not to wait between the parts. So the later parts may be merged before the test, and
the app itself waits: automatic release on Gumroad can't be turned on until the test upload has passed.

## Risks

| Risk | Mitigation |
| --- | --- |
| The upload steps differ from the write-ups | The test upload in part 1, before any book depends on it |
| Gumroad holds or closes the account | KDP and Etsy don't depend on it; the AI statement is always shown; 8 books a week at most |
| No sales | It costs nothing to list; the planner shows sales per store |
| The token leaks | Encrypted, never logged; the owner can remove it in Gumroad at any time |
| A release goes wrong | Switch off at first, Hold before the slot, "Take off Gumroad" after |

## Complexity Tracking

None.
