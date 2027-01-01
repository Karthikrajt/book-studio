# Feature Specification: Pictures drawn free on the owner's laptop (Phase 59)

**Feature folder**: `specs/059-laptop-pictures`

**Created**: 2027-01-01 | **Status**: planned, waits for the laptop trial and then the owner's approval. Nothing is built.

**Input** (the owner, 2027-01-01): "If it is open source, plan to use it free as much as we can for creating books. Let the prompt or story text be in
OpenAI, and the other details use the laptop."

## In one line

OpenAI writes the story and the picture prompts. The laptop draws the pages with a free model. The studio checks them and makes the book as today.

## Who does what

| Step | Where | Cost |
| --- | --- | --- |
| Story, page list, picture prompts, listing words | OpenAI | a few rupees |
| Page pictures and their redraws | **Laptop** | free, plus electricity |
| Sample, story chart and cover | OpenAI at first, because buyers see the cover first | as today |
| Picture checks (safety, right characters) | OpenAI | as today |
| Layout, PDF, print checks, store files | our server | free |
| Moving clips for videos ([Phase 58](../058-story-videos/spec.md)) | laptop, if its graphics card is strong enough | free |

## Which free model

**Wan 2.2 makes videos, so it is not the one for book pages.** For still pictures the first choice is **FLUX.2 klein 4B**:

- Its licence is [Apache 2.0, with commercial use allowed](https://huggingface.co/black-forest-labs/FLUX.2-klein-4B), so pictures can go into books we sell.
- It accepts reference pictures, which Dishu, Ruva and the other characters need to look the same on every page.
- It is small. Its bigger sister, klein 9B, is for non-commercial use only and must not be used.

| The laptop has | What to expect at about 1 megapixel |
| --- | --- |
| NVIDIA card, 8 GB or more | Should fit in a [compressed form](https://localaimaster.com/tools/image-model-vram-calculator). A 12 GB RTX 3060 took [about 7 seconds a picture](https://insiderllm.com/guides/flux-locally-complete-guide/); 8 GB will be slower |
| NVIDIA card, 4 to 6 GB | Tight. Needs the trial |
| No NVIDIA card, 16 GB memory | Possible but slow. One project took [5 to 8 minutes for a 576 × 1024 picture](https://github.com/dorel14/klein-cpu) on a small 2-processor machine. It does not mention reference pictures, so books with Dishu and Ruva are not proven this way |

Most guides advise 32 GB of ordinary memory, so 16 GB also needs the trial.

## The trial comes first

Nothing is built until the laptop has drawn real pages. Six pictures, made by hand with prompts from books the studio already made: 3 colouring pages and 3
story pages with Dishu and Ruva. They are put beside the OpenAI pictures of the same pages. The phase goes on only if the owner would sell the laptop's pictures.

## Money (estimates from `docs/AI-AND-STORES.md` and Phase 36)

| 16-page story book | AI cost |
| --- | --- |
| Today | about ₹182 |
| Half-price pictures (built already) | about ₹111 |
| Page pictures on the laptop | about ₹39 |

Books with finer pictures cost more today, so they would save more.

## Vision check

**Vision check: ON COURSE, if the trial passes**

- **Serves:** V4 (real books that sell): a book pays back its cost with fewer sales.
- **Helps:** about ₹143 less for each story book, and redraws are free.
- **Watch:**
  - Free pictures that look worse would sell fewer books. One sale lost costs more than the AI saved. The trial settles this.
  - It adds handwork: the laptop must be on, awake and connected while it draws.
  - Sharpness: story pages are now drawn at 2048 pixels. The laptop may only manage 1024, which prints at about 117 DPI, and would need enlarging.
- **Do next:** find out which graphics card the laptop has, then run the trial.

## Requirements

- **FR-001** Gate 1 has the choice "Who draws the pages": OpenAI, OpenAI at half price, or My laptop. OpenAI stays the default.
- **FR-002** With My laptop, the page orders wait in a list. The laptop fetches them when it is on, draws them and sends them back, without a tap.
- **FR-003** Every picture goes through the same checks and gates as an OpenAI picture. One automatic redraw, as today.
- **FR-004** If the laptop is off, the book waits and Today says so after 24 hours. The app never switches to paid pictures by itself: the owner can choose
  "Draw the rest with OpenAI", with the price shown.
- **FR-005** The laptop connects to the studio, never the other way round. It has its own key, which the owner makes and can cancel in Settings. The key can
  only fetch picture orders and hand in pictures.
- **FR-006** Each picture records the model and prompt version that made it, and the book keeps its AI-disclosure answers.
- **FR-007** Only models whose licence allows commercial use are on the app's list.
- **FR-008** Other books and the other two choices stay exactly as they are.

## Done when

- One whole colouring book and one story book are drawn on the laptop, pass their checks, and the owner is happy with a printed or on-screen proof.
- A restart of the laptop or the studio never loses a picture or draws it twice (tests).

## Not in this phase

Writing stories on the laptop, collections, comics, sheets of small pictures, and drawing the cover on the laptop.
