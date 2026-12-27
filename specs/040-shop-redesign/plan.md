# Implementation Plan: The gift shop, redesigned

| Part | What it does | Movement |
| --- | --- | --- |
| Shop front | What we sell, two buttons, the four children behind the shop window | The film; toys on the sill shift with the mouse |
| Pick a door | Books, Toys, Return gifts, with the lowest price | Each door swings open with the scroll |
| On the shelf | All products with price tags, filter by kind | A product leans under the mouse and flies into the cart |
| The book | Turn it by finger or with Front and Back | CSS 3D |
| Party table | Age, number, budget; a gift for every guest | Gifts drop into place |
| Good to know, footer | Delivery, paying, returns, privacy, contact | None |

- **Look**: the brand's own logo, names and characters. Navy `#1d1f6b`, red `#c8102e`, marigold `#ffc21f`, sky `#dcefff`; blue for books,
  green for toys, purple for return gifts. Baloo Thambi 2 for headings and Catamaran for text (both SIL OFL, both with Tamil letters).
- **3D made simpler**: the pictures are drawn in advance in Blender, and the browser only turns flat pictures in space. The live 3D book
  (three.js, React Three Fiber), the scroll films (GSAP, Lenis) and the React Bits part are gone. The page now works on phones without 3D
  graphics, and four packages are gone.
- **New package**: `@fontsource-variable/baloo-thambi-2`, a font file we host ourselves.
- **Kept**: relative addresses, no cookies, nothing loaded from other sites. The cart is one entry in the browser's own storage; prices
  always come from `products.js`, never from what was stored.
- **Weight**: page under 1 MB, film about 2 MB, which loads after the page and not at all with the data saver on.

## Constitution check

Only `ecommerce/` changes. No gate, spending guard, store rule, database or AI call is touched. A merge deploys the shop, so it waits for
the owner's yes.
