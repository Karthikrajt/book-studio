# Implementation Plan: Gift shop landing page (Phase A)

**Status**: Draft, waiting for approval with the spec.

## The page, top to bottom

| Part | What it does | Movement |
| --- | --- | --- |
| 1. Gift | Heading, "Shop now", "Open the gift" | The ribbon loosens and the lid lifts |
| 2. Books | PDF books, "See books" | The camera glides with the scroll |
| 3. Toys | "See toys" | The same film goes on |
| 4. Return gifts | "Find return gifts" | The same film goes on |
| 5. Gift finder | Number of children, budget for each child | None |
| 6. New in the shop | Three sample products | None |
| 7. For parents, footer | Payment, PDF, safety, policies | None |

## How it looks real on a cheap phone

Live 3D on a phone can't draw fur, satin and soft window light like the pictures. So the 3D scenes are drawn in advance in Blender, as
a film of still frames, and the scroll moves through the frames. The phone only shows pictures. The visitor can't turn the camera
freely; that is the price. Live 3D (three.js) can come later on a product page, to turn a book.

## Look

- The owner chooses between two looks: **A, gifts at home** (wood, window light) and **B, colour studio** (deep teal, red ribbon).
- **Font**: Catamaran for headings and text (SIL OFL, hosted by us). It also has Tamil letters.
- **The one bold idea is the film.** Everything below it stays flat and quiet, so prices and buttons are easy to find.

## Tools

| Tool | Version | Licence | Why |
| --- | --- | --- | --- |
| Blender (`bpy`) | 5.3.1 | GPL; the pictures it makes are ours | Draws the scenes. It never runs on the website |
| GSAP with ScrollTrigger | 3.15.1 | Free for commercial sites, own licence | Moves the film with the scroll |
| Playwright | pinned at build | Apache 2.0 | Tests on phone and computer sizes |

Skills: `gsap` and `frontend-design` (added with this plan, read in full, text only). `threejs` is here for later product pages.

## Files

```
ecommerce/README.md          what the shop is and how it stays apart from Book Studio
ecommerce/web/               index.html, css, js, fonts, still pictures, film frames
ecommerce/scenes/            the Blender scripts that draw them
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
- **III (spending)**: no AI calls. **V (safe content)**: our own objects, no known characters.

## Pull requests

1. This plan, the skills and the pictures.
2. The page without 3D: layout, still pictures, gift finder, tests.
3. The film: opening, camera glide, fallbacks, tests.
