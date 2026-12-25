# Tasks: Automatic release

**Input**: [spec.md](spec.md), [plan.md](plan.md) | **Status**: Draft, waiting for the owner's approval

## PR 1 – Every book can finish (US1)

- [ ] T001 Tests: picture story, collection and comic from Gate 3 to Live; an old Kindle slot can be skipped
- [ ] T002 `ListingBuilder`: stories get the KDP paperback and the Etsy printable, no Kindle listing
- [ ] T003 "Skip Kindle" cancels the slot and recounts the week
- [ ] T004 KDP page works on each format's own slot

## PR 2 – Safe Etsy uploads (US3)

- [ ] T005 Tests: a failure at each step, then a retry, leaves one listing; a lost answer is checked with Etsy
- [ ] T006 Migration: `AutoRelease`, `HeldAt`, `StepsDone`
- [ ] T007 Save the listing id first; skip images and files that Etsy already has
- [ ] T008 Up to 4 real inside pages as preview pictures; no automatic renewal
- [ ] T009 "Try again" after three failures, in a slot within the weekly limit

## PR 3 – Live by itself (US2, US4)

- [ ] T010 Tests: the switch, older approvals stay drafts, draft-only types, missing statement, preview or PDF, hold
- [ ] T011 Constitution 1.2.0 and `CLAUDE.md`: the owner's decision on Etsy
- [ ] T012 Switch in Settings → Etsy shop (admin only, logged); `KeepAsDraft` in `bookstudio.json`
- [ ] T013 Gate 3 shows and records the automatic release
- [ ] T014 Activate, read the state back, message with the link
- [ ] T015 Hold, Release and Take off Etsy

## PR 4 – Short KDP day (US5)

- [ ] T016 Tests: steps are remembered; no "published" before the slot
- [ ] T017 "Ready for KDP" on Today; the KDP page as a step list
- [ ] T018 `docs/AI-AND-STORES.md` and the roadmap

## Owner

- [ ] T019 **Owner:** open the Etsy shop and connect it in Settings → Etsy shop
- [ ] T020 **Owner:** release one book and check it on Etsy before leaving the switch on
