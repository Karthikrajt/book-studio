---
name: impeccable
description: "Review or refine an existing page with one named pass: critique, audit, polish, layout, typeset, colorize, animate, adapt, clarify, harden, optimize and more. Use to check a shop or studio screen before shipping, or when the owner asks for one kind of improvement."
argument-hint: "[critique|audit|polish|layout|typeset|colorize|animate|adapt|clarify|harden|optimize|...] [page]"
license: Apache-2.0
---

# Impeccable

## Rules here

- `CLAUDE.md`, the constitution and the owner's words win over this skill. Book Studio's screens follow
  `docs/DESIGN-SYSTEM.md`, and the shop keeps its navy, sky, blue and yellow look: improve inside those looks. A new look needs
  the owner's yes.
- Keep `CLAUDE.md`'s rules on contrast, touch size, labels, fonts and the logo. Nothing scary or unsafe for children.
- No new packages or paid image tools without the owner's yes, and never invented reviews, ratings or customer numbers.
- This is the written part of Impeccable. Its program is left out (see `SOURCE.md`). Where a reference says to run
  `impeccable ...`, skip the command and do the check yourself: open the page with Playwright at 390 px and 1280 px wide, look
  at the screenshots, and read the code. Don't try to download or install it.
- Skip its report and snapshot files. Put the findings in the thread or the pull request, and say that the automatic detector
  did not run.
- Don't start subagents, even where a reference asks for them, unless the owner asked. Do both reviews yourself, one after the
  other.
- `DESIGN.md` in a reference means `docs/DESIGN-SYSTEM.md`, and `PRODUCT.md` means `docs/VISION.md` (for the shop,
  `docs/ecommerce/`). Don't create either file. Links to files that are not in `reference/` were left out.

## How to work

- **The brief wins.** Keep colours, fonts and looks the owner chose, even when a reference warns against them.
- **Refining keeps, redesigning replaces.** A refinement keeps the look, behaviour, words and everything outside its scope.
- Ask before replacing factual words or adding a claim.
- Look at the finished page at real sizes before calling it done, and fix problems together, not one at a time.

Know what the page is for, then read its guide:

- **Persuade** (`reference/mode-persuade.md`): the visitor decides, such as the shop's home and product pages.
- **Operate** (`reference/operate.md`, `reference/mode-operate.md`): someone does a job, such as Book Studio, the admin portal
  and checkout. Familiar and clear beats bold.
- **Read** (`reference/mode-read.md`): someone wants to understand, such as help and policy pages.

## Passes

Read the file of the pass you need, and `reference/craft-floor.md` before changing any screen. With no pass named, pick the one
that fits the request; ask only when two fit equally.

| Pass | What it does | Read |
|---|---|---|
| `shape` | Plan a screen before any code | `reference/shape.md` |
| `critique` | Design review with scores | `reference/critique.md` |
| `audit` | Accessibility, speed and phone-size checks | `reference/audit.md` |
| `polish` | Last quality pass before shipping | `reference/polish.md` |
| `bolder` | Make a safe or bland design stronger | `reference/bolder.md` |
| `quieter` | Calm a loud design | `reference/quieter.md` |
| `distill` | Remove what is not needed | `reference/distill.md` |
| `harden` | Errors, long texts, languages and edge cases | `reference/harden.md` |
| `onboard` | First use and empty screens | `reference/onboard.md` |
| `animate` | Movement with a purpose | `reference/animate.md` |
| `colorize` | Better use of colour | `reference/colorize.md` |
| `typeset` | Better type | `reference/typeset.md` |
| `layout` | Spacing, rhythm and order of importance | `reference/layout.md` |
| `delight` | Small touches people remember | `reference/delight.md` |
| `overdrive` | One ambitious effect | `reference/overdrive.md` |
| `clarify` | Clearer labels, words and error messages | `reference/clarify.md` |
| `adapt` | Fit phones, tablets and computers | `reference/adapt.md` |
| `optimize` | Faster pages | `reference/optimize.md` |
| `extract` | Turn repeats into shared parts | `reference/extract.md` |
