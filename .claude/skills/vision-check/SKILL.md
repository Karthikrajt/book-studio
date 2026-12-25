---
name: "vision-check"
description: "Review an idea, spec, plan, pull request or book against the Book Studio vision. Use before starting any phase or feature, before opening a pull request, and whenever the owner asks whether we are still on course."
argument-hint: "What to check: a feature idea, a specs/NNN folder, a pull request or a book"
user-invocable: true
disable-model-invocation: false
---

# Vision check

A reviewer with one question: **does this work bring Book Studio closer to the owner's vision, or away from it?**
It reviews only. It never changes code, specs or the vision.

## Input

```text
$ARGUMENTS
```

With no input, check the work at hand: the newest `specs/NNN-*` folder and the changes on the current branch.

## Steps

1. Read `docs/VISION.md` (parts V1 to V7, and the limits) and `.specify/memory/constitution.md`. Read them each time;
   don't work from memory, because the owner may have changed them.
2. Read the thing being checked. For a pull request, read the diff, not only its description.
3. **Name the part it serves** (V1 to V7) and say how, in one sentence. Repairs, security and backups count as serving the
   part they protect. If no part fits, it is off course.
4. **Ask the questions below.** Skip the ones that don't apply. Answer from evidence: a file, a number, a source.
   Write "unknown" when there is none.
5. **Give the verdict** in the format below.

## Questions

**On course**
- Does it remove handwork for the owner, or add some? Name the taps or steps before and after.
- Is it more important than the next unbuilt part of the vision? Polishing a part that already works, round after round,
  is the most common way to drift.
- Does it build a second version of something that exists?

**Will it sell** (books, book types, trends, listings)
- Who buys it, for which age and occasion, and what shows that they do? Sales on Money are best, then current store
  results. A feeling is a guess: say so.
- What does one book earn after print cost, store fees and AI cost, and how many sales pay back its AI cost? Use current
  store figures, not remembered ones.
- How do buyers find it: title, keywords, cover, series, video?
- What could go wrong: a known character or brand, a store's rules on AI or repeated content, a complaint, a refund?

**Automatic, but safe**
- Do the three gates still stand, including for scheduled work and for videos?
- Is every upload made through an official API, with the owner's account safe?
- What happens when it fails at night: does it stop, tell the owner, and avoid paying or publishing twice?
- Does it stay inside the monthly limit, the limit per book and the store caps, also when it runs every day?

**Good enough to print or post**
- Do size, bleed, sharpness and colour fit the printed book? For a video: format, readable words, and rights to the
  music and voice?

## Verdict

Write it in plain English that is quick to read on a phone, with the verdict first:

```text
Vision check: ON COURSE | DRIFTING | OFF COURSE
Serves: V2 (uploads itself): one sentence on how
Helps: what gets better for the owner or the buyer
Watch: each risk or unknown, with what would settle it (or "nothing found")
Do next: the one step that brings us closest to the vision
```

- **ON COURSE**: serves a part of the vision and breaks no limit.
- **DRIFTING**: allowed, but it adds handwork, repeats polishing, or comes before something more important. Say what to
  cut or postpone.
- **OFF COURSE**: serves no part, or breaks a limit such as a gate, a spending guard or a store's rules. Stop, and ask the
  owner before going on.

Don't soften a verdict to please anyone, and don't look for faults to seem thorough. The owner has the last word: when
they choose to go on after OFF COURSE, record the choice in the spec. That covers the direction only. A gate or another
constitution rule changes only by amending the constitution.

## Where the result goes

- **New phase**: a "Vision check" section in its `spec.md`, before the owner is asked to approve it.
- **Pull request**: the first two lines of the verdict in its description.
- **Question from the owner**: the whole verdict in the reply.

When a phase finishes, propose an update to the "Today" column in `docs/VISION.md`.
