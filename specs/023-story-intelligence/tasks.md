# Tasks: Story intelligence (Phase 23)

Approved by the owner on 2026-12-22. Tests come first for every rule. All automated tests use fake models.

## PR 1 – Defects and a fair baseline

- [x] T001 Add ages 5-7, 7-9 and 9-12 to New book; keep the current choices
- [x] T002 Migration `AddStoryPlanAndReview`; `CopyAsNext` copies the plan; old versions still open
- [x] T003 Save the text prompt keys, versions and model with each new story
- [x] T004 Refuse missing or extra pages, empty text and empty scenes in picture stories, comics and collection parts
- [x] T005 `AiGateway` retry sends the exact problems; test that it still stops after two answers
- [x] T006 Keep accepted checks on pages whose words did not change; a changed page is checked afresh
- [x] T007 Hero check reads the printed words, not the picture descriptions
- [x] T008 Pass cancellation tokens through the story jobs
- [x] T009 Match `CostEstimator` answer-token limits to `AiGateway`
- [ ] T010 **Skipped by the owner on 2026-12-23.** Was: **Owner, after deploy:** make the five baseline stories at Gate 1. Do not approve them, so no picture is paid for. Record cost and prompt versions

The owner chose to go live without the baseline stories, so PR 2 no longer waits for T010. There is no fair
before-and-after set: T036 to T038 can judge the new stories, but must not claim that stories improved.

## PR 2 – Profiles and planning

- [x] T011 `AgeProfile` with overlap tests for every age choice, "Adults" and unreadable values
- [x] T012 Profiles in `BookDefaults` and Settings, with validation
- [x] T013 Story kinds for picture stories and comics; older books with no kind still work
- [x] T014 `StoryPlan`, its parser and tests
- [x] T015 `story.plan` and `StoryEditor.PlanAsync`; `FakeTextModel` answers it
- [x] T016 Send plan and profile to the three writers; update the writing prompts; test with an owner-edited prompt
- [x] T017 Save finished steps; test that a repeated job does not pay for them again
- [x] T018 Outline at Gate 1

## PR 3 – Free checks

- [x] T019 `StoryChecks`: repeated sentences, paragraphs and near-identical pages; planned refrains exempt
- [x] T020 Page order, missing content, character names, unexplained place changes, missing transitions
- [x] T021 Sentence length in English and Tamil; vocabulary level in English only, otherwise "Not checked"
- [x] T022 Show results at Gate 1, on the collection card and in the Gate 2 report

## PR 4 – Safety, review and scoring

- [x] T023 Use `check.text-safety` for every new or changed story; spelling is reported separately
- [x] T024 `StoryReview`, weights and the four results; test that a high score cannot hide a safety failure
- [x] T025 `story.review` and `StoryEditor.ReviewAsync`; test bad answers, time-outs and spending stops
- [x] T026 One automatic repair of weak pages; test that a second never runs
- [x] T027 Report at Gate 1 and on the collection card; "Out of date" and "Check this story"
- [x] T028 Hold Gate 1 approval while a safety check fails, in both `BookWorkflow` and the screen
- [x] T029 New steps in the Gate 1 estimate; weights and limits in Settings

## PR 5 – Improve words

- [x] T030 `story.improve`: page, paragraph, dialogue, ending, simpler, more creative, more feeling, continuity
- [x] T031 New job at Gate 1, Gate 2 and collection `WordsReady`; new version; neighbours checked
- [x] T032 Tests: locked pages, approved stories, page order, other pages unchanged, three-rewrite limit
- [x] T033 Warn when words and a drawn scene disagree; keep the scene
- [x] T034 Comic captions and bubbles only; scenes, layouts and speaker sides unchanged
- [x] T035 Before and after view, estimated cost, and "Use earlier words"

## PR 6 – Proof and finish

- [ ] T036 **Owner:** make the same five stories with the new flow, and run the same review on both sets **Open:** the owner makes new stories with the real AI (see `quickstart.md`). There is no "before" set.
- [ ] T037 **Owner:** read the five pairs blind and choose the better story in each **Not possible** without the baseline stories (T010 was skipped).
- [ ] T038 Benchmark report: checks, scores, choices, real cost and failures, even if stories did not improve **Not possible** as a before-and-after report, for the same reason. Nothing here shows that stories improved.
- [x] T039 Decide whether checks use a smaller model; if yes, add the optional model choice and its prices
- [x] T040 Regression through all three gates: picture story, collection, comic, how-to-draw, activity, colouring and superhero colouring; editions and publishing pack
- [x] T041 Update the roadmap, `CLAUDE.md`, `docs/AI-AND-STORES.md` and phone testing steps
- [x] T042 Final delivery report with the brief's 15 items

**Stop here. Do not start Phase 24.**

## Build notes (PR 1)

- T004: a comic page with more panels than the limit is refused too; before, the extra panels were dropped silently.
- T007: for languages other than English the picture descriptions still count, because names may be in another script.
- T008: the six job methods keep an overload without a token, so jobs queued before the update still run. A call
  stopped half way keeps its reserved cost, because the provider may still charge for it.
- T009: one full-length answer's room is added to story estimates (about ₹5.4 at today's prices), instead of counting
  every text call at its maximum.
- `StoryReviewJson` is not copied to the next version: it describes one version's words.

## Build notes (PR 2)

- Built before T010 on top of PR 1. Merged on 2026-12-23, after the owner chose to skip T010.
- T011: "6-10" uses the 7–9 style, but sad feelings stay banned there, because its youngest reader is 6. Only books
  whose youngest reader is 7 or older may hold gentle sadness.
- T015: one planning prompt serves picture stories, comics and each collection story. One outline call is included in
  the Gate 1 estimate for each story now, not in PR 4.
- T017: answers already paid for are kept in `books/<id>/story-steps.json` until the story is saved, keyed by the exact
  question. A half-written book never shows as a version, and an earlier good story stays the current one.
- T018: the outline also shows on the collection card for the current story.

## Build notes (PR 3)

- The checks are worked out when a story is shown, not stored: they are free, never out of date, and old books get them.
- Every finding is a warning. None is a page check, so nothing is flagged, redrawn or blocked because of one.
- Names, planned characters and the reading level are checked in English only. Repeats, page order, places and
  sentence length are checked in every language; a translated edition skips sentence length.
- The reading level is the Flesch-Kincaid school grade, with the profile's oldest age minus 3 as the limit.
- Contradictory actions and time jumps need the AI review (PR 4).

## Build notes (T045 and T046)

- T045: books for ages 9-12, 8-12 and adults may have 90 words on a page (was 60) and 700 to 1,400 words in a
  collection story (was 500 to 1,000). "6-12" keeps the shorter limits, because its youngest readers are 6. Pages above
  60 words print at 14 pt. On home paper, pages above 45 words shrink the picture, so both stay on one sheet; a test
  checks this in English and Tamil.
- T046: every field is sent as required, and a field that was optional may be empty. Lengths and counts are left out,
  because not every service accepts them; the app still checks them. A service that refuses the format is asked for
  plain JSON again, as before, and that is remembered until the app restarts.
- T046 has not been tried with the real AI service: tests never call it.

## Build notes (PR 4)

- The story is saved first, then checked. A job that stops during the check carries on with the check only.
- T023: `check.text-safety` gets a new built-in wording; a version the owner edited stays as it is. It reads the title,
  back-cover text, words and picture descriptions. Hand edits by the owner still use the app's own word list only.
  Translated editions are not sent through the AI safety check yet.
- T024: a review names the words it read. Every next version keeps it, so changing the look of the book can't clear a
  safety failure; changed words make it "Out of date".
- T026: unsafe pages come first, then pages that fail a word check, repeat a paragraph, or are named by a part of the
  review below the pass limit; at most half of the pages, plus every unsafe page. The new words are used only when
  their own check finished and nothing got worse. They are a new version, so the first words stay on file.
- T027: "Check this story" shows only when there is no full, up-to-date review. It never changes the words.
- T028: the same hold covers "Approve the words" for a collection story.
- T029: the estimate counts one check for each story and half of one improvement: about ₹4 to ₹5 a story from listed
  prices. The real cost is not measured yet.
- `story.improve` was planned for PR 5; its first use is the automatic repair.

## Build notes (PR 5)

- T030: the prompt `story.improve` is unchanged; each kind of request is one line in its list of changes.
- T031: the new words get the AI safety check, then `story.page-check` compares them with the scene and the pages next
  to them. Unsafe words are never saved. What doesn't fit is a warning on the page.
- T031: at Gate 2 the draft stays `DraftReady` with a note while words are improved, and it can't be approved or changed
  until the files are laid out again.
- T032: the count of AI rewrites is kept in `StoryPlanJson`, so there is no database change. A call that failed does not
  count. An answer that was paid for is kept, so the same request later does not pay for it again.
- T032: an approved collection story must be opened again before its words can be improved.
- T035: "Use the earlier words" lists only words from the same story, never from a story that was written anew.

## Build notes (PR 6)

- T039: checks keep using the same model as writing. A smaller one could save at most about ₹2–3 a story, and without a
  benchmark nobody can say whether it would miss problems. Decide again after some real stories.
- T040: `EveryBookTypeTests` runs the queued jobs of all seven kinds of book from idea to KDP package with the stand-in
  AI. Editions in another language keep their own tests.
- Estimates at listed prices, before and after Phase 23: picture story of 16 pages ₹170 → ₹182; comic of 16 pages
  ₹170 → ₹182; collection of 10 stories ₹246 → ₹321. The last one is above the ₹300 story limit, so the owner must
  OK the extra spend, make fewer stories, or raise the limit in Settings.
