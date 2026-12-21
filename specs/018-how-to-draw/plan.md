# Plan: "How to draw" books

- **Core**: `BookType.HowToDraw`, `HowToDraw` (YoungestAge, Steps, Grid), spending limit as colouring books.
- **Infrastructure**: `ColouringGenerator` picks the how-to-draw prompts by book type (`StepValues`), the page plan
  rule through `{{BookKind}}`; `PageChecker.CheckImage(panels)`; `StepSheet` cutting and tracing;
  `ColouringBookLayout.StepsPage`; `BookTexts.For(type)`; `BookDefaults.TraceForYoung`; listing products.
- **Web**: New book type option and hint; Settings: trace toggle and the printed words.
