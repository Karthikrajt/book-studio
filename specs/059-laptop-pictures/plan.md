# Implementation Plan: Pictures drawn free on the laptop (Phase 59)

**Feature folder**: `specs/059-laptop-pictures` | **Date**: 2027-01-01 | **Spec**: [spec.md](spec.md)

**Status**: waits for the trial, then the owner's approval. Details may change with what the trial shows.

## Summary

Phase 36 already lets a book wait for pictures that were ordered: `PictureOrder`, `OrderAsync`, `CheckOrderAsync`, `CollectAsync`, and the job that starts
the book again. The laptop becomes a second place that fills such orders, at a price of ₹0.

```mermaid
flowchart LR
    O[OpenAI<br/>story and prompts] --> S[Studio<br/>waiting orders]
    S -- laptop asks for work --> L[Laptop<br/>FLUX.2 klein 4B]
    L -- finished pictures --> S
    S --> C[Checks and Gate 2]
```

## What is reused

| Need | Reused |
| --- | --- |
| Orders that wait, resume after a restart, never done twice | `PictureOrder`, `AiGateway.OvernightAsync`, `PictureOrders`, `PictureJobs` |
| Drawing interface | `IImageModel` |
| Checks, redraws, gates, layout | unchanged |
| News | `Alert` |

## New pieces

- **Core and Infrastructure**: `LaptopImageModel : IImageModel`, whose orders wait in the database with their prompt, size and reference pictures. The gateway picks
  it from the book's choice. A late order alerts the owner and never falls back to paid drawing (today's half-price path does, so this path differs).
- **Web**: three small endpoints (next order, hand in a picture, can't draw), only for the laptop's key. The key is stored as a hash. Pictures are size-limited, read and
  written again as PNG by the app before use. Settings → AI service gets the part "My laptop": make or cancel a key, last seen, pictures drawn.
- **Laptop**: [ComfyUI](https://github.com/comfyanonymous/ComfyUI), a free program that runs the model, and a small helper script kept in `tools/laptop/`. It asks the
  studio for work, hands it to ComfyUI on the same laptop and sends the picture back. ComfyUI is never open to the internet.
- **Database**: one additive migration: the choice on `Books`, and the order's request and result on `PictureOrders`.
- **Prompts**: the stored prompts are used as they are. If the trial shows that the free model needs other words, they become new prompt rows, not code.

## Risks

| Risk | What we do |
| --- | --- |
| Pictures are not good enough | Trial first; OpenAI stays the default |
| Dishu and Ruva change from page to page | 3 of the 6 trial pictures test this, with their locked reference pictures |
| Too few pixels for print | Try 1536 and 2048 in the trial, then a free enlarger with a checked licence; print checks stay on |
| Laptop overheats or sleeps | One picture at a time; the helper carries on where it stopped |
| Someone gets the laptop's key | It can only fetch orders and hand in pictures; the owner cancels it in Settings |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Extends the waiting orders of Phase 36. ComfyUI runs on the laptop, not on the server |
| II. Three gates | Unchanged |
| III. Spending | Orders still go through `AiGateway` with a ₹0 `Cost` row; a switch to paid pictures is the owner's tap |
| IV. AI behind interfaces | A new class behind `IImageModel`, with a fake laptop in tests |
| V. Safe, original, disclosed | Same checks before Gate 2, same disclosure, commercial licence only |
| VI. Configuration | Model, sizes and waiting time are settings |
| VII. Secrets | The key is shown once and stored as a hash |

## Pull requests

1. **Orders for the laptop**: model class, endpoints, key, tests with a fake laptop. Not visible yet.
2. **The choice**: Gate 1, Settings, Today, and the laptop helper with step-by-step set-up for Windows.
