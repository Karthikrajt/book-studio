# Implementation Plan: Gift shop landing page (Phase A)

**Status**: Approved by the owner on 2026-12-27 (Phase A only).

## The page, top to bottom

| Part | What it does | Movement |
| --- | --- | --- |
| 1. Gift | Heading, "Shop now", "Open the gift" | The bow unties, the ribbon flies up, the lid lifts, and you go inside |
| 2. Books | PDF books, "See books" | You are in a real-looking shop. The ribbon leads you to the book shelf |
| 3. Toys | "See toys" | The camera turns to the toy shelf |
| 4. Return gifts | "Find return gifts" | The camera turns to the return gifts |
| 5. Your gift | "Shop now" | The ribbon ties itself into a bow on a gift |
| 6. Turn a book | A book you can turn with a finger | Live 3D, follows the finger |
| 7. Gift finder, new products | Children, budget, three sample products | Small effects only |
| 8. For parents, footer | Payment, PDF, safety, policies | None |

## How it looks real on a cheap phone

A cheap phone can't draw a shop full of fur, silk and warm light live. So the walk is drawn in advance in Blender, as a row of still
pictures, and the scroll moves through them. A published project moved [from video to such pictures](https://tympanus.net/codrops/2025/10/16/creating-smooth-scroll-synchronized-animation-for-optikka-from-html5-video-to-frame-sequences/)
because video stuttered on phones. A first version stepped visibly on the owner's phone, because things moved up to a tenth of the
screen from one picture to the next. Now a small map of the movement comes with each pair, and the phone's graphics chip draws every
position in between. The visitor can't leave the path of the walk; the book in part 6 is the live 3D part.

## Look

- **The one bold idea is the ribbon.** One red ribbon runs through the whole walk, from the opened gift to the bow at the end.
- **Colours**: deep green walls, warm oak shelves with small lights, red satin, cream.
- **Font**: Catamaran for headings and text (SIL OFL, hosted by us). It also has Tamil letters.
- Below the walk the page stays flat and quiet, so prices and buttons are easy to find.

## Tools (all free, checked 2026-12-26)

| Tool | Version | Licence | Decision |
| --- | --- | --- | --- |
| Blender (`bpy`) | 5.3.1 | GPL; the pictures it makes are ours | Use: draws the walk. It never runs on the website |
| GSAP with ScrollTrigger | 3.15.1 | Free for commercial sites, own licence | Use: ties the walk to the scroll |
| React | 19.3.1 | MIT | Use: builds the page. React Bits and 3D React need it |
| React Bits | copied, commit noted | MIT with a rule against reselling the parts | Use two: heading words, product cards |
| React Three Fiber (3D React) | 9.8.2 | MIT | Use only for the book you can turn, loaded when the visitor gets there |
| three.js | 0.188.0 | MIT | Comes with React Three Fiber |
| Lenis | 1.3.32 | MIT | Use on computers only, for a soft mouse wheel. Phones keep their own scrolling |
| Playwright | pinned at build | Apache 2.0 | Tests |

A developer reported [slower scrolling on phones](https://github.com/darkroomengineering/lenis/discussions/431) with 3D React, GSAP and
Lenis running together. That is why the walk is not live 3D, and why Lenis stays off on phones.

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

`deploy.yml` skips changes that touch only `ecommerce/`. The page is plain files, so it can move into the real shop in Phase B.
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
3. The walk: opening, ribbon, shelves, fallbacks, tests.
4. The book you can turn, and the small effects.
