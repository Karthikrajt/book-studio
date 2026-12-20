# Implementation Plan: Front and back covers (Phase 6, compact)

**Feature folder**: `specs/006-covers` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Status**: Approved 2026-12-20 (the owner asked to finish all remaining phases, in short), built

## Summary

Embed Noto Sans Tamil as the fallback font for every text style in ColouringBookLayout and offer Tamil as a book language.

## What is reused (no duplicates)

| Need | Reused | Change |
| --- | --- | --- |
| Cover layout | ColouringBookLayout.Front/FullFront/Back/FullBack | fallback font on every FontFamily |
| Languages | Core/Books/BookLanguages | Tamil offered |
| Cover options | DrawCoverOptionAsync, cover editor | unchanged |

## Constitution Check

| Principle | How this plan complies |
| --- | --- |
| I. Improve, never rebuild | Only the font list and the language list change |
| IV. Exact text by code | Tamil text is drawn by QuestPDF with an embedded font |
| VI. Configuration | Language list stays in Core, used by New idea and the prompts |

## Files

- `src/BookStudio.Infrastructure/Layout/ColouringBookLayout.cs`
- `src/BookStudio.Infrastructure/Layout/Fonts/NotoSansTamil-Regular.ttf`, `NotoSansTamil-Bold.ttf`, `OFL-NotoSansTamil.txt` (new)
- `src/BookStudio.Core/Books/BookLanguages.cs`, `src/BookStudio.Web/Components/Pages/Ideas/NewIdea.razor`
- Tests: `BrandCoverTests`, `BookLanguageTests`

## Database, API and UI changes

- **Database**: none.
- **API**: none.
- **UI**: New idea: Tamil in the language list; the hint says English is the default.

## Backward-compatibility risks

| Risk | Mitigation |
| --- | --- |
| English books change look | The fallback is only used for letters Fredoka and Nunito lack |
| Bigger PDFs | The Tamil font is embedded only when Tamil letters are used (subset) |

## Complexity Tracking

None.
