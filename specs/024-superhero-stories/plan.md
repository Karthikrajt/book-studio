# Plan: Superhero stories and comics

**Reused**: `Superheroes`, `Book.Superheroes`, `BookDefaults.HeroesFor`, the outfit characters, `CharacterReferences`,
`StoryEditor` (added text for planner and writer), the vision checks, the story chart.

- **Core**: `Superheroes.CanBe(type, presence)`, `DefaultStoryRules`, `CheckLine`; more known superhero names in
  `ContentSafety`; `BookVersion.MaxHeroLength` 2000.
- **Infrastructure**: `BookDefaults.SuperheroStoryRules` and `SuperheroTextFor(book)`; `BookWorkflow` (new books,
  editions); `StoryGenerator`, `StoryGenerator.Comics`, `CollectionGenerator` (looks, rules, checks);
  `CharacterReferences` (choice by name, everyday-clothes line); `ColouringGenerator.SeriesBibleAsync` (same kind of
  picture only).
- **Database**: `WidenHero` makes `BookVersions.Hero` longer. Safe for the previous release: nothing is removed.
- **Web**: New book checkbox and summary, Settings field, Gate 1 note.
- **API, packages, AI model**: no change. **Prompts**: none changed; the rules are added text, so prompts the owner
  edited get them too.

## Constitution check

- II (gates): no status or gate changes. III (spending): no new paid call path. IV (prompts): rules are Settings data.
- V (safe and original): own outfits only, costume rule in every picture check, known names flagged.
- VI: the new story rules are in Settings.
