# Implementation Plan: Cheaper pictures from a second drawing service (Phase 59)

**Feature folder**: `specs/059-cheaper-pictures` | **Date**: 2027-01-02 | **Spec**: [spec.md](spec.md)

**Status**: approved 2027-01-02 and built in one pull request.

## Summary

A second class behind `IImageModel`. Everything around it stays: `AiGateway`, guards, checks, redraws and gates.

## What is reused

| Need | Reused |
| --- | --- |
| Drawing interface, what a model can do | `IImageModel`, `ImageCapabilities` |
| Limits, cost rows, estimates | `AiGateway`, `CostEstimator`, `ImageModelFacts` |
| Encrypted key, Settings page, "Test" button | `AiService`, `AiServiceTester` |
| Side-by-side judging | the picture test (`PictureCompare.razor`) |

## New pieces

- **Infrastructure `Ai/Google/GoogleImageClient`**: plain HTTP like `OpenAiClient`, no new package; both share the retries in `AiHttp`. Sends the prompt and up to 14 reference pictures, returns PNG, and
  works out the cost from the tokens that Google reports.
- **The choice**: `Books.DrawingService`, one additive migration; empty means OpenAI, so old books don't change. The gateway picks the client from the book.
- **Half-price pictures** stay an OpenAI choice only.
- **Settings → AI service**: Google key, model name, prices and "Use Google for new books".
- **`ColouringGenerator.DrawSampleAsync`**: draws only a missing sample page. "Try again" uses it too, so the page list that was paid for is kept.

## Risks

| Risk | What we do |
| --- | --- |
| Dishu and Ruva change between pages | The owner compares a first story book; the character check stays on every page |
| Google refuses a harmless children's picture | Shown like today's refusals, with the reason; no automatic paid switch |
| Prices change or the model is retired | Model and prices are settings; OpenAI stays ready |
| Print sharpness | 2K, as now; print checks stay on |

## Constitution Check

I: a new class behind an existing interface. II: gates unchanged. III: all calls through `AiGateway`, and the price is shown at Gate 1. IV: prompts stay in the
database; changed words for Nano Banana would be new prompt rows. V: same checks and disclosure. VI: model and prices are configuration. VII: key encrypted,
never logged. New paid service: named here with its reason, and approved by the owner before building.

## Pull request

One, because the owner asked for the whole phase at once: the client, the key in Settings, the choice and the docs.
