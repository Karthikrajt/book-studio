# Implementation Plan: The gift shop with blue doors

| Part | What it does | Movement |
| --- | --- | --- |
| First screen | Headline, one sentence, "Explore gifts" | The doors swing open once; the lantern and two stars glow softly |
| Three cards | Books, Toys, Return gifts, with the lowest price | A card lifts under the mouse |
| Products | All products, filter by kind | A product leans under the mouse and flies into the cart |
| The book | Turn it by finger or with Front and Back | CSS 3D |
| Return gift finder | Age, number, budget; a gift for every guest | Gifts drop into place |
| Good to know, footer | Delivery, paying, returns, privacy, contact | None |

- **How the doors work**: the owner made three pictures (a wide and a tall scene with an empty doorway, and one door). Two round-topped
  doors can't fill an arched doorway, so `scenes/hero.py` builds each half again from the wood, glass and handle of the door picture, cut
  along the arch. The browser swings the two flat pictures on their hinges with CSS. No 3D library.
- **Look**: tokens at the top of `styles.css`. Navy `#14234f`, cream `#fdf6ea`, red `#d8372f` (4.7:1 with white), touches of yellow, green
  and sky blue. Fredoka for headings and Nunito for text, the fonts of our printed books (both SIL OFL, hosted by us), in six
  sizes.
- **Packages**: `@fontsource-variable/fraunces` replaces `baloo-thambi-2`. GSAP, Lenis, three.js, React Three Fiber and React Bits are gone.
- **First look without the script**: `prerender.js` writes the page's first look into `index.html` after the build, so the shop front shows
  before the script arrives, and the script then wakes it up without a jump.
- **Weight**: under 1 MB in all. The scenes are AVIF, with WebP for older browsers. The children's film is off the page.
- **Speed on 2026-12-27** (Lighthouse on a cloud computer): phone 91 (84 before), computer 100; accessibility 100. On its slow-phone
  setting the main picture shows after 3.4 seconds (4.3 before). The target of 2.5 seconds is not met.

## Constitution check

Only `ecommerce/` changes. No gate, spending guard, store rule, database or AI call is touched. A merge deploys the shop, so it waits for
the owner's yes.
