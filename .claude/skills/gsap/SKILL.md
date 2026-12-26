---
name: gsap
description: Animate web pages with GSAP (timelines, scroll-driven scenes, reduced motion). Use for the gift shop's landing page and other shop animation, such as the film that follows the scroll.
---

# Web animation with GSAP

For the gift shop (`ecommerce/`, spec `specs/038-gift-shop`). Book Studio's own screens don't need it.

| Topic | Read |
|---|---|
| Moving something, easing, reduced motion | `references/core.md` |
| Several moves in order, such as the gift box opening | `references/timeline.md` |
| Movement that follows the scroll, such as the opening film | `references/scrolltrigger.md` |
| Slow or jumpy pages | `references/performance.md` |

A reference may point to `gsap-NAME`. That is `references/NAME.md` here. The React, framework, plugin and utility files
were left out.

## Rules here

- `CLAUDE.md`, the constitution and the shop's spec win over the references. The references advise GSAP for every animation;
  use plain CSS when a simple hover or fade does the job.
- The landing page's film is a row of pictures: let GSAP change one number (the frame) and draw only when it changed.
- Never take over the scroll: no scroll locking, no snapping. Phones keep their own scrolling; Lenis is allowed on computers only.
- `prefers-reduced-motion`: show each scene's final picture, without movement.
- Host `gsap` 3.15.1 and ScrollTrigger yourself, pinned. GSAP itself is free for commercial websites under its own
  ["no charge" licence](https://gsap.com/standard-license), which is not MIT: keep its notice in the file.
- One example in `scrolltrigger.md` says `Max.max`. It should be `Math.max`.

## Source

Four unchanged files from https://github.com/greensock/gsap-skills at commit `aed9cfd3277740755f6bfc1155c7aa645403b760`
(MIT, `references/LICENSE`), each renamed from `skills/gsap-NAME/SKILL.md`. Text only: no scripts and nothing to install.
