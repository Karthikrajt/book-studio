# Gift shop

The owner's own shop for children's books, return gifts and toys. It is a separate product from Book Studio: outside customers use it,
it will get its own domain, and it never reads Book Studio's database, keys or drafts. Plan: `specs/038-gift-shop`.
Until it has a domain it is at the server's main address, and Book Studio is under `/studio` (`specs/039-shop-address`).

Today it is one static landing page with sample products. Nothing can be bought yet.

## Folders

- `web/`: the page (React and Vite). `npm ci`, then `npm run dev`, `npm run build` or `npm test`.
- `web/public/film/`: the children's film, one part that plays once and one that loops. The owner made it with Google Flow, and Google's
  small mark stays in the picture. Source: `gift-shop/children-animation` in the project files.
- `web/public/doors/`: the three doors, as numbered pictures. The scroll moves through them, and `web/src/film.js` draws the movement
  between two pictures with the help of `flow.webp`, a small map of how things move.
- `web/src/reactbits/`: a part from React Bits, with its licence. It may be used on our site, but not resold or shared as a kit.
- `scenes/`: the Blender scripts that draw the walk and the sample product pictures. They never run on the website.

## Drawing the doors again

Needs Python 3.13, `pip install bpy==5.3.1 pillow opencv-python-headless`, and about an hour on four processor cores.
See `scenes/draw.sh`. The first landing page, a walk through a shop led by a ribbon, is in the Git history (`scenes/walk.py`).
