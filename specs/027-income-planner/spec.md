# Feature Specification: Income planner

**Feature folder**: `specs/027-income-planner`

**Created**: 2026-12-25

**Status**: Approved by the owner on 25 December 2026 ("Income planner, then Gumroad").

**Input**: The owner asked for an agent that thinks about how to sell the books and bring in revenue, and gives them a
process for it.

## Why

The app knows prices, AI costs and sales, but nothing tells the owner which book to make next, what a copy earns, or what
to do with a book that doesn't sell. At today's default price of $6.99 a colouring paperback earns about ₹59 a copy; at
$9.99 it earns about ₹284. The owner could not see that anywhere.

## User Scenarios & Testing

### User Story 1 – See the profit before I approve (P1)

Gates 1 and 3 show, for each store, what one copy earns after the store's fees and printing, and how many copies pay back
the AI cost.

1. **Given** a 30-drawing colouring book at $6.99, **then** KDP shows about ₹59 a copy.
2. **Given** Gate 3, **when** I type $9.99, **then** the figure changes to about ₹284 before I approve.
3. **Given** a price below the printing cost, **then** the row says each copy loses money.
4. **Given** a page count or fee that isn't known, **then** the row says so and shows no number.

### User Story 2 – A plan every Monday (P1)

Every Monday morning the app proposes books until two are waiting. Each says who buys it, why, the risk, what the
judgement rests on, the profit per copy and the copies needed to pay back the AI cost.

1. **Given** two proposals are waiting, **then** Monday makes no AI call.
2. **Given** the spending guard stops the call, **then** nothing is proposed and the owner is told.
3. **Given** no sales of that kind of book, **then** the proposal says it is a guess.
4. **Given** the switch is off, **then** Monday does nothing; "Plan now" still works.

### User Story 3 – I decide (P1)

1. **Make** starts the idea and it waits at Gate 1 like any other. Pressing twice makes one book.
2. **Change** opens the New book form filled in; the proposal is closed when that book is started.
3. **Skip** closes the proposal, and it isn't suggested again for 180 days.

### User Story 4 – It learns from sales (P2)

Live books are listed with their copies sold and one piece of advice: make another in the series (5 or more copies in 90
days), or change the cover, title or price (none sold after 90 days live). The planner is given the same facts.

## Requirements

- **FR-001**: Money sums are done by the app from configured store fees, never by AI (constitution VI).
- **FR-002**: A proposal is not a book. It reaches Gate 1 only when the owner chooses it, and no gate changes.
- **FR-003**: Every AI call goes through `AiGateway`; the prompt is a stored prompt (`income.plan`).
- **FR-004**: The AI's answer is checked before it is saved: allowed book types, child ages, safe words, no known
  characters or brands, no repeat of an existing title, and only festivals from the calendar it was given.
- **FR-005**: What a judgement rests on is written by the app from real sales, not by AI.
- **FR-006**: Festivals, fees and limits are configuration.

## Success Criteria

- **SC-001**: From a proposal to an idea at Gate 1 is one tap.
- **SC-002**: The figures match the store examples in the tests.

## AI cost

One text call a week, plus one more if the answer doesn't fit. "Plan now" shows the most it can cost before it runs.

## Vision check

ON COURSE. Serves V4 (real books that sell) and prepares V5 (daily trends). Watch: demand is a guess until books sell.

## Limits

- Figures are for a sale in the US store at the full price, before income tax and GST. Ads, one-time fees and payout
  charges are left out.
- KDP sales are typed in on Money; the planner can't see sales that were never typed in.
- There is no live store or trend data yet. Story collections are not proposed: their page count, and so the profit, is
  not known before they are made.
