# Implementation Plan: Gift shop landing page (Phase A)

**Status**: Approved by the owner on 2026-12-27 (Phase A only). The page and tools below are replaced by [`040`](../040-shop-redesign/plan.md).

## The page, top to bottom

| Part | What it does | Movement |
| --- | --- | --- |
| 1. The children | Heading, "Open the doors" | A film that opens from clouds and loops. Scrolling flies in, and clouds rush past at different depths |
| 2. Three doors | Books, Toys, Return gifts | The camera goes from door to door. Each swings open, and its things hop in |
| 3. New products | Six sample products | Each stands in front of its tile and leans with the mouse, or with the scroll |
| 4. Turn a book | A book you can turn with a finger | Live 3D, follows the finger |
| 5. Return gift helper | Age, children and budget give matching gifts | The answers hop in, gifts float beside them |
| 6. For parents, footer | Payment, PDF, safety, policies | A teddy floats |

## How it looks real, and stays smooth on a cheap phone

A cheap phone can't draw fur, silk and soft light live. So the doors are drawn in advance in Blender, as a row of still pictures, and
the scroll moves through them. A published project moved [from video to such pictures](https://tympanus.net/codrops/2025/10/16/creating-smooth-scroll-synchronized-animation-for-optikka-from-html5-video-to-frame-sequences/)
because video stuttered on phones. The first page still stepped visibly on the owner's phone, because things moved up to a tenth of the
screen from one picture to the next. Now a small map of the movement comes with each pair, and the phone's graphics chip draws every
position in between. Only the pictures near the visitor stay unpacked, so the memory stays small. The children's film plays by itself,
so it does not depend on the scroll.

## Look

- **The idea: one world in the clouds.** The clouds of the children's film become the way to the doors, and the edges between the parts.
- **Colours** come from the children's film: ink `#1f1650`, blue `#1b4fc6`, purple `#5b1f95`, pink `#d0144f`, sun `#ffcb2e`, cloud white `#fdfafc`.
- **Font**: Catamaran for headings and text (SIL OFL, hosted by us). It also has Tamil letters.

## Tools (all free, checked 2026-12-26)

| Tool | Version | Licence | Decision |
| --- | --- | --- | --- |
| Blender (`bpy`) | 5.3.1 | GPL; the pictures it makes are ours | Use: draws the doors, clouds and sample products. It never runs on the website |
| GSAP with ScrollTrigger | 3.15.1 | Free for commercial sites, own licence | Use: ties the films to the scroll |
| React | 19.3.1 | MIT | Use: builds the page. React Bits and 3D React need it |
| React Bits | copied, commit noted | MIT with a rule against reselling the parts | Use one: heading words |
| React Three Fiber (3D React) | 9.8.2 | MIT | Use only for the book you can turn, loaded when the visitor gets there |
| three.js | 0.188.0 | MIT | Comes with React Three Fiber |
| Lenis | 1.3.32 | MIT | Use on computers only, for a soft mouse wheel. Phones keep their own scrolling |
| Playwright | pinned at build | Apache 2.0 | Tests |

A developer reported [slower scrolling on phones](https://github.com/darkroomengineering/lenis/discussions/431) with 3D React, GSAP and
Lenis running together. That is why the doors are not live 3D, and why Lenis stays off on phones.

Skills: `threejs` (already here), `gsap` and `frontend-design` (added with this plan, read in full, text only). Two more were looked at
and left out: [claudedesignskills](https://github.com/freshtechbro/claudedesignskills), which repeats what these cover, and
[awwwards-3d](https://github.com/tsogjavklann/awwwards-3d), which is made for older versions of three.js and GSAP.

## Files

```
ecommerce/README.md          what the shop is and how it stays apart from Book Studio
ecommerce/web/               the React page, made into plain files; fonts, still pictures, film pictures
ecommerce/scenes/            the Blender scripts that draw them
ecommerce/web/tests/         Playwright tests
.github/workflows/shop.yml   builds and tests the shop when ecommerce/ changes
```

`deploy.yml` puts the built page in Book Studio's release ([039](../039-shop-address/plan.md)). The page is plain files, so it can move into the real shop in Phase B.
The Phase B shop is planned as ASP.NET Core with ordinary server-made pages: the same language as Book Studio, and good for search
engines. It gets its own database and its own system user.

## Where it runs

Phase A goes to a private preview link for the owner. The public site needs a domain in the owner's name. The hosting choice
(free static hosting, or a separate site on the present server) is made then.

## Constitution check

- **I (improve, never rebuild)**: Book Studio's code does not change in Phase A, except that the deploy skips shop-only changes.
- **II (three gates)**: no book is published. In Phase B the shop is a store like the others, behind Gate 3.
- **III (spending)**: no AI calls. **V (safe content)**: our own objects, no known characters.

## Pull requests

1. This plan, the skills and the pictures.
2. The page without 3D: layout, still pictures, gift finder, tests.
3. The films: opening, doors, fallbacks, tests.
4. The book you can turn, and the small effects.
