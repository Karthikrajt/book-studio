// The products. Until the owner puts real ones on sale in the admin portal, the page shows these samples: only the Kaanum Pongal
// cover is real, and nobody can order them. setCatalogue() puts the real ones in their place.
export const KINDS = {
  books: { name: 'Books', icon: 'book', text: 'Colouring books to print at home.', see: 'See books' },
  toys: { name: 'Add-ons', icon: 'train', text: 'Little toys to give alone or with a book.', see: 'See add-ons' },
  gifts: { name: 'Return gifts', icon: 'gift', text: 'One small gift for every party guest.', see: 'See gifts' },
};

// gaps: what the owner still has to tell us. Not shown, but needed before the thing can be sold.
// tall: how much of the shelf it fills, so a train is not as high as a teddy.
export const PRODUCTS = [
  { id: 'book', kind: 'books', pdf: true, name: 'Kaanum Pongal colouring book', price: 79, tall: 0.94, about: 'Dishu and Ruva go on a Kaanum Pongal picnic with the family.', gets: ['One PDF file to print at home', 'Nothing is sent by post'], gaps: ['Number of pages'], age: '4 and up', ages: ['4', '7'], theme: 'Festivals', language: 'Tamil and English title',
    // The same book on paper. Return gift packs always take a printed book.
    variants: [
      { id: 'book-a5', name: 'Kaanum Pongal colouring book, printed A5', label: 'Printed, A5', price: 99, size: 'A5' },
      { id: 'book-a4', name: 'Kaanum Pongal colouring book, printed A4', label: 'Printed, A4', price: 149, size: 'A4' },
    ] },
  { id: 'teddy', kind: 'toys', name: 'Brown teddy', price: 199, tall: 1, about: 'A soft teddy with a red ribbon.', gets: ['One teddy'], gaps: ['Size', 'Material', 'Safe age'], ages: ['1', '4', '7'] },
  { id: 'potli', kind: 'gifts', each: true, name: 'Silk potli gift bags', price: 60, tall: 0.8, singles: ['potli-1', 'potli-2', 'potli-3'], about: 'Bright drawstring bags with gold trim.', gets: ['One bag for each child, in mixed colours'], gaps: ['Size', 'What is inside'], ages: ['1', '4', '7'] },
  { id: 'rings', kind: 'toys', name: 'Wooden stacking rings', price: 149, tall: 0.9, about: 'Five rings to stack, from big to small.', gets: ['One stand and five rings'], gaps: ['Size', 'Safe age'], ages: ['1'] },
  { id: 'train', kind: 'toys', name: 'Little wooden train', price: 189, tall: 0.42, about: 'An engine with two wagons.', gets: ['One engine and two wagons'], gaps: ['Size', 'Safe age'], ages: ['1', '4'] },
  { id: 'gift', kind: 'gifts', each: true, name: 'Ready-packed gift box', price: 99, tall: 0.74, about: 'A wrapped box with a ribbon, ready to hand out.', gets: ['One box for each child'], gaps: ['Size', 'What is inside'], ages: ['4', '7'] },
  { id: 'mini-potli', kind: 'gifts', each: true, name: 'Small potli bag', price: 45, tall: 0.72, about: 'One small drawstring bag.', gets: ['One bag for each child'], gaps: ['Size', 'What is inside'], ages: ['1', '4', '7'] },
];

const printed = PRODUCTS.flatMap(p => (p.variants ?? []).map(v => ({ ...p, pdf: false, variants: undefined, of: p.id, picture: p.id, gets: ['One printed book', 'It is sent by post'], ...v })));
/** Everything with its own price and stock: the products, and each printed size of a book. */
export const ITEMS = [...PRODUCTS, ...printed].map(p => ({ ...p, sample: true }));

let [items, live] = [ITEMS, false];
/** True when the products are real ones from the shop's server. */
export const isLive = () => live;

const lines = text => (text ?? '').split('\n').map(l => l.trim()).filter(Boolean);
/** Which of the three age groups a range such as "4-8" touches. Without a range it fits everyone. */
export const agesOf = range => {
  const [low, high] = (range ?? '').match(/\d+/g)?.map(Number) ?? [];
  if (low === undefined) return ['1', '4', '7'];
  const top = high ?? 99;
  return [['1', 1, 3], ['4', 4, 6], ['7', 7, 10]].filter(([, a, b]) => low <= b && top >= a).map(([id]) => id);
};
const fromServer = p => {
  const base = {
    productId: p.id, slug: p.slug, kind: KINDS[p.kind] ? p.kind : 'gifts', category: p.category, about: p.shortDescription, words: p.description, gets: lines(p.contents), age: p.ageRange, ages: agesOf(p.ageRange),
    theme: p.theme, language: p.language, url: p.images[0]?.url, images: p.images, rating: p.rating, reviews: p.reviews, disclosure: p.aiDisclosure, each: p.kind === 'gifts', tall: 0.9,
  };
  const all = p.variants.map((v, i) => ({
    ...base, id: v.id, name: i === 0 ? p.name : `${p.name}, ${v.name}`, label: v.name, price: v.price, before: v.before, pdf: v.isDigital, available: v.available, isbn: v.isbn,
    measure: v.isDigital || !v.lengthCm || !v.widthCm ? undefined : [v.lengthCm, v.widthCm, v.heightCm].filter(Boolean).join(' × ') + ' cm', ...(i > 0 && { of: p.variants[0].id }),
  }));
  return all.map((v, i) => (i === 0 ? { ...v, variants: all.slice(1) } : v));
};
/** Puts the shop's real products in place of the samples. */
export const setCatalogue = products => {
  items = products.flatMap(fromServer);
  live = true;
};

export const byId = id => items.find(p => p.id === id);
export const bySlug = slug => items.find(p => !p.of && (p.slug ?? p.id) === slug);
export const onSale = () => items.filter(p => !p.of);
/** The product's own page. */
export const pageOf = p => `#/product/${p.slug ?? p.of ?? p.id}`;
export const picture = p => p.url ?? (p.slug ? './pictures/icon.png' : `./pictures/${p.picture ?? p.id}.webp`);
/** The picture for a large view. The sample book shows its whole cover there. */
export const bigPicture = p => (p.sample && (p.of ?? p.id) === 'book' ? './pictures/kaanum-pongal.webp' : picture(p));
export const format = p => (p.pdf ? 'PDF to print' : p.size ? `Printed, ${p.size}` : p.kind === 'books' ? 'Printed book' : p.kind === 'toys' ? 'Add-on' : 'Ready gift');
/** The book of the home page's own part. */
export const mainBook = () => onSale().find(p => p.kind === 'books' && picture(p));
export const from = kind => Math.min(...onSale().filter(p => p.kind === kind).map(p => p.price));
export const rupees = n => `₹${n.toLocaleString('en-IN', Number.isInteger(n) ? {} : { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;

export const AGES = [
  { id: '1', label: '1 to 3' },
  { id: '4', label: '4 to 6' },
  { id: '7', label: '7 to 10' },
];
export const CHILDREN = [10, 20, 30, 50];
export const MOST_CHILDREN = 60;
export const BUDGETS = [
  { id: 'low', label: 'Up to ₹50', to: 50 },
  { id: 'mid', label: 'Up to ₹100', to: 100 },
  { id: 'high', label: 'Up to ₹200', to: 200 },
];

/** The gifts that suit the age and the budget for each child, dearest first. A PDF can't be handed to a guest, so it is left out. */
export const matches = (age, budget) =>
  onSale().filter(p => !p.pdf && p.ages.includes(age.id) && p.price <= budget.to).sort((a, b) => b.price - a.price).slice(0, 4);

export const total = cart => Object.entries(cart).reduce((sum, [id, n]) => sum + (byId(id)?.price ?? 0) * n, 0);
export const count = cart => Object.values(cart).reduce((a, b) => a + b, 0);

/** The cart in the shop's order of kinds: [{ kind, name, icon, lines: [[product, how many]] }]. Kinds with nothing in them are left out. */
export const byKind = cart => Object.entries(KINDS)
  .map(([kind, k]) => ({ kind, name: k.name, icon: k.icon, lines: Object.entries(cart).map(([id, n]) => [byId(id), n]).filter(([p]) => p?.kind === kind) }))
  .filter(g => g.lines.length);

/** The cart after a change. A PDF is one file, so it is never in the cart twice. */
export const withAmount = (cart, id, n) => {
  const amount = Math.min(byId(id)?.pdf ? 1 : 200, n);
  if (amount > 0) return { ...cart, [id]: amount }; // a line keeps its place
  const { [id]: _, ...rest } = cart;
  return rest;
};

/** Reads a saved cart and drops anything that is not a product any more. */
export const cleanCart = saved => {
  if (!saved || typeof saved !== 'object' || Array.isArray(saved)) return {};
  return Object.fromEntries(Object.entries(saved)
    .filter(([id, n]) => byId(id) && Number.isInteger(n) && n > 0)
    .map(([id, n]) => [id, Math.min(byId(id).pdf ? 1 : 200, n)]));
};

// The table top in party.webp: far left, far right, near right, near left, as parts of the picture (printed by scenes/party.py).
const TABLE = { far: [0.146, 0.854, 0.523], near: [0.076, 0.924, 0.726] };

/** Where each gift stands on the table: across, down and size as parts of the picture. Rows at the back are smaller. */
export function places(n) {
  const rows = Math.max(1, Math.round(Math.sqrt(n * 0.32)));
  const inRow = Math.ceil(n / rows);
  const all = [];
  for (let r = 0; r < rows; r++) {
    const here = Math.floor(n / rows) + (r >= rows - (n % rows) ? 1 : 0);
    const near = rows === 1 ? 0.6 : r / (rows - 1);
    const [left, right, down] = TABLE.far.map((v, i) => v + (TABLE.near[i] - v) * near);
    for (let c = 0; c < here; c++) {
      const across = left + ((right - left) * (c + 0.5)) / here;
      all.push({ across, down, size: Math.min(0.17, (0.98 / inRow)) * (0.82 + 0.18 * near) });
    }
  }
  return all;
}
