# Book Studio design system

The December 2026 redesign (Phase 13, [`specs/013-ui-redesign`](../specs/013-ui-redesign/spec.md)). Everything here
lives in `src/BookStudio.Web/wwwroot/app.css` (tokens at the top) and `Components/Shared`.

## Principles

1. **Quiet by default.** Neutral surfaces, one primary colour, colour only for meaning (status, errors).
2. **Always say what is happening.** Every async step shows a skeleton, a spinner with words, or a stage list.
3. **One primary action per screen**, at the bottom on phones (`.action-bar`), top right on desktop.
4. **Real numbers only.** Progress comes from stored data (pages drawn, files laid out), never a made-up percentage.

## Tokens

| Group | Tokens |
| --- | --- |
| Surfaces | `--background #F7F7FA`, `--surface #FFF`, `--surface-soft #F3F3F7`, `--surface-sunken #ECECF2`, `--border #E4E4EC`, `--border-strong #D2D2DD` |
| Text | `--text #16151F`, `--muted #5B5970`, `--subtle #6B6980` |
| Brand | `--primary #4F3BD1`, `--primary-hover #3E2DB0`, `--primary-tint #EEEBFD`, `--primary-line #D6D0FA`, `--sun #FFC845` |
| Status | `--ok-*`, `--warn-*`, `--bad-*`, `--info-*`, `--idle-*` (each `-bg`, `-text`, `-solid`) |
| Radius | `--radius-xs 6`, `-sm 8`, `-md 10` (buttons, inputs), `-lg 14` (cards), `-xl 18` (dialogs) |
| Shadow | `--shadow-sm`, `--shadow` (cards), `--shadow-lift` (hover, floating bars, dialogs) |
| Spacing | `--space-1` 4 · `-2` 8 · `-3` 12 · `-4` 16 · `-5` 20 · `-6` 24 · `-8` 32 · `-10` 40 |
| Controls | `--control-height` 44 px, 48 px on touch screens and phones |
| Pages | `--page-ratio 8.5 / 11` (the printed trim) for every page and cover picture |

## Type

Inter everywhere (400, 500, 600, 700). Page title 24 px (28 px on desktop), card title 16–17 px, body 15 px, small
13 px, labels 14 px semibold. Fredoka 600 only for the "Book Studio" word.

## Components

| Component | Use |
| --- | --- |
| `.button` | Primary action. Variants: `.button-secondary`, `.button-ghost`, `.button-danger`, `.button-danger-solid`; sizes `.button-small`, `.button-wide`. Add `aria-busy="true"` while its action runs: it shows a spinner and stops clicks. |
| `ConfirmButton` | Any destructive action (reject, retire, store rejected): asks in the page first. |
| `.field` + `.field-hint` | Label, control and help text. `.checkbox` for a tick box, `.mode-switch` for a segmented choice, `.upload` for a file picker. |
| `.card`, `.card-soft`, `.card-head` | Sections. |
| `.chip-*`, `StatusChip` | Status. |
| `.tabs` / `.tab` | Filters. |
| `Notice` | Error (with optional "Try again") and success messages. |
| `EmptyState` | Nothing here yet: icon, title, text, next action. |
| `Skeleton` | Loading a screen (`page`), a page grid (`pages`) or text (`lines`). |
| `.spinner` | A small running indicator next to words. |
| `Icon` | The icon set in `Icons.cs`. Icon-only buttons need an `aria-label`. |
| `PageHeader` | Back link, eyebrow, title, description, meta and actions for every screen. |

### Generation workflow (Phase 5)

| Component | Use |
| --- | --- |
| `JourneyStepper` | The book's seven steps (Idea, Plan, Drawings, Pages, Cover, Listing, Publish) from `Core/Books/BookJourney`: done ✓, working (spinner), your turn, stopped ✕, not yet. Finished and open steps are links. On every book screen. |
| `BookActivityCard` + `StageTracker` | What runs in the background, stage by stage, from `Core/Books/BookActivity`. Real counts only (pages drawn, pages redrawn); a stop shows the reason and "Try again" (the same resume action as the book page). |
| `PageSheet` + `PictureStates` | One page picture at the 8.5 × 11 shape: ready, drawing (skeleton, only the page being drawn now), waiting to draw, redrawing (old picture dimmed), waiting to redraw. |
| `ImagePreview` | Full-size picture over the page with Download; closes with ✕, the backdrop or Escape. |

The page editor stays on the page after "Redraw this page now", shows "Generating your illustration…" with the
current stage, and swaps in the new drawing (green outline, "Your new drawing is ready") as soon as it is saved.

### Cover designer (Phase 6)

- `CoverEditor.razor` shows the cover at its printed shape (`.cover-stage`, `--page-ratio`), with Front, Back and
  Full spread views (`.spread`, aspect 17.6 / 11.25 for the 8.5 × 11 in KDP wrap).
- Controls are numbered sections (`.section-num`): front cover words, front picture, colour, back cover, KDP cover
  check, logo. A cover picture that is still being painted shows a `.pick-pending` tile.
- The save button names the state: "Save cover", or "(no changes)" when nothing changed.

### Errors and edge states (Phase 7)

- `MainLayout` wraps every screen in an `ErrorBoundary`. An unexpected crash shows an `.error-card` with Try again and
  Go to Today; moving to another screen clears it.
- `StudioPage.ActAsync` logs unexpected exceptions and shows a plain message; the owner's input stays on screen.
- The not-found page uses the same `.error-card` with an `EmptyState`.
- Anything absolutely positioned (such as `.sr-only` text) inside a scrolling strip needs a positioned parent, or the
  phone page scrolls sideways. `.journey` and `.journey-step` are `position: relative` for this reason.

### Checking a change

Check each changed screen at 390, 820 and 1280 px and confirm `document.documentElement.scrollWidth` equals the
window width (no sideways scrolling).
