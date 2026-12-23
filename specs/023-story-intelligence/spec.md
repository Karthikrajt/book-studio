# Feature Specification: Story intelligence (Phase 23)

**Feature folder**: `specs/023-story-intelligence`

**Created**: 2026-12-22

**Status**: Approved by the owner on 2026-12-22. Built on 2026-12-23, except US6: the owner skipped the baseline
stories, so there is no proof that stories improved.

**Input**: The owner's Phase 23 brief (2026-12-22) and the repository analysis at commit `31b422a`. The owner
accepted the analysis's seven recommendations on 2026-12-22.

## Why

Stories are written in one AI call, with the same instructions for every age and no check of the whole story.
Phase 23 adds a plan before writing, a check after it, and small targeted rewrites, so the owner reads a better
story at Gate 1, before any picture is paid for.

## Owner decisions (22 December 2026)

1. Add ages 5-7, 7-9 and 9-12; keep every current choice.
2. Add two nullable columns to `BookVersions`.
3. Picture stories and comics can use the existing story kinds.
4. Gentle sadness or disappointment is allowed for ages 7 and up, always resolved safely.
5. Superhero stories and superhero comics are not in this phase.
6. The model used for checks is decided after the benchmark.
7. A text-only benchmark may cost up to ₹150.

## Flow

```mermaid
flowchart TD
    A[Idea, ages, kind, language] --> B[Plan the story]
    B --> C[Write the whole story]
    C --> D[Free checks]
    D --> E[AI safety check and story review]
    E -- Weak pages, once at most --> F[Improve those pages]
    F --> D2[Check again]
    E -- Good --> G{{Gate 1: outline, story, report}}
    D2 --> G
    G -- Redo with a note --> B
    G -- Improve one page --> F2[New version, checked again] --> G
    G -- Approve --> H[Chart and pictures, as today]
    H --> I{{Gate 2}}
    I -- Improve words --> F3[New version, checked again] --> I
```

For a story collection, plan, write and check run for each story, before the owner approves its words.

## User Scenarios & Testing *(mandatory)*

### US1 – Stories suit the child's age (Priority: P1)

Each story uses one of four editable writing profiles:

| Profile | Writing | Starting sentence limit (warning only) |
| --- | --- | --- |
| 3–5 | Very simple words, familiar situations, playful repetition | 10 words |
| 5–7 | Natural dialogue, small discoveries, gentle humour | 14 words |
| 7–9 | Clear motives, problem-solving, adventure | 18 words |
| 9–12 | Richer words, deeper themes, meaningful conflict | 24 words |

An age range uses the profile it overlaps most; a tie goes to the younger one. "Adults" uses 9–12.

**Acceptance scenarios**:

1. **Given** ages 3-5, 3-6, 4-8, 6-10 and 9-12, **When** a profile is chosen, **Then** the results are 3–5, 3–5,
   5–7, 7–9 and 9–12.
2. **Given** a profile edited in Settings, **When** the next story is written, **Then** the new wording is sent.
3. **Given** ages 3-6, **Then** sad events stay banned. **Given** ages 7-9, **Then** gentle disappointment is
   allowed only when it is resolved. Violence, fear, danger and romance stay banned at every age.

### US2 – The story is planned before it is written (Priority: P1)

The plan holds the hero's goal and feelings, the setting, the challenge, the turning point and the ending. For each
page it holds the purpose, characters, place, action, mood and link to the next page. The story kind changes the
shape: a Bedtime story, for example, has no tense climax.

**Acceptance scenarios**:

1. **Given** a 16-page picture story, **Then** the plan and the story each have exactly 16 pages.
2. **Given** a page with no text or scene, **Then** the answer is refused and retried once with the exact problem.
   If it fails again, the book stops with the reason. A page is never dropped silently.
3. **Given** a `story.write` prompt the owner has edited, **Then** the plan still reaches the writer.
4. **Given** a printed page, **Then** no plan or picture wording appears in it.

### US3 – Problems are found before Gate 1 (Priority: P1)

**Free checks** find repeated sentences and paragraphs, near-identical pages, long sentences, missing or misnumbered
pages, planned characters missing from a page, near-miss names, and place changes the plan does not explain.

**AI checks** are the existing safety prompt, which the app never calls today, and one new story review. The review
judges contradictory actions, time jumps, progress, dialogue and the ending.

**Acceptance scenarios**:

1. **Given** a hero named only in picture descriptions, **Then** the hero check fails.
2. **Given** an intended refrain in the plan, **Then** its repetition is not reported.
3. **Given** a Tamil story, **Then** the AI safety check runs, and vocabulary level says "Not checked in Tamil".
4. **Given** a check the owner accepted on page 3, **When** page 7 is edited, **Then** page 3 stays accepted.

### US4 – A score I can understand (Priority: P1)

Each of the eight parts shows its score, reason, issue and suggested improvement. Starting weights: coherence 20,
creativity 15, age fit 15, characters 15, emotion 10, page continuity 10, dialogue and vocabulary 10, ending 5.
Weights are editable and must total 100.

| Result | Rule |
| --- | --- |
| Failed | A safety or missing-content check failed, or the score is below 50 |
| Manual review required | The AI review did not run, or its answer could not be used |
| Passed with warnings | A warning was found, or the score is 50 to 74 |
| Passed | No warnings and a score of 75 or more |

The first matching row wins. These limits are starting values, to be tuned after the benchmark.

- A high score never hides a safety failure. Gate 1 cannot be approved while a safety check fails; the owner can
  improve the page, redo the story or reject the idea.
- Any other result is advice: the owner decides.
- When words change, the old report says "Out of date" until the new check finishes.

### US5 – Improve only what is weak (Priority: P1)

The owner can improve a page, a selected paragraph, the dialogue or the ending; simplify the language; add
creativity or feeling; or fix continuity. This works at Gate 1, Gate 2 and while a collection story's words wait.
A full rewrite stays at Gate 1, or at "write again" for one collection story.

**Acceptance scenarios**:

1. **Given** page 5 is improved, **Then** a new version holds it, every other page is unchanged, and pages 4 to 6 are
   checked again.
2. **Given** a locked page or an approved collection story, **Then** it cannot be changed.
3. **Given** the picture is already drawn, **Then** its scene is kept, and the app warns when words and scene
   disagree. A redraw is a separate, paid choice.
4. **Given** three AI rewrites of a page's words, **Then** a fourth is refused. Editing by hand stays free.
5. **Given** an improved page, **Then** before and after can be compared, and the earlier words brought back free.

For a comic, scenes, layout and speaker sides stay fixed; only captions and bubble words change.

### US6 – Proof that stories improved (Priority: P1)

Five baseline stories are saved before any writing prompt changes: four picture stories (3-5, 5-7, 7-9 and 9-12) and
one comic (7-9). The same ideas are written again with the new flow. Both sets get the same free checks and the same
AI review, and the owner reads each pair without being told which is new.

A collection story is optional: it needs one paid chart picture (about ₹6) before any words are written.

## Requirements

- **FR-001** Status moves and the three gates do not change.
- **FR-002** Every paid call goes through `AiGateway` and is included in the Gate 1 estimate.
- **FR-003** At most one automatic repair for each draft, covering only the weak pages.
- **FR-004** The prompt versions and model used are saved with every new story.
- **FR-005** Profiles, weights and score limits live in Settings. Prompts are versioned rows.
- **FR-006** A failed review never loses a written story.
- **FR-007** Running jobs stop cleanly when cancelled.
- **FR-008** Old books open and print as before, with no report until the owner asks for one.
- **FR-009** Translated editions keep their current exemptions from length checks.
- **FR-010** Colouring, how-to-draw and activity books keep their logic, including superhero colouring books.

## AI cost (₹, estimated from the app's listed prices)

| Item | Added cost |
| --- | --- |
| Picture story or comic: plan, safety check, review | about ₹4–8 |
| Ten-story collection | about ₹75 (estimate after building) |
| Improving one page and checking it | about ₹2–4 |
| Free checks, comparing, bringing words back | free |

These are not measured costs. The benchmark records the real ones. The ₹300 story limit does not change.

## Additions approved by the owner (22 December 2026)

From the second analysis. None needs a database change.

- **FR-011 (T043)** An AI call that timed out stays in the cost record at the most it could have cost, marked "timed
  out, may have been charged". Can merge before T010.
- **FR-012 (T044)** Gate 1 shows how often a story was rewritten and about what the next rewrite costs. No new limit.
  Can merge before T010.
- **FR-013 (T045)** Ages 9-12 get their own, longer page and story word limits, after checking that the words still fit
  over the pictures.
- **FR-014 (T046)** `OpenAiClient` sends the prompt's stored answer format to services that support it; others keep
  today's behaviour.

## Out of scope

Superhero stories and comics, new book types, new AI providers, changes to picture drawing, and Phase 24.

## Success criteria

- **SC-001** The owner prefers the new story in at least 4 of the 5 blind pairs. (Can't be measured: the owner skipped
  the baseline stories on 2026-12-23.)
- **SC-002** No new story has missing pages, a safety failure or an unplanned repeated paragraph.
- **SC-003** The average review score rises. If it does not, the result is reported as it is.
- **SC-004** The benchmark costs no more than ₹150.
- **SC-005** All existing and new tests pass, and none makes a paid call.
