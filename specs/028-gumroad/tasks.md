# Tasks: Gumroad

**Input**: [spec.md](spec.md), [plan.md](plan.md) | **Status**: Draft, waits for the owner's approval

## PR 1 – Connect and test (US1)

- [ ] T001 Tests with a fake Gumroad: wrong token, each upload step failing, the test product always deleted
- [ ] T002 `GumroadConnection`: encrypted token, admin only, account name
- [ ] T003 `GumroadClient`: draft, file upload in four calls, pictures, read back, delete
- [ ] T004 Settings → Gumroad with "Try an upload"
- [ ] T005 **Owner:** make the Gumroad account, add PayPal, paste the token, run the test
- [ ] T006 Write what Gumroad really answered into the spec

## PR 2 – On sale by itself (US2), merged after T005

- [ ] T007 Tests: switch, older approvals, missing parts, retry at each step, no payout method, Hold, not connected
- [ ] T008 `StoreRelease` in place of `EtsyRelease`; constitution 1.3.0 and `CLAUDE.md`
- [ ] T009 Gumroad in `Stores` (fees, limits, cap); price in Settings; `ListingBuilder` when connected
- [ ] T010 Gate 3 and the approval record, per store
- [ ] T011 Publish, read back, link, "Take off Gumroad"

## PR 3 – Books I already have, and sales (US3, US4)

- [ ] T012 Tests: status and other listings untouched; no sale twice; refunds; no buyer details kept
- [ ] T013 "Sell on Gumroad too" with its own Gate 3
- [ ] T014 Daily sales import, Money and planner
- [ ] T015 Screens checked at phone, tablet and desktop widths; `docs/AI-AND-STORES.md` and the roadmap

## Owner

- [ ] T016 **Owner:** release one book, check its Gumroad page, then leave the switch on
