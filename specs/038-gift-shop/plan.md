# Implementation Plan: Gift shop landing page (Phase A)

**Status**: Draft, waiting for approval with the spec.

## The page, top to bottom

| Part | What it does | 3D |
| --- | --- | --- |
| 1. Gift box | Heading, "Shop now", "Ride the gift train" | The box opens once |
| 2. Books stop | PDF books, "See books" | Train arrives with the scroll |
| 3. Toys stop | "See toys" | Same scene, camera moves |
| 4. Return gifts stop | "Find return gifts" | Same scene, camera moves |
| 5. Gift finder | Number of children, budget for each child | None |
| 6. New in the shop | Four sample products | None |
| 7. For parents, footer | Payment, PDF, safety, policies | None |

One 3D scene sits behind parts 1 to 4. It stops drawing when it is off the screen or nothing moves.

## Look

- **Colours from the logo**: sky `#4FB7F5`, navy text `#17336B`, red buttons `#E3262B`, sunshine `#FFC21F`, blue `#1F5FD6`, grass `#86D35A`.
- **Fonts**: Baloo 2 for headings and buttons, Nunito for text (both SIL OFL, hosted by us).
- **The one bold idea is the gift train.** Everything below it stays flat and quiet, so prices and buttons are easy to find.

## Tools

| Tool | Version | Licence | Why |
| --- | --- | --- | --- |
| three.js | 0.188.0 | MIT | The 3D scene |
| GSAP with ScrollTrigger | 3.15.1 | Free for commercial sites, own licence | The opening and the scroll-led ride |
| esbuild | pinned at build | MIT | Packs only the parts we use |
| Playwright | pinned at build | Apache 2.0 | Tests on phone and computer sizes |

Skills: `threejs` (already here), `gsap` and `frontend-design` (added with this plan, read in full, text only).

## Files

```
ecommerce/README.md          what the shop is and how it stays apart from Book Studio
ecommerce/web/               index.html, css, js, fonts, still pictures
ecommerce/tests/             Playwright tests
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
- **III (spending)**: no AI calls. **V (safe content)**: own shapes, no known characters.

## Pull requests

1. This plan, the skills and the pictures.
2. The page without 3D: layout, still pictures, gift finder, tests.
3. The 3D scene: opening, train ride, fallbacks, tests.
