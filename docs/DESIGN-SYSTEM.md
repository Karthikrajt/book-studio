# Book Studio design system

The studio wears the same style as the shop's admin portal (`ecommerce/web/src/admin/admin.css`) in its own colours, so the owner sees at
once which of the two is open ([`specs/046-studio-look`](../specs/046-studio-look/spec.md)). The components come from the redesign of
Phase 13 ([`specs/013-ui-redesign`](../specs/013-ui-redesign/spec.md)). Everything here lives in
`src/BookStudio.Web/wwwroot/app.css` (tokens at the top) and `Components/Shared`.

## Principles

1. **Colour says where you are.** Violet for every main button; each part of the studio has one colour of its own; status colours mean status.
2. **Always say what is happening.** Every async step shows a skeleton, a spinner with words, or a stage list.
3. **One primary action per screen**, at the bottom on phones (`.action-bar`), top right on desktop.
4. **Real numbers only.** Progress comes from stored data (pages drawn, files laid out), never a made-up percentage.

## Tokens

| Group | Tokens |
| --- | --- |
| Surfaces | `--background #F1EBFB`, `--surface #FFF`, `--surface-soft #F8F4FE`, `--surface-sunken #E7DDF7`, `--border #E2D7F4`, `--border-strong #C6B5E4`, `--field-line #9682B8`, `--wall #34185F` (sidebar) |
| Text | `--text #2A1650`, `--muted #5B4B7C`, `--subtle #66568A` |
| Brand | `--primary #6B3CC4`, `--primary-hover #51299C`, `--primary-edge #45217F`, `--primary-tint #ECE3FC`, `--primary-line #CFBCF0`, `--mint #86E0C8`, `--sun #FFC845` |
| Part of the studio | `--area` and `--on-area` (the text on it), set by `data-area`: today mint, ideas orange, books violet, calendar pink, money green, settings blue |
| Status | `--ok-*`, `--warn-*`, `--bad-*`, `--info-*`, `--idle-*` (`-bg`, `-text`; most also `-solid`) |
| Radius | `--radius-xs 8`, `-sm 12`, `-md 14` (inputs), `-lg 20` (cards), `-xl 26` (dialogs); buttons 16 |
| Shadow | Cards lie flat. `--shadow-lift` only for what floats (action bar, dialogs) |
| Spacing | `--space-1` 4 · `-2` 8 · `-3` 12 · `-4` 16 · `-5` 20 · `-6` 24 · `-8` 32 · `-10` 40 |
| Controls | `--control-height` 46 px, 48 px on touch screens and phones |
| Pages | `--page-ratio 8.5 / 11` (the printed trim) for every page and cover picture |

## Type

Fredoka (600) for titles, buttons, labels and menus; Nunito (500 to 800) for everything else. Page title 30 px (36 px on desktop), card title
21 px, body 16 px, small 14 px, never under 13 px except on tiny picture tags.

## Components

| Component | Use |
| --- | --- |
| `.button` | Primary action, a toy block that goes down when pressed. Variants: `.button-secondary`, `.button-soft` (the next ones in a list whose first is primary), `.button-ghost`, `.button-danger`, `.button-danger-solid`; sizes `.button-small`, `.button-wide`. Add `aria-busy="true"` while its action runs: it shows a spinner and stops clicks. |
| `ConfirmButton` | Any destructive action (reject, retire, store rejected): asks in the page first. |
| `.field` + `.field-hint` | Label, control and help text. `.checkbox` for a tick box, `.mode-switch` for a segmented choice, `.upload` for a file picker. |
| `.card`, `.card-soft`, `.card-head` | Sections. |
| `.chip-*`, `StatusChip` | Status. |
| `.tabs` / `.tab` | Filters, and the neighbours of a page (`NavItem.Pages`). The chosen one has the colour of its part. |
| `.jobs` / `.job` + `.tile` | Rows that lead somewhere: a coloured tile with an icon, a name, a short line. Used on Ideas and Settings. |
| `.kinds` / `.kind` + `BookKindPicture` | Choose one kind of book: a tile with a small page of it and its name; the chosen one is mint with a tick. Used on New book. The list is in `BookKinds`. |
| `FilterSelect`, `.library-search` / `.filters`, `.list-tight` | A search with every filter in sight, mint when one is used, and a list with low rows. Used on the three libraries. |
| `Ui.JobText` + `Ui.JobChip`, `.sale-row` | One sale in a store: cover, title, and how it stands in plain words with its colour. Never show a `PublishJobStatus` itself. `Ui.NeedsOwner` says which ones wait for the owner. |
| `.month`, `Ui.Balance` | The one large figure of Money with what it is made of beside it. A loss has the minus in front of the ₹. |
| `.folds` / `.fold` + `.fold-note` | What is looked up now and then: closed cards, each with a short word about what is in it. Used on the book page. |
| `.next-card-yours` | The one thing that waits for the owner. Without it the card only says what the app is doing. |
| `.front` | The greeting at the top of Today, kept low so that the waiting books start on the first screen. |
| `KeyFacts` | Three numbers side by side at the top of the approval pages. Amber when the owner should look first. |
| `DecisionBar` and `ChangeIt` | The bottom bar of the three approval pages: "Change it" beside the one main button. "Change it" opens one card with every way to change or reject. |
| `.decide` | A book waiting for the owner: cover, which decision, and a button that says what to do (`Ui.Decision`). |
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
