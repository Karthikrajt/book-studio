// The shop's rules, with no screen and no storage, so the tests can check them alone and a server can use the same ones later.
import { ITEMS, byId } from './products.js';

/** From this many books on, a buyer may choose a design, a printed name and a photo (the owner's rule in the requirements, RG-01). */
export const CUSTOM_FROM = 26;
export const MOST_BOOKS = 500;
export const THEMES = ['Cars', 'Animals', 'Space', 'Dinosaurs', 'Nature', 'Our own heroes'];

export const POLICIES = {
  terms: ['Terms and conditions', 'This website is for adults who buy for children. An enquiry is not an order: an order counts once we confirm it. The price you accepted stays the same for that order.', 'Legal name of the business, and the date the terms start.'],
  privacy: ['Privacy policy', 'We ask only for what an order needs. A child’s name or photo needs the permission of a parent or guardian, is kept private, and is never used for advertising. Reviews, marketing and social media each need your separate yes.', 'How long photos and requests are kept, and the privacy contact.'],
  shipping: ['Shipping and delivery', 'You see the delivery charge before you pay. We ask for the event date and the date you need the parcel, and we never promise a date that we have not checked. A PDF book needs no delivery.', 'Where we deliver, the courier, the real charge and the usual number of days.'],
  returns: ['Returns and replacement', 'If something arrives damaged, faulty, wrong or not as described, you keep all your legal rights. A gift made with a child’s name or photo may not be returnable after a change of mind once it is made.', 'The number of days for a return, and the condition of the goods.'],
  refunds: ['Refunds', 'Refunds go back the way you paid, where that is possible. You see the amount and the way before we send it.', 'How many days a refund takes.'],
  cancel: ['Cancellation', 'You can ask to cancel. What is possible depends on whether we have started to make your gifts.', 'The rules before and after making starts.'],
  custom: ['Customization and design approval', `A design of your own, a printed name and a photo are available for orders of ${CUSTOM_FROM} books or more. You approve the spelling, photo, theme and layout before we print. We use only original or licensed designs, so no film or cartoon characters.`, 'How many changes to a design are included.'],
  payment: ['Payment', 'You will pay on the page of a payment company. We never ask for or keep your card number, CVV, UPI PIN or OTP.', 'The payment company, advance payment, and cash on delivery.'],
  contact: ['Contact and complaints', 'Every message gets a reference number, so you can follow it.', 'Phone, WhatsApp, email, address, answering hours and the person for complaints.'],
};

export const QUESTIONS = [
  ['Books', 'What is a PDF book?', 'A file that you print at home. Nothing is sent by post, and you can print it again.'],
  ['Books', 'Can I have a printed book?', 'Yes, choose Printed A5 or Printed A4 on the book’s page.'],
  ['Return gifts', 'Can you print the birthday child’s name?', `Yes, from ${CUSTOM_FROM} books. Smaller orders get our standard book, with blank lines for the birthday child’s name and the guest’s name.`],
  ['Return gifts', 'How are the gifts packed?', 'With a pouch, the add-ons that fit go inside, and a ribbon ties the pouch to the book. Without a pouch, everything goes in a clear cover with a ribbon.'],
  ['Return gifts', 'What is surprise wrapping?', 'We wrap one thing that is already in the pack, so the child has something to open. It is not an extra gift.'],
  ['Add-ons', 'Can I buy an add-on without a book?', 'Yes. Every add-on can be bought alone or go into a return gift pack.'],
  ['Orders', 'Do I need an account?', 'No. You follow an order with its number and the phone number or email you gave.'],
  ['Orders', 'What if something is out of stock?', 'Open the product and press “Tell me when it is back”. You pay nothing.'],
  ['Returns', 'What if something arrives broken?', 'Write to us from the help page with your order number. Your legal rights always stay.'],
];

export const SECTIONS = { cards: 'Three cards', shelf: 'All our little gifts', book: 'The book to turn', party: 'Party gift finder', request: 'Something else in mind', faq: 'Questions' };

export const START = {
  edits: {}, giftPrices: {}, stock: {}, low: 10,
  // Sample charges for one gift pack. The owner sets the real ones.
  charges: { theme: 10, name: 5, photo: 10, pouch: 12, cover: 5, wrap: 6 },
  delivery: 60, noPins: '',
  sections: Object.keys(SECTIONS), hidden: [],
  faqs: QUESTIONS.map(([group, ask, answer], i) => ({ id: i + 1, group, ask, answer })),
  policies: {}, orders: [], requests: [], costs: {}, offers: {}, log: [],
};
const FIRST_STOCK = 60; // sample stock

/** Reads saved demo data. Anything that is missing or has the wrong shape starts fresh. */
export const cleanShop = saved => Object.fromEntries(Object.entries(START).map(([key, first]) => {
  const kept = saved?.[key];
  const same = kept !== null && typeof kept === typeof first && Array.isArray(kept) === Array.isArray(first);
  if (!same) return [key, first];
  if (key === 'sections') return [key, [...new Set([...kept.filter(id => SECTIONS[id]), ...first])]]; // the parts of the home page may have changed since
  return [key, key === 'charges' ? { ...first, ...kept } : kept];
}));

/* ---- Orders ---- */
const WAYS = {
  regular: ['waiting', 'confirmed', 'packed', 'dispatched', 'delivered'],
  gift: ['enquiry', 'quoted', 'accepted', 'paid', 'production', 'packed', 'dispatched', 'delivered'],
  custom: ['enquiry', 'quoted', 'accepted', 'paid', 'design', 'approved', 'production', 'packed', 'dispatched', 'delivered'],
};
export const STATUS = {
  waiting: 'Waiting for payment', confirmed: 'Confirmed', enquiry: 'Enquiry sent', quoted: 'Price offer ready', accepted: 'Offer accepted', paid: 'Paid',
  design: 'Design ready to check', approved: 'Design approved', production: 'Being made', packed: 'Checked and packed', dispatched: 'On its way', delivered: 'Delivered', cancelled: 'Cancelled',
};
const BY_BUYER = { confirmed: 'Pay', accepted: 'Accept the offer', paid: 'Pay', approved: 'Approve the design' };
export const wayOf = order => WAYS[order.kind === 'regular' ? 'regular' : order.gift.custom ? 'custom' : 'gift'];

/** The next step of an order, and who may take it. A gift can't be made before it is paid and, with a design, approved. */
export const nextStep = order => {
  const way = wayOf(order);
  const to = way[way.indexOf(order.status) + 1];
  if (order.status === 'cancelled' || !to) return null;
  return { to, by: BY_BUYER[to] ? 'buyer' : 'owner', label: BY_BUYER[to] ?? STATUS[to] };
};
export const canCancel = order => order.status !== 'cancelled' && wayOf(order).indexOf(order.status) < wayOf(order).indexOf(order.kind === 'regular' ? 'packed' : 'production');

const replace = (shop, id, change) => ({ ...shop, orders: shop.orders.map(o => (o.id === id ? change(o) : o)) });
/** Moves an order one step on. The wrong person, or an offer that ran out, changes nothing. */
export const step = (shop, id, by, now = Date.now()) => {
  const order = shop.orders.find(o => o.id === id);
  const next = order && nextStep(order);
  if (!next || next.by !== by || (next.to === 'accepted' && now > order.validTo)) return shop;
  // On an accepted offer the things are kept aside, so they must still be there.
  if (next.to === 'accepted' && order.lines.some(l => left(shop, l.id) < l.n)) return shop;
  const moved = replace(shop, id, o => ({ ...o, status: next.to, steps: [...o.steps, [next.to, now]], ...(next.to === 'quoted' && { validTo: now + 7 * 864e5 }) }));
  if (next.to !== 'dispatched') return moved;
  return { ...moved, stock: order.lines.reduce((all, l) => (byId(l.id)?.pdf ? all : { ...all, [l.id]: onHand({ stock: all }, l.id) - l.n }), shop.stock) };
};
export const cancel = (shop, id, now = Date.now()) => replace(shop, id, o => (canCancel(o) ? { ...o, status: 'cancelled', steps: [...o.steps, ['cancelled', now]] } : o));

/* ---- Stock: one number for each thing, shared by the shop and the gift packs ---- */
export const onHand = (shop, id) => shop.stock[id] ?? FIRST_STOCK;
const holds = o => !['enquiry', 'quoted', 'dispatched', 'delivered', 'cancelled'].includes(o.status);
export const kept = (shop, id) => shop.orders.filter(holds).flatMap(o => o.lines).reduce((sum, l) => sum + (l.id === id ? l.n : 0), 0);
export const left = (shop, id) => (byId(id)?.pdf ? Infinity : Math.max(0, onHand(shop, id) - kept(shop, id)));

export const reference = (letters, used = []) => {
  const signs = 'ABCDEFGHJKMNPQRSTUVWXYZ23456789';
  const random = crypto.getRandomValues(new Uint8Array(8));
  const id = `${letters}-${[...random].map(n => signs[n % signs.length]).join('')}`;
  return used.includes(id) ? reference(letters, used) : id;
};

const phoneOrMail = text => /^\+?[\d\s-]{10,15}$/.test(text) || /^\S+@\S+\.\S+$/.test(text);
/** What is wrong with the buyer's details, by field. */
export const wrong = (shop, who, posted) => ({
  ...(!who.name?.trim() && { name: 'Please type your name.' }),
  ...(!phoneOrMail(who.contact?.trim() ?? '') && { contact: 'Please type a phone number with 10 digits, or an email address.' }),
  ...(posted && !who.address?.trim() && { address: 'Please type the address.' }),
  ...(posted && !/^[1-9]\d{5}$/.test(who.pin ?? '') && { pin: 'A PIN code has 6 digits.' }),
  ...(posted && shop.noPins.split(/[\s,]+/).some(start => start && who.pin?.startsWith(start)) && { pin: 'We don’t deliver to this PIN code yet.' }),
});

const begin = (shop, order, status, now) => ({ ...shop, orders: [{ ...order, status, at: now, steps: [[status, now]] }, ...shop.orders] });
/** Turns a cart into an order. The prices are read again here and then stay in the order. Null when something has just run out. */
export const orderCart = (shop, cart, who, now = Date.now()) => {
  const lines = Object.entries(cart).map(([id, n]) => ({ id, n, name: byId(id).name, price: byId(id).price }));
  if (!lines.length || lines.some(l => left(shop, l.id) < l.n)) return null;
  const goods = lines.reduce((sum, l) => sum + l.n * l.price, 0);
  const delivery = lines.some(l => !byId(l.id).pdf) ? shop.delivery : 0;
  const id = reference('DR', shop.orders.map(o => o.id));
  return { id, shop: begin(shop, { id, kind: 'regular', who, lines, goods, delivery, total: goods + delivery }, 'waiting', now) };
};

/* ---- The return gift pack ---- */
export const EMPTY_GIFT = { books: 20, book: 'book-a5', theme: '', name: false, photo: false, addons: [], pouch: true, surprise: 'none', event: '', need: '', notes: '' };
export const addOns = () => ITEMS.filter(p => p.kind === 'toys').map(p => byId(p.id)).filter(p => !p.hidden);
export const giftBooks = () => ITEMS.filter(p => p.kind === 'books' && p.size).map(p => byId(p.id)).filter(p => !p.hidden && !byId(p.of).hidden);

/** Keeps a pack inside the rules. "told" says in words what had to go. */
export const fit = gift => {
  const told = [];
  let next = { ...gift, books: Math.max(1, Math.min(MOST_BOOKS, Math.round(gift.books) || 1)) };
  if (next.books < CUSTOM_FROM && (next.theme || next.name || next.photo)) {
    next = { ...next, theme: '', name: false, photo: false };
    told.push(`Your own design, name and photo need ${CUSTOM_FROM} books or more, so we took them out with their charges.`);
  }
  if (!THEMES.includes(next.theme)) next.theme = '';
  next.addons = next.addons.filter(id => addOns().some(p => p.id === id));
  if (!['none', 'us', next.book, ...next.addons].includes(next.surprise)) {
    next.surprise = 'none';
    told.push('The surprise item is no longer in the pack. Please choose again.');
  }
  return { gift: next, told };
};
export const isCustom = gift => Boolean(gift.theme || gift.name || gift.photo);
export const giftPrice = (shop, id) => shop.giftPrices[id] ?? byId(id).price;

/** The price of one pack, line by line, and of all packs. */
export const priceGift = (shop, wanted) => {
  const { gift } = fit(wanted);
  const c = shop.charges;
  const rows = [
    [byId(gift.book).name, giftPrice(shop, gift.book)],
    ...gift.addons.map(id => [byId(id).name, giftPrice(shop, id)]),
    ...(gift.theme ? [[`Design: ${gift.theme}`, c.theme]] : []),
    ...(gift.name ? [['Printed name', c.name]] : []),
    ...(gift.photo ? [['Printed photo', c.photo]] : []),
    gift.pouch ? ['Pouch and ribbon', c.pouch] : ['Clear cover and ribbon', c.cover],
    ...(gift.surprise !== 'none' ? [['Surprise wrapping', c.wrap]] : []),
  ];
  const each = rows.reduce((sum, [, price]) => sum + price, 0);
  return { rows, each, goods: each * gift.books, delivery: shop.delivery, total: each * gift.books + shop.delivery };
};

export const today = (now = Date.now()) => new Date(now - new Date(now).getTimezoneOffset() * 6e4).toISOString().slice(0, 10);
/** What stops a pack from being sent, by field. */
export const giftWrong = (shop, gift, now = Date.now()) => ({
  ...([gift.book, ...gift.addons].some(id => left(shop, id) < gift.books) && { stock: `We don’t have enough of: ${[gift.book, ...gift.addons].filter(id => left(shop, id) < gift.books).map(id => byId(id).name).join(', ')}.` }),
  ...(gift.event && gift.event < today(now) && { event: 'This date has passed.' }),
  ...(!gift.need && { need: 'Please choose the date you need the gifts.' }),
  ...(gift.need && gift.need < today(now) && { need: 'This date has passed.' }),
  ...(gift.need && gift.event && gift.need > gift.event && { need: 'This is after the event.' }),
});
export const askGift = (shop, wanted, who, now = Date.now()) => {
  const { gift } = fit(wanted);
  const price = priceGift(shop, gift);
  const id = reference('GF', shop.orders.map(o => o.id));
  const lines = [gift.book, ...gift.addons].map(item => ({ id: item, n: gift.books, name: byId(item).name, price: giftPrice(shop, item) }));
  return { id, shop: begin(shop, { id, kind: 'gift', who, lines, gift: { ...gift, custom: isCustom(gift) }, rows: price.rows, goods: price.goods, delivery: price.delivery, total: price.total }, 'enquiry', now) };
};
export const packing = gift => (gift.pouch
  ? 'The add-ons that fit go inside the pouch, and a ribbon ties the pouch to the book.'
  : 'The book and the add-ons go in a clear cover with a ribbon.');
export const surpriseText = gift => ({ none: 'No surprise wrapping', us: 'Dhi-Ruv chooses one item from the pack' })[gift.surprise] ?? `We wrap: ${byId(gift.surprise).name}`;

/* ---- Requests ---- */
export const REQUEST_KINDS = { back: 'Tell me when it is back', product: 'A product or a larger number', other: 'Something else', help: 'Help or a complaint' };
export const REQUEST_STATUS = ['New', 'Contacted', 'Sourcing', 'Available or quoted', 'Accepted', 'Declined', 'Closed'];
export const askRequest = (shop, request, now = Date.now()) => {
  const id = reference('RQ', shop.requests.map(q => q.id));
  return { id, shop: { ...shop, requests: [{ ...request, id, at: now, status: 'New', note: '' }, ...shop.requests] } };
};

/** An order or a request, only for someone who knows its number and the contact that was given. */
export const find = (shop, id, contact) => {
  const plain = text => (text.includes('@') ? text.trim().toLowerCase() : text.replace(/\D/g, '').slice(-10));
  const code = id.trim().toUpperCase();
  const [order, request] = [shop.orders.find(o => o.id === code), shop.requests.find(q => q.id === code)];
  const found = order ?? request;
  if (!found || !contact.trim() || plain((order ? order.who : request).contact) !== plain(contact)) return null;
  return { order, request };
};

/** A table as CSV. A cell that a spreadsheet would run as a formula gets a quote mark in front. */
export const csv = rows => rows.map(row => row.map(cell => {
  const text = String(cell ?? '');
  return `"${(/^[=+\-@\t\r]/.test(text) && typeof cell !== 'number' ? `'${text}` : text).replaceAll('"', '""')}"`;
}).join(',')).join('\r\n');
