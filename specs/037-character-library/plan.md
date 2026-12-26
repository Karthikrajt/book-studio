# Implementation Plan: Classic character library

**Status**: Approved with the plan document on 26 December 2026.

## What is reused

| Need | Reused | Change |
| --- | --- | --- |
| Starting a book from somewhere else | `NewIdea.razor` prefill from a suggestion | also from a character |
| Story books and comics | `StoryGenerator`, `StoryPlanRequest.Extra` | the character rules are added for books that chose characters |
| Same look on every page | `VisualBible` cast | the chosen characters' own looks go in first |
| Safety and picture checks | `check.text-safety`, `story.vision-check`, `comic.vision-check`, `colouring.cover-check` | one extra line names the characters that are allowed |
| Rules editable by the owner | `PromptLibrary` | new stored prompts `library.*` |

## New parts

- `data/character-library`: the source lines, the build script and the files it makes.
- Core `Characters/ClassicCharacter` and the library that reads the file once and searches it in memory.
- Web `Ideas/CharacterLibrary.razor` and `Ideas/CharacterDetail.razor`.

## Database

One additive migration: an optional column on `Books` with the chosen character IDs. Empty for every existing book. The characters
themselves are not in the database.

## Constitution check

- **V (safe and original)**: amended to 1.5.0. Books may use characters of old tales that are free to use, from the library only.
- **II, III**: the three gates and the spending limits do not change.
- **IV**: the story rules are a stored prompt.

## Pull requests

1. The character files, this plan and the changed safety rule.
2. The Character library page.
3. Make a story.
