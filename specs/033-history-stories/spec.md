# Feature Specification: History stories told by Grandpa and Grandma

**Feature folder**: `specs/033-history-stories`

**Created**: 2026-12-25

**Status**: Approved by the owner on 25 December 2026 ("Yes, with real people from the past"). Characters from novels are
not part of this and need their own approval.

**Input**: The owner asked for story books in which a grandparent tells about history: freedom fighters, but not only them.

## Why

The app could not make a true story: real people were banned from every book, and nothing checked whether what a story
says really happened. A history book sells only when parents can trust it.

## User Scenarios & Testing

### User Story 1 – I choose who and what is true (P1)

New book → Story collection → History starts with 6 stories for ages 7 to 9. The AI looks up each story's person and
facts on the web. At Gate 1 I approve each name and tick the facts, each with a link to its page.

1. **Given** a story whose name is not approved or with fewer than 5 ticked facts, **then** Gate 1 can't be approved and
   says which story and why.
2. **Given** a person who died 60 years ago or less, or whose year of death was not found, **then** the name can't be approved.
3. **Given** an idea about Gandhi, Nehru or Shivaji, **then** nothing is looked up or paid, and I am asked for another idea.
4. **Given** a fact whose page the AI did not really open, **then** the fact is not shown.
5. **Given** I ask for new story ideas, **then** the stories that stay keep their facts and my ticks.

### User Story 2 – Grandpa or Grandma tells it (P1)

Each story starts at home with a question from Dishu or Ruva, is told by a grandparent, and ends at home.

1. **Given** ticked facts, **then** the writer gets those facts only, and may not invent words a real person said.
2. **Given** the words say more than the facts, **then** the app tries once to correct them. If they still do, I see what is wrong
   and can't approve the words until they pass or I say that I checked them myself. That is recorded.
3. **Given** I change the words afterwards, **then** they need the check, or my word, again.

### User Story 3 – "What is true in this story" (P1)

Each story ends with its ticked facts in a panel. A Tamil edition has them in Tamil.

### User Story 4 – The same Grandpa and Grandma in every book (P2)

Settings → Characters → "Add Grandpa and Grandma" adds them as drafts. Once I approve their pictures they look the same in every
history book. Gate 1 tells me when they have none yet.

### User Story 5 – I change a later story's idea (P2)

Its new facts are looked up when its turn comes and wait for my ticks before it is written.

## Requirements

- **FR-001**: The three gates stay. Names and facts are part of Gate 1.
- **FR-002**: Real people only in history books, only after 60 full years, never on the cover, the chart or in the look of the book.
- **FR-003**: Every look-up and check goes through `AiGateway` and counts towards the book and month limits.
- **FR-004**: The years, the number of facts and the names left out are configuration (`History` in `src/bookstudio.json`).
- **FR-005**: The prompts are stored prompts, editable in Settings (`history.*`).
- **FR-006**: Every other kind of book works exactly as before.

## Success Criteria

- **SC-001**: No story is written from a fact the owner has not ticked.
- **SC-002**: A 6-story book is estimated under the ₹300 story limit.

## AI cost

Estimated from the listed prices: about **₹217 for 6 stories** with 2 pictures each (₹175 for another collection of that size).
Up to ₹5.50 a story to look up the facts, web searches included, and about ₹1 for each fact check. Not measured with the real AI.

## Vision check

Vision check: ON COURSE. Serves V1 (books made automatically) and V4 (real books that sell).
Helps: a new kind of book for Indian families and schools, with facts a parent can check.
Watch: demand is a guess until one sells; whether the real AI finds good pages is untried.
Do next: make one real book, "Grandpa's Stories of Brave Indians".

## Limits

- The app checks that the AI opened a page, not that the page is right. The owner reads the facts.
- The fact check is an AI's opinion too, so it can miss something.
- This is not legal advice. The 60 years and the names left out are a careful reading of Indian law.
- A picture of a real person is an artist's idea of them, not a portrait.
