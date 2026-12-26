# Implementation Plan: Sky Kite Squad

**Status**: Approved with the plan document on 25 December 2026.

## What is reused

| Need | Reused | Change |
| --- | --- | --- |
| Same children in every book | `Character`, `CharacterReferences` | the team belongs to its own series; up to 6 pictures a drawing |
| Comic with its own cast | Phase 22 (`HeroPresence.None`) | the team is the cast |
| Look of the book | `VisualBible` | the team's style comes first; each colouring page gets only the children it names |
| Costs and limits | `AiGateway`, `CostEstimator` | the estimate counts the team's pictures |

## New parts

- Core `Books/KiteSquad`: the starting team, which books can star it, the check rule.
- Infrastructure `Characters/KiteSquadCast`: the owner's names and looks, and the `squad.style`, `squad.page-plan` and
  `squad.story-rules` prompts.
- Web: a tick in New book, a button in Settings → Characters, a line at Gate 1.

## Database

One additive migration, `AddKiteSquad`: `Books.KiteSquad`, false for every existing book.

## Constitution check

No principle changes. V (no known characters) gets one more check. The owner decided that Dishu and Ruva are not in these books.
