# Implementation Plan: Comic story books (Phase 22)

**Feature folder**: `specs/022-comic-story-books` | **Date**: 2026-12-21 | **Spec**: [spec.md](spec.md)

**Status**: Built 2026-12-21 (see build notes in tasks.md).

## Summary

Add `BookType.Comic` and run it through the picture-story pipeline (Phase 14): script at Gate 1, story picture chart,
one colour picture per page, vision check, cover, layout, Gate 2 editing, editions. New: a comic script format, a
panel cutter, app lettering (bubbles, boxes, sound words), comic page layouts and the "Make your own comic" page.
No new table, package, service or paid API.

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Status moves and gates | `BookStatusRules`, `BookWorkflow`, `Approval` | none |
| Script at Gate 1 | `story.write` step in `ColouringGenerator`, Gate 1 story view | new prompt `comic.script`; panels shown inside each page |
| Picture chart | `Asset` kind `StoryChart`, `BookVersion.StoryChartApprovedAt`, `story.chart` | chart lists the comic's cast |
| Cast choice | Phase 16 `HeroPresence` (`EveryPage` / `None`) | "Dishu and Ruva" = `EveryPage`; "Own characters" = new value `None` (not even on the cover); no new column |
| Paid pictures, limits, costs | `AiGateway`, `CostEstimator.EstimateStoryInr` | `EstimateComicInr` (hero pictures only with the Dishu and Ruva cast) |
| Page check | `story.vision-check` pattern in `PageChecker` | `comic.vision-check` also returns speaker places and empty areas per scene |
| Panel cutting | `StepSheet.Cut` (Phase 18) gutter finding | colour version that finds rows then columns |
| Layout and PDFs | `StoryBookLayout`, `PrintFormat`, Letter/A4 printables, `PrintChecker` | `ComicLayout` for 8.5 × 11 colour pages; rounded frames |
| Gate 2 editing | `DraftEditor` (redraw, upload, history, lock, text edit → `HumanEdit`) | bubble edit/move/tail, panel redraw, layout switch |
| Editions | Phase 14 US5 `story.translate` | translates bubbles and boxes |
| Fonts | Nunito, Fredoka, Noto Sans Tamil (embedded, SIL OFL) | none |

## New pieces

- **Core** `Comics/ComicScript` (pages → panels → scene, narration, bubbles {speaker, words, kind}, sound word),
  `ComicRules` (panels a page, word limits by age, cast rules, reading order), `ComicLayouts` (the fixed set:
  3 stacked, 1 big + 2, 2 × 2, 1 + 3, 2 panels, splash) and `BubblePlacer` (pure: empty areas + speaker sides →
  bubble boxes and tail points; text fitting with a minimum size).
- **Infrastructure** `Imaging/PanelCutter` (white-gutter rows and columns on the colour picture; reports "not
  found"), `Layout/ComicLetterer` (QuestPDF drawing of boxes, bubbles, thought and shout shapes, sound words),
  `Layout/ComicLayout` (frames, bleed, "Meet the characters", "Make your own comic").
- **Page data**: the page's panels, bubbles and placement live as JSON in `Page.Text` (`ComicPageSpec`), copied with
  every version, like `ActivitySpec`. A panel redrawn on its own is an `Asset` of new kind `ComicPanel` (stored as
  text), referenced from the JSON. No migration.
- **Settings**: comic pages default, ages, word limits, layouts switched on, printed words ("The End",
  "Make your own comic", "Meet the characters", "A Comic Story").

## Prompts (new rows, versioned, editable in Settings)

`comic.script`, `comic.page-picture`, `comic.panel-picture`, `comic.vision-check`, `comic.auto-redraw`,
`comic.cover-art`. Each asks for no letters inside pictures and plain white gutters; the cast line comes from the
cast choice.

## Database

None. `BookType.Comic` and `AssetKind.ComicPanel` are stored as text; cast uses the existing `HeroPresence` column with one new value, `None` (additive).

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Reuses the picture-story pipeline; new code only for script, cutting and lettering |
| II. Three gates | Unchanged status rules; script approved at Gate 1, chart before pictures, every page at Gate 2 |
| III. Spending | Paid calls only through `AiGateway`; estimate at Gate 1; edits, moves and layouts never call AI |
| IV. AI behind interfaces, prompts are data | Six new prompt rows; inside words lettered by the app (cover keeps the 1.1.0 exception) |
| V. Safe, original, disclosed | Script and picture checks; no owned characters in either cast; AI disclosure in the pack |
| VI. Configuration | Pages, ages, limits, layouts and printed words in Settings |
| VII. Secrets | Not touched |

## Risks

- **The picture model ignores the gutters.** Mitigation: the prompt names the exact layout; the cutter tolerates
  thin or off-white gutters; one automatic redraw; at Gate 2 the owner can switch the page to "splash" (one panel,
  free) or redraw single panels.
- **Bubbles over faces.** The check's empty-area answer places bubbles; the owner can move any bubble for free.
- **Tamil text is longer.** Fitting shrinks to 10 pt; beyond that the page is flagged with the bubble named.

## Pull requests

One pull request, as Phases 14–21, with one commit per part: Core script, rules, layouts and placer with tests;
prompts and generator; panel cutter; lettering and layout; New book, Gate 1, Gate 2 and Settings; editions,
listing and KDP pack; docs, roadmap and flow picture. Merged to `main` when CI is green (owner: "All push to main").
