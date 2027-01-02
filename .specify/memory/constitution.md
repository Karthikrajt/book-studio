<!--
Sync Impact Report
- Version: 0.0.0 (template) → 1.0.0
- New: every principle and section (first ratification, Phase 0 of the upgrade roadmap).
- Sources: CLAUDE.md "Hard rules" and "How to work in this repo", plus the owner's upgrade brief of 2026-12-20
  (strict development principles and phase execution rules).
- Templates checked: .specify/templates/plan-template.md ("Constitution Check" gate reads this file), spec and
  tasks templates unchanged.
- Follow-up: none.
-->

# Book Studio Constitution

Book Studio turns a one-line idea into a sale-ready children's book, with the owner's approval at three gates.
This constitution holds the rules that every spec, plan, task and pull request must follow. `CLAUDE.md` holds the
day-to-day detail (stack, domain model, UI design) and must never contradict this file.

## Core Principles

### I. Improve, never rebuild (NON-NEGOTIABLE)

The existing repository is the source of truth. Work extends what is there; it does not replace it.

- Never rewrite the application, and never replace the architecture (Core, Infrastructure, Web, Worker) without
  a written reason that the owner approved.
- Before adding a class, interface, service, entity or table, search for one that already does the job and
  extend it. Never duplicate a service, interface or entity. A plan must name what it reuses.
- Never remove working functionality, and keep existing books, versions and files readable (backward
  compatibility). Old book versions are never overwritten.
- Do not touch modules a phase does not need. No drive-by refactoring.
- Follow the existing naming, dependency-injection, EF Core migration, error-handling and logging conventions.
- No new abstraction without a second real use. No new NuGet package, service or paid API without saying why in
  the pull request, and checking its licence.

### II. The owner approves every book at three gates (NON-NEGOTIABLE)

- Nothing is published without approval at Gate 1 (idea), Gate 2 (draft) and Gate 3 (listing). No code path may
  skip a gate, and `BookStatusRules` is the only place status moves are defined.
- Every status move a change touches is covered by tests.
- Nothing is uploaded to a store without the owner's explicit approval. KDP is an upload pack the owner pastes in.
- On a store with an official API (Etsy, Gumroad), a listing stops as a draft unless the owner's own Gate 3 approval said, on the screen, that it goes live by
  itself there (the owner's decisions of 2026-12-25). The approval records this, per store. Turning the setting on never covers books
  approved before.
- A manual override of an automatic check is allowed only with an audit record (who, when, why).

### III. Spending is guarded before every paid call (NON-NEGOTIABLE)

- All paid AI calls go through `AiGateway`, which checks the monthly limit, the per-book limit and the redo limit
  before the call, and writes a `Cost` row before the result is used.
- Paid work never silently exceeds a limit: it stops and tells the owner, who can OK more spending.
- Every feature that adds AI calls states its expected cost per book (in ₹) in its spec.
- Tests never call real AI services or stores. Fakes only.

### IV. AI is behind interfaces and prompts are data

- Models are reached only through `ITextModel`, `IImageModel` and `IVisionModel` (Core), with real clients in
  Infrastructure and fakes in tests. A new provider is a new class behind these interfaces.
- Prompts are versioned rows in the database (`PromptTemplate`), editable in Settings, never long string literals
  in services. Every asset records the prompt key and version that made it.
- AI answers are validated before they are used. Invalid answers fail clearly; they never corrupt a book.
- Exact text (titles, names, prices, barcodes, QR codes) is rendered by code, never drawn by an image model.
  One exception, chosen by the owner on 2026-12-21: with Settings → Page style → "AI paints the cover words" on,
  the front-cover picture may have the brand, series, title and subtitle painted in. The prompt spells each word
  out, the cover check reads them back and fails any misspelt, missing or extra word, and the owner approves the
  cover at Gate 2. The logo, ages, author, prices, barcodes and QR codes are still printed by code.

### V. Children's content is safe, original and disclosed

- No violence, scary or romantic content; no known characters, brands, logos or real people. Text and pictures are
  checked before Gate 2.
- One exception, chosen by the owner on 2026-12-25: a history book (a story collection of the kind History) may name
  real people of the past. Only people who died more than 60 years ago; the owner approves each name and ticks each
  fact, shown with its source, at Gate 1; the words are checked against those facts and held until they pass or the
  owner confirms them, on record; real people are never on the cover; pictures are new drawings, never copies of known
  photos or paintings; no community, religion or country is the villain. Names protected by the Emblems and Names
  (Prevention of Improper Use) Act, 1950 are never used, and neither is the national flag.
- Another exception, chosen by the owner on 2026-12-26: a story book or comic may star characters of old tales from the
  app's character library, and only those marked ready to use there (public domain or traditional folklore, with the source
  on record). Folk-tale heroes who were real people, such as Birbal and Tenali Raman, are allowed; Gandhi, Nehru and
  Shivaji are not. Every drawing is a new design: a copy of a film, studio or modern illustrator's design still fails the
  picture check. Gods and sacred figures are told with respect.
  The other figures of the same tale, such as Ganesha's parents and brother, may be in it beside the stars (2027-01-02). Extended by the owner on 2026-12-28 to colouring and how to
  draw books. How to draw books may have gods and sacred figures too (the owner's decision of 2027-01-02): every step shows the
  whole figure, and books for children draw them as sweet, child-like versions. Extended
  the same day to colouring with example, when the owner asked for Hanuman in one.
- A third exception, asked for by the owner on 2026-12-28: a colouring book (also with example) may show great people of the past
  from the app's thing library, only those who died more than 60 years ago. Never on the cover, and never in a story or how to
  draw book: a true story about one is a history book. The names above and the Indian national flag stay out. Flags of other
  countries are printed from fixed artwork, never drawn by an image model.
- AI-disclosure answers are stored per book and format and always included in listings and the KDP pack.
- The owner's edits are recorded as `HumanEdit` rows: they are the evidence of human creative input.

### VI. Configuration, not code, for store rules and book defaults

- Store rules (such as KDP's 2 new titles per format per week) and print specifications are configuration. The
  scheduler never exceeds a cap.
- Book-facing wording and defaults live in Settings (`BookDefaults`), not in code.

### VII. Secrets stay secret

- API keys and connection strings come from environment variables or GitHub secrets. The AI service key, the Google AI
  Studio key (2027-01-02) and the stores' keys and tokens (Etsy, Gumroad) may also be entered in Settings, and the online shop's connections (Razorpay, Google,
  couriers, email) in its admin portal, where they are encrypted with ASP.NET Core data
  protection and never shown again.
- Never commit, log or send a secret to the browser. The repository is public.

## Delivery process (Spec Kit, phase by phase)

- Work follows `docs/IMPLEMENTATION-ROADMAP.md`, one phase at a time. Two phases may run side by side when the
  owner approved both and their plans say which files each one owns (the owner's decision of 2026-12-31). Each phase is a Spec Kit feature folder
  under `specs/NNN-name/` with `spec.md` (what and why), `plan.md` (how, exact files, database, API and UI changes,
  compatibility risks) and `tasks.md` (ordered tasks).
- A phase starts only after the owner explicitly approves its spec and plan. Approval of one phase never covers the
  next. If work is interrupted, inspect what exists before continuing; never redo finished work.
- One phase may span several pull requests, but each pull request stays small enough to review on a phone.
- Before a pull request: `dotnet build` and `dotnet test` pass, and tests cover every rule touched. A phase is not
  complete until its acceptance criteria are met; failures are written down, not hidden.
- After each phase: update the roadmap (status, files, database changes, tests, known issues, next phase) and the
  docs under `docs/`.
- Merging to `main` deploys to the live server. Only the owner merges.
- Database changes are EF Core migrations in Infrastructure, applied by the web app at start-up. Migrations must be
  additive and safe for the previous release, because a failed deploy rolls back the code but not the database.
  Never change the production database by hand.

## Governance

- This constitution overrides other practice in this repository. `CLAUDE.md` and the templates must agree with it.
- Each plan's "Constitution Check" lists every principle the work touches and how it complies. A justified
  exception goes in the plan's "Complexity Tracking" table and needs the owner's approval.
- Amendments: proposed in a pull request that explains the change; the owner approves by merging. Versioning:
  MAJOR when a principle is removed or redefined, MINOR when one is added or expanded, PATCH for wording.

**Version**: 1.10.0 | **Ratified**: 2026-12-20 | **Last Amended**: 2027-01-02
