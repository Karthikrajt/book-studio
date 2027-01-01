# Implementation Plan: Story videos (Phase 58)

**Feature folder**: `specs/058-story-videos` | **Date**: 2027-01-01 | **Spec**: [spec.md](spec.md)

**Status**: waits for the owner's approval.

## Summary

The worker builds the video with **ffmpeg** from files the app already has. Wan 2.2 is an extra: first as a clip the owner uploads, then, in a part with
its own approval, as a paid call to fal.

**Tried on 2027-01-01** in a cloud container held to 2 processors: 5 seconds of 1080 × 1920 video from one square picture, with zoom and blurred
background, took 4 seconds and 510 MB of memory. The server's processors may be slower, and it has 4 GB for everything, so part 1 measures it there.

## What is reused

| Need | Reused |
| --- | --- |
| Pictures and words | the book's current version: `Page`, `Asset` |
| Files | `IFileStore` |
| Background work, one job per book | Hangfire, `BookJobs`, `BookJobLock` |
| News when it is ready or failed | `Alert` and its notifications |
| Paid clips (part 3) | `AiGateway` (limits, `Cost` rows), `PromptTemplate`, encrypted keys in Settings |
| Checking clips (part 3) | `IVisionModel` and the picture checks |

## New pieces

- **Core `Videos/`**: `BookVideo` (book, version, status Making, Ready, Approved or Failed, scenes, file, who approved and when) and `VideoRules` (pages
  suggested, seconds a scene, word length, when download is allowed).
- **Infrastructure `Videos/VideoMaker`**: writes the words as pictures with the app's own fonts, runs ffmpeg with a list of arguments (never a shell line), with a time
  limit and low priority. Uploaded sound and clips are limited in size and length, checked with ffprobe and re-encoded before use.
- **Web**: a page "Video" under the book: pages, voice, preview, approve, download. Recording uses the phone's browser.
- **Database**: one additive migration, table `BookVideos`; the scenes are JSON in it. No existing table changes.
- **Server**: the Ubuntu package `ffmpeg`, added to `deploy/setup-vps.sh`. A deploy doesn't run that script, so it must be installed once on the live server. Until
  then the page says that videos are not set up.

**Why ffmpeg:** it is the standard free tool for this, and runs as a separate program. Ubuntu's build is under the GPL, which is fine for a program that we
run and don't hand out.

## Part 3: clips from fal

- `IVideoModel` in Core (start from a picture, ask whether it is ready, fetch it), a client in Infrastructure and a fake for tests. It is the fourth model interface, so
  the constitution's principle IV and `CLAUDE.md` are amended in the same pull request.
- Compare Wan 2.2 Turbo on fal with Alibaba Cloud's `wan2.2-i2v-flash` on the same two pages before choosing one.
- An ElevenLabs voice, if the owner chooses it, is another paid service and goes through the same guards.
- The prompt `video.bring-to-life` allows only small movements (blink, wave, wind) and no new things in the picture.
- Before building: check that the service accepts the owner's card, and what its terms say about the pictures sent to it.

## Risks

| Risk | What we do |
| --- | --- |
| Making a video slows the studio and the shop | One at a time, low priority, a memory limit, and a measurement on the server before part 2 |
| The server's 50 GB disk fills up | Size limits; working files are deleted; the screen shows the size of each video |
| Backups grow | Decide in part 1 whether videos are backed up or can be made again from their scenes |
| A clip service is down or dearer | Nothing waits for it: still pictures always work |
| A harmful uploaded file | Signed-in accounts only, size and length limits, re-encoded before use |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Uses the book's pictures, jobs and files; one new table; one new program, explained above |
| II. Three gates | Unchanged. Only after Gate 2, and a video has its own approval before download. Nothing is posted by the app |
| III. Spending | Parts 1 and 2 cost ₹0. Part 3 goes through `AiGateway` |
| IV. AI behind interfaces, prompts are data | Part 3 adds `IVideoModel` and one prompt row, with the amendment above. Words are printed by the app |
| V. Safe, original, disclosed | Pictures have passed their checks; AI clips are checked on their frames; the AI answers come with the video |
| VI. Configuration | Seconds, number of pages and the closing words are in Settings |
| VII. Secrets | Part 3's key is stored encrypted, like the others |

## Pull requests

1. **The video**: rules, table, maker, tests. Measured on the server.
2. **The screen**: pages, voice, own clips, preview, approval, download. After it, the owner makes and posts the first videos.
3. **Wan clips at fal**: only after the owner has seen the first videos and approves this part.
