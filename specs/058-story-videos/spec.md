# Feature Specification: Story videos (Phase 58)

**Feature folder**: `specs/058-story-videos`

**Created**: 2027-01-01 | **Status**: planned, waits for the owner's approval. Nothing is built.

**Input** (the owner, 2027-01-01): "Can we able to use Wan 2.2", then "Go ahead plan. But it is open-source. How can we use it? I have a laptop with 16 RAM."

## In one line

A finished story book becomes a short upright video for Instagram and YouTube Shorts: its own pictures moving gently, its words on the screen and a
real voice. Wan 2.2 can bring a few of the pictures to life.

## Where Wan 2.2 can run

Wan 2.2 is open source (Apache 2.0): free to download and use, also for business. The computer that runs it is the cost. What counts is the **graphics
card's own memory**, not the laptop's 16 GB of ordinary memory.

| Where | Works? | Cost |
| --- | --- | --- |
| Our server (2 processors, 4 GB, no graphics card) | No | – |
| Laptop with an NVIDIA card of 8 GB or more | Yes, the small model (5B). One tester's 8 GB card took [about 11 minutes for a 5-second 720p clip](https://www.alexanderharte.com/wan-2-2-comfyui-guide/), on a computer with 30 GB of memory. 16 GB may be tight | Free, plus electricity |
| Laptop with a smaller NVIDIA card (4 to 6 GB) | Not proven. Small, short clips at best | Free |
| Laptop without an NVIDIA card | Not practical: [many minutes to hours a clip, with 32 GB or more advised](https://localaimaster.com/blog/local-text-to-video-low-vram) | – |
| Kaggle's free graphics cards | Not for regular work: its staff are reported to say that [image generation services are not a fit](https://dev.to/furkangozukara/free-gpu-for-comfyui-on-kaggle-2026-rules-setup-speeds-3jk4) for the free computers | Free |
| Alibaba Cloud | Yes, nothing to install | [$0.036 a second at 720p](https://www.alibabacloud.com/help/en/model-studio/wan2-2-i2v-flash): about ₹16 for a 5-second clip. New accounts get [some free use for 90 days](https://www.alibabacloud.com/help/en/model-studio/new-free-quota); how much for this model is not confirmed |

**To find the card on Windows:** press Ctrl + Shift + Esc, open Performance, choose GPU, and read the name and "Dedicated GPU memory".

So the plan does not depend on Wan 2.2. The app makes the whole video without it, and clips from any of these places can be added.

## The video

- Upright, 1080 × 1920, 30 to 45 seconds: the cover, 5 or 6 pages, then the cover again with "Read the whole story" and the shop's address. It
  is a taste of the book, so it does not give the ending away.
- Story pictures are square. Each sits in the middle with a soft, blurred copy behind it, and zooms or slides slowly.
- The page's short words are printed by the app, never by AI.
- The voice is a recording made on the phone by the owner or another adult, one page at a time. No voice is also possible.
- No music in the first version: a track needs rights that hold on both platforms.

## Vision check

**Vision check: ON COURSE**

- **Serves:** V3 (stories become videos), the only part of the vision with nothing built.
- **Helps:** buyers can find a book through a video, which V4 asks for, from pictures already paid for.
- **Watch:**
  - Whether a video sells books is a guess. The first few posted by hand will show it.
  - It is an advert, not ad income. [YouTube's rules](https://support.google.com/youtube/answer/1311392?hl=en-IN) refuse ad money to slideshows with little
    story and to mass-produced AI videos, and low-quality children's videos can harm a channel. So: few videos, a real voice, each checked.
  - Wan can bend a character's face or hands. Every clip is looked at, and the still picture is always there to go back to.
- **Do next:** one real video from one finished book, judged on the phone by the owner.

## Money (estimates, ₹90 to a dollar, before tax)

| Video | Cost |
| --- | --- |
| Moving pictures, own voice | ₹0 |
| With 2 Wan clips from Alibaba Cloud (10 seconds) | about ₹32 |
| With all 6 pages as Wan clips (30 seconds) | about ₹97 |
| With clips made on the laptop | ₹0 |

Paid clips count towards the book's ₹300 limit and the monthly limit. Above the book's limit, the owner is asked first.

## Requirements

- **FR-001** "Make a video" is on the page of a picture story book once its draft is approved (Gate 2). Other book types come later.
- **FR-002** The app suggests the cover and 5 or 6 pages, never the last one. The owner can change the pages and shorten the words.
- **FR-003** The owner records or uploads a voice for each page. A page stays on screen as long as its voice, or at least 4 seconds.
- **FR-004** The owner can upload a clip (MP4) for a page in place of the still picture. It is cut or held to fit, and its own sound is removed.
- **FR-005** The video is made in the background, one at a time, and never while a book is being made. A failure alerts the owner and leaves the book as it was.
- **FR-006** The owner watches the video and approves it, or changes it. Download appears only after approval. Every change needs a new approval.
- **FR-007** With the video come ready words for the post and the answers to "made for kids" and "made with AI".
- **FR-008** Old videos are kept when a new one is made. Nothing about the book, its gates or its stores changes.
- **FR-009** (part 3 only) "Bring to life" makes one Wan clip for a page. The cost is shown first, it passes the spending guards, and a page gets 3 tries at most.
- **FR-010** (part 3 only) A clip made by AI is checked on a few of its frames with the same safety and character checks as a picture.

## Done when

- One real book gives a video that the owner is happy to post.
- A 45-second video takes under 10 minutes on the server, and the studio and shop stay usable meanwhile.
- No video can be downloaded without approval, and no paid clip can pass a limit (tests).

## Not in this phase

- **Posting by itself** to Instagram and YouTube. Both have official ways to do it, but they need accounts, permissions and the owner's approval of that
  plan. Until then the owner posts the downloaded video from the phone.
- Full-length story videos, other book types, music, AI voices, and running Wan 2.2 on the server.
