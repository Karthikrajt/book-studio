# Tasks: Comic story books (Phase 22)

Built 2026-12-21 (owner approved "as planned"). Notes below say where the build differs from the plan.

- [x] T001 Core: `BookType.Comic`, `ComicScript`, `ComicRules` (panels, word limits by age, cast rules)
- [x] T002 Core: `ComicLayouts` and `BubblePlacer` (pure) with tests: reading order, no bubble over a speaker, text fitting
- [x] T003 Prompts: `comic.script`, `comic.page-picture`, `comic.panel-picture`, `comic.vision-check`, `comic.auto-redraw`, `comic.cover-art`; fake models answer them
- [x] T004 Generator: script and safety check before Gate 1, chart with the comic's cast, one picture per page, check, auto-redraw
- [x] T005 Imaging: `PanelCutter` (rows then columns) with tests on synthetic pages, including "not found"
- [x] T006 Layout: `ComicLetterer` (boxes, talk/think/shout bubbles, sound words, Tamil) and `ComicLayout` 8.5 × 11 colour with bleed, "Meet…", "The End", "Make your own comic"; Letter/A4 printables; print check
- [x] T007 Cost: `EstimateComicInr` (with and without hero pictures); Gate 1 estimate
- [x] T008 UI: New book "Comic story" with cast choice; Gate 1 script by page and panel; Gate 2 comic page editor (edit, move, tail, kind, layout, panel redraw, upload, lock); Settings
- [x] T009 Editions: translate bubbles and boxes, letter again, repaint cover title
- [x] T010 Listing and KDP pack: premium colour 8.5 × 11, comics category, AI disclosure; Etsy printable
- [x] T011 Whole comic through all three gates with fakes (both casts); docs, roadmap, flow picture

## Build notes

- Cast: `HeroPresence.None` means the comic's own original characters (no Dishu and Ruva, no brand reference
  pictures, not even on the cover). Dishu and Ruva comics use `EveryPage`.
- The script gives each bubble's speaker side (left, middle, right); the page prompt asks the AI to place the
  speakers there and the vision check confirms it. The app places bubbles from those sides (`BubblePlacer`).
- The panel layout comes from the script ("Layout: big-top" etc.). At Gate 2 the owner can switch a page to another
  layout with the same number of panels: free (the current picture is cut into its panels along the old layout and
  each is fitted into its new frame, `AssetOrigins.Cut`) or as a redraw of the whole page (one AI picture).
- Comic word limits per age band (panels, bubbles, words per bubble and per narration box) are in Settings → Book
  defaults (`BookDefaults.ComicLimits`); the script prompt and the word check use them.
- Bubbles are lettered as SVG in Nunito (fill-only text, the outline of sound words is drawn as offset copies) so
  the fonts stay embedded; Fredoka is not used inside comic pages.
- Gate 2: the bubble editor is free (no AI call); "What to redraw" picks the whole page or one panel (one AI
  picture either way, counts towards the page's 3 redraws).
- 2027-01-02: the words are no longer SVG text (Tamil letters were not joined); see `docs/PROJECT-NOTES.md`.
