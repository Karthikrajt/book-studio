# Gift shop

The owner's own shop for children's books, return gifts and toys. It is a separate product from Book Studio: outside customers use it,
it will get its own domain, and it never reads Book Studio's database, keys or drafts. Plan: `specs/038-gift-shop`.
Until it has a domain it is at the server's main address, and Book Studio is under `/studio` (`specs/039-shop-address`).

Today it is one static page with sample products and a cart that stops before ordering. Nothing can be bought yet.
The design is in `specs/040-shop-redesign`.

## Folders

- `web/`: the page (React and Vite). `npm ci`, then `npm run dev`, `npm run build` or `npm test`.
  Products and prices are in `web/src/products.js`; delivery, payment, returns and contact are in `web/src/facts.jsx`.
- `web/public/film/`: the children's film. The owner made it with Google Flow, and Google's small mark stays in the picture.
  Source: `gift-shop/children-animation` in the project files.
- `scenes/`: the Blender scripts that draw the shop front, doors, party table and sample products. They never run on the website.

## Drawing the pictures again

Needs Python 3.13, `pip install bpy==5.3.1 pillow`, and about 15 minutes on four processor cores. See `scenes/draw.sh`. `scenes/loop.py` makes a film loop and also needs ffmpeg and `opencv-python-headless`.
The first two pages (a walk led by a ribbon, then doors that open as a film) are in the Git history.
