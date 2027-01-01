# Tasks: Cheaper pictures from a second drawing service (Phase 59)

## The test (no app code)

- [ ] T001 The owner opens Google AI Studio with billing, and puts the key where the test can use it (never in chat)
- [ ] T002 Read Google's current terms for our use
- [ ] T003 Draw the 6 pages; note time and real cost
- [ ] T004 The owner compares them with the OpenAI pictures and decides: go on, or stop

## Pull request 1: the client (after approval)

- [ ] T005 Tests: references sent, cost from tokens, refusal, busy, wrong key
- [ ] T006 `GeminiImageClient`, prices, encrypted key, "Test" button

## Pull request 2: the choice

- [ ] T007 Additive migration, the gateway's choice for each book; old books unchanged (tests)
- [ ] T008 Gate 1 choice with both estimates
- [ ] T009 One colouring and one story book to Gate 2; docs, roadmap, vision check
