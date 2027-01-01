# Feature Specification: Cheaper pictures from a second drawing service (Phase 59)

**Feature folder**: `specs/059-cheaper-pictures`

**Created**: 2027-01-01, changed 2027-01-02 | **Status**: planned, waits for a small test and then the owner's approval. Nothing is built.

**Input** (the owner, 2027-01-01): use free and open-source AI as much as possible for books, with the words and prompts from OpenAI; then a suggestion to use
Nano Banana 2.1 for pictures ("Just check will it work out for us"); then the laptop's details.

## In one line

OpenAI keeps writing. A book's pictures can also be drawn by Google's Nano Banana 2.1, at less than half of today's price, if it draws Dishu and Ruva well.

## Why not the laptop

The plan first was to draw free on the owner's laptop. The laptop has an Intel i7-8750H (2018), 16 GB of memory and a 4 GB graphics card.

| Free model | Needs | On this laptop |
| --- | --- | --- |
| Wan 2.2, small model (videos) | [about 8 GB on the card](https://docs.comfy.org/tutorials/video/wan/wan2_2) | No |
| FLUX.2 klein 4B (pictures) | [about 6.2 GB on the card](https://localaimaster.com/tools/image-model-vram-calculator) in its compressed form | Does not fit. Drawing on the processor takes [minutes for one small picture](https://github.com/dorel14/klein-cpu), and keeping characters the same is not proven there |

Older, smaller models do fit, but they can't follow Dishu and Ruva's reference pictures as well. So the laptop is not used for drawing. A later computer with 12 GB or
more on its card could change this.

## Money (₹90 to a dollar, before tax; prices read 2027-01-01)

One 2K story picture with three reference pictures:

| Service | About |
| --- | --- |
| OpenAI, as used now (the app's own estimate) | ₹11 |
| OpenAI at half price (built already) | ₹6 |
| Nano Banana 2.1 ([$0.0504](https://aistudio.google.com/docs/pricing) plus references) | ₹5 |
| Nano Banana 2.1, batch | ₹2.50 |

The words and the picture checks stay with OpenAI and cost the same as today.

## The test comes first

6 pages from books the studio already made (3 colouring, 3 story pages with Dishu and Ruva), drawn by Nano Banana 2.1 and put beside the OpenAI pictures.
Cost: about ₹30. The phase goes on only if the owner would sell the new pictures.

## Vision check

**Vision check: ON COURSE, if the test passes**

- **Serves:** V4 (real books that sell): a book pays back its cost with fewer sales.
- **Helps:** about half off the pictures at once, without waiting a day as with half-price pictures.
- **Watch:**
  - Same characters on every page is not certain. The test settles it.
  - Batch at ₹2.50 saves only about ₹3 a picture against the half price we have, so it is not in this phase.
  - Google's terms must allow our use: the studio is a tool for adults, but its books are for children. Read the current terms before building.
- **Do next:** the 6-page test.

## Requirements

- **FR-001** Settings → AI service can hold a Google key beside the OpenAI key, stored encrypted and never shown again.
- **FR-002** Gate 1 has the choice "Who draws the pictures": OpenAI or Nano Banana, with the estimate for each. OpenAI stays the default until the owner changes it.
- **FR-003** One book uses one drawing service from sample to cover, so that its look stays the same.
- **FR-004** Same checks, redraw limits, gates, spending guards and `Cost` rows as today. Nothing moves to the dearer service by itself.
- **FR-005** Each picture records the service, model and prompt version that made it. AI-disclosure answers stay.
- **FR-006** Other books and choices stay as they are.

## Done when

- One colouring book and one story book drawn by Nano Banana pass their checks and the owner is happy with the proof.
- The real cost on Money matches Google's bill within 10%.

## Not in this phase

Batch pictures at Google, drawing on the laptop, and moving the words or the checks away from OpenAI.
