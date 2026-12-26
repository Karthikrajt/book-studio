# Gift shop

The owner's own shop for children's books, return gifts and toys. It is a separate product from Book Studio: outside customers use it,
it gets its own domain, and it never reads Book Studio's database, keys or drafts. Plan: `specs/038-gift-shop`.

Today it is one static landing page with sample products. Nothing can be bought yet.

## Folders

- `web/`: the page (React and Vite). `npm ci`, then `npm run dev`, `npm run build` or `npm test`.
- `web/public/walk/`: the walk through the shop, as numbered pictures. The scroll moves through them, and `web/src/film.js` draws the movement
  between two pictures with the help of `flow.webp`, a small map of how things move.
- `web/src/reactbits/`: two parts from React Bits, with their licence. They may be used on our site, but not resold or shared as a kit.
- `scenes/`: the Blender scripts that draw the walk and the sample product pictures. They never run on the website.

## Drawing the walk again

Needs Python 3.13, `pip install bpy==5.3.1 pillow opencv-python-headless`, and about two and a half hours on four processor cores. See `scenes/draw.sh`.
