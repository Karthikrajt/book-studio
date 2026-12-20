# UI/UX redesign – Phase 1 analysis (December 2026)

The owner asked for a complete, professional redesign of the Book Studio web app, in eight phases, without
changing business logic, backend contracts or AI costs. This report is Phase 1: what exists, what is wrong with it,
and the plan. The spec, plan and tasks are in [`specs/013-ui-redesign`](../../specs/013-ui-redesign/spec.md).

## 1. Architecture of the UI today

- **Blazor Web App, interactive server** (`src/BookStudio.Web`). Pages are `.razor` components under
  `Components/Pages`; sign-in pages run as plain server-rendered forms (`Components/Account`).
- **No API layer between UI and logic.** Pages inherit `StudioPage`, which gives each load or click its own DI scope
  (`QueryAsync` for reads, `ActAsync` for actions with `Busy`, `Error` and `Message`) and `PollWhile` for refreshing
  while background jobs run. Actions call Infrastructure services directly: `BookWorkflow` (gates, redo, reject,
  resume), `DraftEditor` (page and cover edits, redraws, uploads, locks), `QualityReporter`, `Publisher`,
  `CostEstimator`, the settings stores and so on. These calls are the "API contracts" that the redesign keeps.
- **Background work** runs in the Worker (Hangfire): page list, drawings, checks, layout, listing text, publishing.
  The UI learns about it only from the database: `Book.Status`, `Book.StatusNote`, the pages of the current
  `BookVersion` (has an image, `RedoRequested`, checks) and the version's PDF paths. There is no push channel; pages
  poll every 4–6 seconds.
- **Styling**: one global stylesheet `wwwroot/app.css` (~1,900 lines, "storybook" design: Fredoka headings, warm
  paper background, 20 px cards) plus `MainLayout.razor.css`. Icons are inline SVG paths repeated in each file.
- **Shared components**: `BookCover`, `StatusChip`, `GateSteps`, `ProgressBar` (drawing progress from
  `Core/Books/DrawingProgress`), `Notice`, `SpendMeter`, plus large Settings panels (`SettingsPanels`,
  `BookSettingsPanels`, `AiServicePanel`, `CharactersPanel`, `VisualBibleCard`, `PromptTryPanel`,
  `PromptComparePanel`).

## 2. Every screen

| Route | Screen | Main actions (kept as they are) |
| --- | --- | --- |
| `/account/login`, `/account/login-2fa`, recovery, `/account/setup`, enable authenticator | Sign in with TOTP, first-account setup | sign in, enter code, set up authenticator |
| `/` | Today | waiting decisions, being made, KDP packs, updates (dismiss, clear all), spend meter |
| `/ideas` | Ideas list | open an idea |
| `/ideas/new` | New idea | AI suggestions (paid text call), form: type, idea, theme, title, ages, drawings, language, series |
| `/books` | Books shelf | filter tabs, open a book |
| `/books/{id}` | Book detail | what happens now, try again, OK more spend, mark live / store rejected / retire, files, publishing, approvals, versions |
| `/books/{id}/idea` | Gate 1 | sample page or hero, visual bible (new look), title, estimate, page list, approve / redo with note / reject |
| `/books/{id}/review` | Gate 2 page grid | quality report, filters, select pages (lock, unlock, group redraw), redraw marked, approve, reject, re-layout |
| `/books/{id}/pages/{n}` | Gate 2 page editor | redraw with prompt (now or list), upload own drawing, earlier drawings and compare, words, lock, accept checks |
| `/books/{id}/cover` | Gate 2 cover editor | front / full cover preview, title, subtitle, back text, checklist, another cover picture (paid), colour, picture, KDP cover check, logo |
| `/books/{id}/listing` | Gate 3 listing | listing per store, prices, keywords, disclosure, slot, approve / rewrite / reject |
| `/books/{id}/kdp` | KDP upload pack | copy fields, files, zip, mark submitted |
| `/calendar` | Publishing calendar | weeks, caps |
| `/money` | Money | spend, cost report, sales |
| `/settings` | Settings | AI service, limits, book defaults, page style, logo, characters, prompts, backups |

## 3. The book workflow as it really runs

```
New idea ──► Gate 1 (plan + look) ──► drawing (worker) ──► Gate 2 (pages + cover) ──► listing text (worker)
        ──► Gate 3 (listing) ──► queued ──► KDP pack / Etsy ──► store review ──► live
```

Generation stages that can be read from the database (no fake numbers):

1. Page list written (a current version exists) and the look of the book (visual bible) written.
2. Approved at Gate 1 (`IdeaApproved`).
3. Drawing pages – real count: pages with an image / all pages.
4. Colour cover picture (when the "colour cover" setting is on) – `CoverArtAssetId` set.
5. Checking pages and laying out the print files – the version's interior PDF appears at the end.
6. Redrawing pages that failed a check (`ChecksFailed`, or the status note says so) – real count of pages waiting.
7. Ready for review (`DraftReady`).

A stop is visible too: `StatusNote` starting with `Stopped:` (AI service refused) or `Waiting:` (spending limit).
Owner redraws at Gate 2 set `RedoRequested` on a page, so a single page can be shown as "being redrawn" until the
worker clears the flag.

## 4. UI and UX problems found

1. **No sense of the whole journey.** `GateSteps` shows only the three gates; the drawing, cover, listing and
   publishing steps are invisible, so the owner can't see where a book is or what comes next.
2. **Generic progress.** One bar and one line ("Drawing page 4 of 30"); no list of stages, no failed state, the
   retry button lives only on the book page.
3. **Image generation is opaque.** "Redraw this page now" jumps back to the grid; a page being redrawn shows its old
   picture with a small "Redraw" tag; pages not drawn yet show an empty white sheet; there is no full-size preview,
   no download, no per-image error.
4. **Inconsistent page structure.** Each page builds its own header (eyebrow, back link, h1 in different places);
   some have a back link, some an eyebrow link, some neither.
5. **Loading = the word "Loading…"** on a blank page. Empty states vary (some cards say nothing, some say "No files
   yet").
6. **Buttons**: busy states only on a few buttons; destructive actions (reject book, reject idea, store rejected,
   retire, delete key) run on one tap without confirmation.
7. **Visual weight**: 20 px radius, heavy shadows, 30 px rounded headings and a dark sidebar make screens feel
   heavy; the hero banner on Today takes a full screen on the phone.
8. **Repeated SVG icons** in the layout and pages; no icon component.
9. **Tablet** (768–1023 px) gets the phone layout with a floating bar.
10. **Cover editor** mixes words, picture choice, paid actions and checks in one long column; the preview is
    small and the front / full cover switch is easy to miss.
11. **Settings** is one very long page with no index.

## 5. Proposed structure

- **App shell**: light sidebar (desktop) with grouped navigation, an icon rail on tablets, a top bar on phones with
  the page title, and the bottom bar (Today, Ideas, New book, Books, Money) on phones. One `PageHeader` component
  (back link, eyebrow, title, description, actions) on every page.
- **Book journey stepper** on every book screen: Idea → Plan → Drawings → Pages → Cover → Listing → Publish. Each
  step shows done, current, working (animated), waiting for you, failed, or not yet; finished and open steps are
  links. The user's suggested 9 steps map onto these: *book information* = Idea, *book settings / content
  configuration / interior design* = Plan (Gate 1: title, page list, look of the book; page style is in Settings),
  *image generation* = Drawings, *preview* = Pages, *front and back cover* = Cover, *final export* = Listing and
  Publish (KDP pack, files).
- **Stage tracker** (`BookActivity` in Core, `StageTracker` component) for real-time stage lists with ✓ / spinner /
  ○ / ✕, real counts where the data has them, and a "Try again" button on a failure (the existing resume action).
- **Image tiles and gallery**: a shared `ImageTile` with the book's page aspect ratio (8.5 × 11), states ready /
  drawing (skeleton + "Drawing…") / waiting / failed check / locked; full-size preview with download; the page
  editor keeps the owner on the page while a redraw runs and shows the new drawing as soon as it is saved.
- **Cover studio**: preview on the left at the real trim ratio with Front / Back / Full tabs; controls on the right
  in sections: Words (front), Back cover, Picture, Colour, Checks, Logo.
- **States**: `Skeleton`, `EmptyState`, `Notice` (success / error with retry), button busy spinners, a
  `ConfirmButton` for destructive actions.

## 6. Phase plan

| Phase | Scope | Risk |
| --- | --- | --- |
| 1 | This analysis, spec, plan, tasks | docs only |
| 2 | Design system: tokens, type, spacing, buttons, forms, cards, chips, skeletons, spinners; `Icon`, `PageHeader`, `EmptyState`, `Skeleton`, `ConfirmButton` | CSS + new components |
| 3 | App shell: sidebar, tablet rail, phone top bar and bottom bar | layout only |
| 4 | Main screens: Today, Ideas, New idea, Books, Book detail, Gate 1, Gate 3, KDP pack, Calendar, Money, Settings index | markup only |
| 5 | Journey stepper, stage tracker (Core + tests), image tiles, gallery, page-editor live redraw, full-size preview | Core helper + UI |
| 6 | Cover studio | markup only |
| 7 | Polish: loading skeletons, empty states, confirmations, responsive checks | markup + CSS |
| 8 | Tests and a browser walk-through with screenshots at phone, tablet and desktop widths | tests |

Constraints for every phase: no change to services, database, jobs, prompts or AI calls; every existing button and
route stays; `dotnet build` and `dotnet test` pass; each phase is one pull request merged only after CI is green.
