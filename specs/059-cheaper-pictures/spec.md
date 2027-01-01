# Feature Specification: Cheaper pictures from a second drawing service (Phase 59)

**Feature folder**: `specs/059-cheaper-pictures`

**Created**: 2027-01-01, changed 2027-01-02 | **Status**: approved by the owner on 2027-01-02 and built. The owner compares the first
real pictures inside the app.

**Input** (the owner, 2027-01-01): use free and open-source AI as much as possible for books, with the words and prompts from OpenAI; then a suggestion to use
Nano Banana 2.1 for pictures ("Just check will it work out for us"); then the laptop's details. On 2027-01-02:
"Please plan for Google AI Studio and do it.. api key will setting page.. like open ai".

## In one line

OpenAI keeps writing and checking. The owner can choose Google's Nano Banana 2.1 to draw a book, which makes a story book clearly cheaper.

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

What the app estimates at Gate 1 (from a trial run on 2027-01-02; the real cost is in Money afterwards):

| Book | OpenAI | Nano Banana |
| --- | --- | --- |
| Picture story, finer pictures | ₹247 | ₹142 |
| Colouring with example, 30 pages | ₹196 | ₹212 |

So Google saves money on story books and comics. Colouring books are not cheaper there: their pages need Google's larger size to print sharp.

The words and the picture checks stay with OpenAI and cost the same as today.

## The comparison

The plan first had a test of 6 pages before any code. The owner chose to build at once, with the key in Settings, so the comparison happens in the app:
one story book drawn by Google, looked at in Gate 2 like any draft. OpenAI stays the default until the owner changes it.

## Vision check

**Vision check: ON COURSE**

- **Serves:** V4 (real books that sell): a book pays back its cost with fewer sales.
- **Helps:** about 40% off a picture story, at once, without waiting a day as with half-price pictures.
- **Watch:**
  - Same characters on every page is not certain. The first story book settles it, and the character check stays on.
  - Batch at ₹2.50 saves only about ₹3 a picture against the half price we have, so it is not in this phase.
  - Google's terms must allow our use: the studio is a tool for adults, but its books are for children. Read on 2027-01-02
    ([terms](https://ai.google.dev/terms)): the user must be an adult and the app must not be aimed at children. The studio fits. The children's app must never
    call Google; it only serves finished books.
- **Do next:** the owner enters the key, presses Test and makes one story book with Google.

## Requirements

- **FR-001** Settings → AI service can hold a Google key beside the OpenAI key, stored encrypted and never shown again.
- **FR-002** Gate 1 has the choice "Who draws the pictures": OpenAI or Nano Banana, with the estimate for each. OpenAI stays the default until the owner changes it.
- **FR-003** One book uses one drawing service from sample to cover, so that its look stays the same. Changing it at Gate 1 draws an existing sample page again.
- **FR-004** Same checks, redraw limits, gates, spending guards and `Cost` rows as today. Nothing moves to the dearer service by itself.
- **FR-005** Each picture records the service, model and prompt version that made it. AI-disclosure answers stay.
- **FR-006** When Google fails or its key is missing, the book stops and says why. It never goes to OpenAI by itself.
- **FR-007** A call that Google charges for without giving a picture keeps its `Cost` row.
- **FR-008** Other books and choices stay as they are.

## Done when

- One colouring book and one story book drawn by Nano Banana pass their checks and the owner is happy with the proof.
- The real cost on Money matches Google's bill within 10%.

## Not in this phase

Batch pictures at Google, drawing on the laptop, and moving the words or the checks away from OpenAI.
