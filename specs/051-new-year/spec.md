# Spec 051: New Year 2027 in the gift shop

**Asked by the owner on 2026-12-28**, with a full brief ("Magical New Year 2027 Experience … Build a complete working implementation"), and the
same day: "and move to live.. do not wait for me".

## What it must do

1. Until 1 January 2027, 0:00 in India, the shop's first screen is a countdown: a storybook lies open under the night sky, a castle has risen
   from its pages, and the brand's own characters stand in front of it.
2. At midnight it becomes the celebration by itself, without a reload: the numbers go, fireworks, confetti, the characters hop, a golden 2027, the
   welcome, the button to the shop. After 72 hours the blue doors come back by themselves.
3. It never blocks anything: products, search, cart, checkout, payment and accounts work as always. The other pages only get one narrow line; the
   checkout, order and sign-in pages get nothing.
4. The admin portal has none of it. It only gets a page to set it up (Setup, New Year) with a live preview.
5. It takes all its colours from the shop. It follows whoever asks for less motion, fits every screen and stays under 1 MB.

## The shop opens with the New Year (asked for on 2026-12-29)

The owner: "We are going 2 lauch at year only... Only count will their.. only for admin they will the store".

6. Until the New Year begins, visitors and customers get the logo and the countdown, whatever address they open. The server decides this, not the
   page: `/` sends `soon.html`, product pages and the built pages lead to `/`, and products, checkout, questions and new accounts answer 403.
7. Whoever is signed in to the admin portal sees the whole shop on the same address, with a line that says that visitors don't.
8. At midnight the celebration begins and the shop appears around it by itself, within a few seconds, without a reload.
9. The switch is "The shop opens with the New Year" (`OnlyCountdown`, on by default). It holds only while the countdown runs. The admin portal, its
   sign-in, order links and the payment and courier companies' messages never close. It replaces point 3 until the opening.

## What we found first

- **Characters:** Dishu, Ruva, Prithvik, Prithviksha and the little boy are in the shop already. Grandpa and Grandma are the owner's own pictures in
  Book Studio (`Infrastructure/Characters/Pictures`); they were cut out, not redrawn. Grandpa and the little boy wave: the arm is a piece of the
  same picture that turns around the elbow.
- **Colour themes:** the shop has one theme (the tokens at the top of `styles.css`) and no way for customers to change it. The New Year reads those
  tokens at every moment, so a theme added later works without a change. We did not build a theme switcher.
- **Animation library:** the shop has none. CSS and two small canvases do the work; no new package.

## How

- `Core/Shop/NewYear.cs`: the settings, their check, and which phase it is. Saved as JSON in the existing `shop.Settings` table (key `new-year`), so
  there is no migration. `GET/PUT /api/v1/admin/new-year` needs the right "Coupons and promotions". `GET /api/v1/shop` gives visitors the moments
  and the server's clock, so a wrong clock on a phone doesn't matter.
- `ecommerce/web/src/newyear/`: `rules.js` (times and places, no screen), `clock.js` (hooks), `NewYearExperience`, `MagicalCountdown` with
  `FlipCountdownNumber`, `MagicalBackground`, `CharacterCelebration`, `Fireworks`, `Confetti`, `NewYearWelcome`, `preview.js`.
- `prerender.js` also builds `index-` and `open-` pages for both phases, and `ShopPages` sends the right one, so the first look is already the night sky.
- The preview is the real shop in a frame (`/?new-year-preview`). Only that address may be framed, and only by the shop's own pages.
- Pictures: `ecommerce/scenes/new_year.py` (Blender) and `new_year_people.py`.
- Developers: `npm run dev`, then `/?simulate=last` (ten seconds to midnight) or `/?simulate=party`. It isn't in the built shop.

## Checks

`ShopNewYearTests`, `tests/new-year.spec.js` (time, India's midnight, the change without a reload, colours, screens, less motion, accessibility,
weight) and `full/full.spec.js`, which sets the celebration on and then runs the whole shop and admin portal during it.

## Next year

Setup, New Year: new dates and words. The board and the golden year follow the date.

## Vision check

DRIFTING, like phases 44 to 49: it is decoration for the shop, not book making. It breaks no limit, calls no AI, costs nothing to run and skips no
gate. The owner asked for it.

The opening with the New Year (2026-12-29): DRIFTING for the same reason. It protects the shop where books are sold (V4) from being seen half ready.
Watch: at midnight the shop opens with whatever is in it, samples included, until the owner adds products and opens it for orders.
