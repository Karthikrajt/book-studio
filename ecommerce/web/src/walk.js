// The walk is a row of pictures drawn in Blender (ecommerce/scenes). Time runs from 0 to END:
// 0 to 42 the gift opens, 42 to 153 the ribbon leads through the shop, then the last picture rests.
export const END = 162;
const SHOP = 42;

export const SETS = {
  phone: { folder: 'phone', width: 480, height: 854, step: 0.8, count: 254 },
  wide: { folder: 'wide', width: 1120, height: 630, step: 1, count: 226 },
};

// flow.webp: one small map of the movement for each pair of pictures (made by ecommerce/scenes/flow.py).
export const FLOW = { columns: 16, tile: [96, 54], range: 0.2 };

/** The place in the row of pictures at a time, such as 12.4: 0.4 of the way from picture 12 to 13. */
export const placeAt = (set, time) => {
  let n;
  if (time < 2) n = time;
  else if (time < 38) n = 2 + (time - 2) * 3; // the gift opens fast, so it has three times the pictures
  else if (time < SHOP) n = 110 + time - 38;
  else n = 114 + (time - SHOP) / set.step;
  return Math.max(0, Math.min(set.count - 1, n));
};
export const frameAt = (set, time) => Math.round(placeAt(set, time));

export const frameUrl = (set, n) => `./walk/${set.folder}/${String(n).padStart(3, '0')}.webp`;

// Each stop: when its words show (from, to), where its link lands (at), and its words.
export const STOPS = [
  { id: 'top', from: -9, to: 15, at: 0, title: 'Gifts children love to open', text: 'Books, toys and return gifts, delivered across India.' },
  { id: 'books', from: 53, to: 77, at: 65, title: 'Books', text: 'Buy the PDF tonight, print it at home. From ₹49.', action: 'See books' },
  { id: 'toys', from: 80, to: 101, at: 90, title: 'Toys', text: 'Wooden and soft toys, chosen for little hands.', action: 'See toys' },
  { id: 'return-gifts', from: 104, to: 125, at: 113, title: 'Return gifts', text: 'Ready-packed for every small guest, from ₹50 a child.', action: 'Find return gifts' },
  { id: 'shop', from: 137, to: 999, at: 158, title: 'Tied and ready', text: 'Choose a gift, and we pack it for you.', action: 'Shop now' },
];

// Loads the pictures coarse first, so a fast scroll always has something near to show.
export function loadOrder(count) {
  const order = [];
  const seen = new Set();
  for (const gap of [16, 8, 4, 2, 1])
    for (let n = 0; n < count; n += gap) if (!seen.has(n)) { seen.add(n); order.push(n); }
  return order;
}

export function nearestLoaded(pictures, n) {
  for (let d = 0; d < pictures.length; d++) {
    if (pictures[n - d]) return n - d;
    if (pictures[n + d]) return n + d;
  }
  return -1;
}
