// The doors are a row of pictures drawn in Blender (ecommerce/scenes/doors.py). Time runs from 0 to END: out of the
// clouds, then from door to door, and each one swings open.
export const END = 130;

export const SETS = {
  phone: { folder: 'phone', width: 540, height: 960, count: 167 },
  wide: { folder: 'wide', width: 1120, height: 630, count: 167 },
};

// flow.webp: one small map of the movement for each pair of pictures (made by ecommerce/scenes/flow.py).
export const FLOW = { columns: 16, tile: [96, 54], range: 0.2 };

// One picture for every step of time, and two while a door swings, because its edge moves fast.
const SWINGS = [28, 60, 92];
export const TIMES = [];
for (let t = 0; t <= END; t++) {
  TIMES.push(t);
  if (SWINGS.some(s => t >= s && t < s + 12)) TIMES.push(t + 0.5);
}

/** The place in the row of pictures at a time, such as 12.4: 0.4 of the way from picture 12 to 13. */
export const placeAt = time => {
  if (time >= END) return TIMES.length - 1;
  if (time <= 0) return 0;
  const next = TIMES.findIndex(t => t > time);
  return next - 1 + (time - TIMES[next - 1]) / (TIMES[next] - TIMES[next - 1]);
};
export const frameAt = time => Math.round(placeAt(time));

export const frameUrl = (set, n) => `./doors/${set.folder}/${String(n).padStart(3, '0')}.webp`;
export const flowUrl = set => `./doors/${set.folder}/flow.webp`;

// Each stop: when its words show (from, to), where its link lands (at), and its words.
export const STOPS = [
  { id: 'doors', from: 5, to: 21, at: 13, title: 'Which door first?', text: 'Every door opens to a different kind of gift.' },
  { id: 'books', from: 34, to: 51, at: 44, title: 'Books', text: 'Buy the PDF tonight, print it at home. From ₹49.', action: 'See books', link: '#new' },
  { id: 'toys', from: 66, to: 83, at: 76, title: 'Toys', text: 'Wooden and soft toys, chosen for little hands.', action: 'See toys', link: '#new' },
  { id: 'return-gifts', from: 98, to: 115, at: 108, title: 'Return gifts', text: 'Ready-packed for every small guest, from ₹45 a child.', action: 'Find return gifts', link: '#finder' },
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
