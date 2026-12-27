# Gift shop

The owner's own shop for children's books, return gifts and toys. It is a separate product from Book Studio: outside customers use it,
it will get its own domain, and it never reads Book Studio's database, keys or drafts. Plan: `specs/038-gift-shop`.
Until it has a domain it is at the server's main address, and Book Studio is under `/studio` (`specs/039-shop-address`).

Today it is one static page with sample products and a cart that stops before ordering. Nothing can be bought yet.
The design is in `specs/040-shop-redesign`.

## Folders

- `web/`: the page (React and Vite). `npm ci`, then `npm run dev`, `npm run build` or `npm test`.
  Products and prices are in `web/src/products.js`; the facts for parents are in `web/src/facts.jsx`. A fact added there shows on the page and in the footer.
- `web/src/rules.js` and `web/src/pricing.js`: the shop's rules and sums (26-book rule, gift prices, stock, order steps, smart pricing), without
  a screen, so a server can use the same ones later. `web/src/pages/`: every page except the home page. The demo keeps orders in the browser.
- `web/prerender.js`: writes the page's first look into `index.html` after the build.
- `scenes/`: `hero.py` makes the first screen and its two doors from the owner's three pictures. `children.py` cuts out the
  brothers and their three friends from the owner's two pictures of the children. The other scripts draw the cards, the promotion, the party table and the sample products in Blender. They never run on the website.

## Drawing the pictures again

Needs Python 3.13, `pip install bpy==5.3.1 pillow numpy`, the owner's pictures (the folder `gift-shop` in the project files), and about 15
minutes on four processor cores: `scenes/draw.sh <gift-shop folder>`. The earlier pages (a walk led by a ribbon, doors that opened as a film, a
striped shop front) and the children's film are in the Git history.

## Logo

Three versions of the owner’s logo, never redrawn: `logo-wide.webp` (header), `logo-emblem.webp` (door sign, back of the book, end of the page)
and `icon.png` (browser tab, phone home screen). All are in `web/public/pictures/`.
