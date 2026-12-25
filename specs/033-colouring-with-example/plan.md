# Implementation Plan: Colouring books with a coloured example

**Status**: Approved with the spec on 25 December 2026. Built in one pull request instead of the two in the plan, so that a
half-finished kind of book never goes live.

## How a page is made

1. The AI draws one square flat-colour picture with black outlines (`example.picture`). It is kept as the asset's raw file.
2. `ColourTrace.Lines` keeps the dark outlines, removes specks and hollows out black shapes. This is the asset's page file.
3. `ColourTrace.Check` looks for colour edges without an outline and for dense black areas.
4. `ColourGuide.From` reads the main colours when the book is laid out.

## What is reused

| Need | Reused | Change |
| --- | --- | --- |
| Page plan, look of the book, redraws, cover, listing | `ColouringGenerator` | own prompts for this kind |
| Print files | `ColouringBookLayout` | example pages, colour guide, "draw your own" pages |
| Page and cover checks | `PrintChecker`, `PageChecker` | page count and spine of this kind |
| Profit | `SaleProfit`, `bookstudio.json` | KDP's standard colour price from 72 pages |

## Database

None. Book types are stored as text, and the coloured picture is the raw file that was already kept.

## Constitution check

| Principle | How |
| --- | --- |
| I | Extends the colouring book code; two small new classes |
| II | Gates unchanged |
| III | Same guarded calls; one drawing for each page |
| IV | Prompts are data; every picture is checked |
| V | New characters only: in the plan, the drawing and the check |
| VI | Prices, printing costs, colour names and printed words are settings |

## Risks

| Risk | Mitigation |
| --- | --- |
| The AI leaves out outlines or shades the hair | Checked by the app, drawn again once, then flagged at Gate 2 |
| Books shorter than 72 pages print at the premium price | New book says from how many pictures it gets cheaper; Gate 1 shows the profit |
