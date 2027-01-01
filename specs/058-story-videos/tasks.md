# Tasks: Story videos (Phase 58)

Nothing starts before the owner approves the phase. Part 3 needs its own approval.

## Before building (no app code)

- [x] T001 The laptop's graphics card: 4 GB, too small for Wan 2.2 (2027-01-02)
- [ ] T002 One sample video from a finished book, made outside the app with one Wan clip and one ElevenLabs voice sample, for the owner to judge on the phone

## Pull request 1: the video

- [ ] T003 Tests, then `VideoRules`: suggested pages, never the last page, seconds a scene, word length, download only when approved
- [ ] T004 `BookVideo`, additive migration, old videos kept
- [ ] T005 `VideoMaker` with ffmpeg: still pictures, words, voice, closing picture; time and memory limits; a clear message when ffmpeg is missing
- [ ] T006 Background job: one at a time, never beside book making, alert when ready or failed
- [ ] T007 `ffmpeg` in `deploy/setup-vps.sh`; how to install it once on the live server, in `docs/DEPLOY.md`
- [ ] T008 Time and memory of a 45-second video on the server, written down here

## Pull request 2: the screen

- [ ] T009 "Make a video" on a story book after Gate 2; choose pages, shorten words
- [ ] T010 Record or upload a voice for each page; upload a clip for a page; limits and checks with tests
- [ ] T011 Preview, approve, download; words for the post, "made for kids" and "made with AI" answers
- [ ] T012 Phone and desktop check; docs, roadmap, vision check

## The owner, after it is live

- [ ] T013 Post the first 3 videos by hand and note the views and sales after two weeks

## Pull request 3: Wan clips (own approval)

- [ ] T014 Compare Wan versions on the same two pages: look, price, free quota, terms
- [ ] T015 `IVideoModel`, client, fake, key in Settings; constitution and `CLAUDE.md` amended
- [ ] T016 "Bring to life" with its price, spending guards, 3 tries, checks on frames; tests
