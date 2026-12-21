# Plan: Superhero books

- **Core**: `Superheroes` (series name, starting look, rules, check rule, outfit characters, `IsSuggested`),
  `Book.Superheroes`, `BookVersion.MaxHeroLength` 1200.
- **Infrastructure**: migration `AddSuperheroes`; `BookDefaults.HeroesFor(book)` used for the page list, the visual
  bible and the book's hero line; prompt placeholders; `CharacterStudio.AddSuperheroesAsync`; reference choice.
- **Web**: New book checkbox, Settings outfit and rule text, Characters "Add Super Dishu and Captain Ruva".
