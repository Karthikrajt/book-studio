# Gift shop

The owner's own shop for children's books, return gifts and toys, with its admin portal. Outside customers use it, with accounts apart from
Book Studio's. The pages are here; the server side is in the `Shop` folders under `src/`. Everything about it: [`docs/ecommerce`](../docs/ecommerce).
Until it has a domain it is at the server's main address, and Book Studio is under `/studio` (`specs/039-shop-address`).

Until a real product is on sale it shows samples, and nothing can be ordered.
The design is in `specs/040-shop-redesign`.

## Folders

- `web/`: the page (React and Vite). `npm ci`, then `npm run dev`, `npm run build` or `npm test`.
  `npm run test:full` tries the whole shop with the real server. The sample products and prices are in `web/src/products.js`; the facts for parents are in `web/src/facts.jsx`. A fact added there shows on the page and in the footer.
- `web/src/api.js`: every call to the server. `web/src/rules.js`: the gift pack's rules (26 books and so on). `web/src/pages/`: every page except the home page.
- `web/src/admin/` and `web/admin/`: the admin portal, a page of its own that customers never load.
- `web/prerender.js`: writes the first look into `index.html` (with samples) and `open.html` (sent once real products are on sale) after the build.
- `web/src/newyear/`: the New Year on the first screen (`specs/051-new-year`), set up in the admin portal.
- `scenes/`: `hero.py` makes the first screen and its two doors from the owner's three pictures. `children.py` cuts out the
  brothers and their three friends from the owner's two pictures of the children. The other scripts draw the cards, the promotion, the party table and the sample products in Blender. `new_year.py` draws the castle on the storybook and `new_year_people.py` cuts out Grandpa and Grandma.
  They never run on the website.

## Drawing the pictures again

Needs Python 3.13, `pip install bpy==5.3.1 pillow numpy`, the owner's pictures (the folder `gift-shop` in the project files), and about 15
minutes on four processor cores: `scenes/draw.sh <gift-shop folder>`. The earlier pages (a walk led by a ribbon, doors that opened as a film, a
striped shop front) and the children's film are in the Git history.

## Logo

Three versions of the owner’s logo, never redrawn: `logo-wide.webp` (header), `logo-emblem.webp` (door sign, back of the book, end of the page)
and `icon.png` (browser tab, phone home screen). All are in `web/public/pictures/`.
