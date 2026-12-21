# Plan: Where Dishu and Ruva appear

- **Core**: `HeroPresence` enum and `HeroPresenceRules` (suggestion, labels, how many pages, which pages, planner
  and drawing words). `Book.HeroPresence`, `Page.WithHeroes`, `VisualBible.WithoutCharacters()`.
- **Infrastructure**: migration `AddHeroPresence` (existing books: every page; existing pages: with heroes).
  `BookWorkflow.CreateIdeaAsync` sets the choice; `SetHeroPresenceAsync` and `ToggleHeroesAsync` at Gate 1 (new
  version + `HumanEdit`). `ColouringGenerator`: `{{HeroPlan}}` in the page list, `withHeroes` read and checked by
  `HeroPresenceRules.Assign`; a theme page is drawn without the hero line, the bible's characters and the reference
  pictures; the vision check gets `{{PeopleRule}}`. `BookDefaults.DefaultHeroPresence`.
- **Web**: New book step 2 select (suggested from the theme), Gate 1 select and per-page tag, Settings select.
- **Prompts**: new wordings for `colouring.page-list` and `colouring.vision-check`; the old ones are in `replaces`.
- **Cost**: none added; the Gate 1 estimate still counts reference pictures on every page (errs high).
