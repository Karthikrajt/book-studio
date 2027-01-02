# Plan 087

**Data** (`data/character-library/source`, `data/story-library/source`, append only: IDs never change)
- New part file with the missing gods; new part file with about 40 stories linked to their gods. Both `build.py` run again.

**Core**
- `Gods` (new, in `Characters`): which characters are on the page (sacred, by a list of subcategories), their nine groups, and the stories of one god.
- `StoryLibrary.Problem`: a colouring book (also with example) may take up to 15 stories when a chosen character is in all of them. Other one-story books stay at one.

**Infrastructure**
- `LibraryCast.DrawingPlanAsync` and `RetellingAsync`: for a colouring book with a god and several stories, the page list gets each story and its care note.
  A new stored prompt `library.god-pages`, which the owner can change in Settings.

**Web**
- `GodLibraryPage.razor` (`/ideas/gods`) and `GodDetail.razor` (`/ideas/gods/{id}`), made from `FilterSelect`, `PageHeader`, `EmptyState` and `.list-tight`.
- `NavItem`: "Gods" among the pages of Ideas. `NewIdea` takes a character and several stories together.

**Database:** no change (`Book.LibraryCharacterIds` and `LibraryStoryIds` exist). **Packages, services, paid calls:** none new.

**Constitution check**
- I and II (gates, spending): no change; the books go through the same workflow.
- V (children's content): only ready characters and stories; the respect rule goes to the writer and the checks as today.
- Spec 086 (printable look) is being changed in another pull request: this phase doesn't touch its files.

**Going back:** revert the pull request. Books already made keep their IDs, so new data lines stay.
