// The rules of the pages, with no screen and no storage, so the tests can check them alone. The server has the last word on
// prices, stock and orders (src/BookStudio.Core/Shop).
import { byId, isLive, onSale } from './products.js';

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

const questions = list => list.map((q, i) => ({ id: i + 1, group: q.group, ask: q.ask, answer: q.answer }));
/** The shop before the server has answered, and on a page without a server. */
export const START = {
  open: false, payments: false, google: false, guest: true, sections: Object.keys(SECTIONS), hidden: [], faqs: questions(QUESTIONS.map(([group, ask, answer]) => ({ group, ask, answer }))), policies: {}, states: [],
  // Sample charges for one gift pack, until the owner sets the real ones.
  charges: { theme: 10, name: 5, photo: 10, pouch: 12, cover: 5, wrap: 6 }, sampleCharges: true, delivery: 60, freeFrom: null, returnDays: 0, low: 10, seller: null, whatsApp: '',
};
/** The server's answer (GET /shop) in the shape the pages use. */
export const shopFrom = s => ({
  ...START, open: s.open && s.hasProducts, payments: s.payments, google: s.google, guest: s.guestCheckout, states: s.states, policies: s.policies, returnDays: s.returnDays, freeFrom: s.freeDeliveryFrom, delivery: s.deliveryCharge,
  sections: [...new Set([...s.homeSections.filter(id => SECTIONS[id]), ...START.sections])], hidden: s.hiddenSections, faqs: s.questions.length ? questions(s.questions) : START.faqs,
  charges: { ...START.charges, ...s.giftCharges }, sampleCharges: Object.keys(s.giftCharges).length === 0,
  whatsApp: s.whatsApp ?? '', onlyTeam: s.onlyTeam,
  seller: s.legalName ? { name: s.legalName, address: [s.address, s.city, `${s.state} ${s.pin}`.trim()].filter(Boolean).join(', '), email: s.email, phone: s.phone, gst: s.gstRegistered } : null,
});

/** The WhatsApp chat with the shop, with the first message written for the page the visitor is on. */
export function chatLink(number, path, product) {
  const [name, one] = path.split('?')[0].split('/'); // never the part after "?": an order's address has its key there
  const about = name === 'product' && product ? ` about ${product.name}` : name === 'gift-builder' || name === 'gifts' ? ' about return gifts' : name === 'order' && one ? ` about my order ${one}` : '';
  return `https://wa.me/${number}?text=${encodeURIComponent(`Hello Dhi-Ruv’s Adventure! I have a question${about}.`)}`;
}

export const STATUS = {
  PendingPayment: 'Waiting for payment', Confirmed: 'Confirmed', Processing: 'Being made ready', Packed: 'Packed', Shipped: 'On its way', Delivered: 'Delivered', Cancelled: 'Cancelled',
  ReturnRequested: 'Return asked for', Returned: 'Returned', PartiallyRefunded: 'Partly refunded', Refunded: 'Refunded',
};
export const PARCEL = {
  ReadyToPack: 'Getting ready', Packed: 'Packed', ShipmentCreated: 'Parcel booked', AwbGenerated: 'Label made', PickupScheduled: 'Waiting for the courier', Shipped: 'With the courier', InTransit: 'On its way', OutForDelivery: 'Arrives today',
  Delivered: 'Delivered', DeliveryFailed: 'Could not be delivered yet', ReturnRequested: 'Return booked', ReturnInTransit: 'On its way back', Returned: 'Back with us', RtoInitiated: 'Going back to us', RtoDelivered: 'Back with us',
};
/** The steps of an order, for its picture. Files have no parcel. */
export const wayOf = order => (order.needsDelivery ? ['PendingPayment', 'Confirmed', 'Processing', 'Packed', 'Shipped', 'Delivered'] : ['PendingPayment', 'Confirmed', 'Delivered']);

/** How many can still be bought. Samples have a made-up number. */
export const left = (shop, id) => { const p = byId(id); return !p || p.pdf ? Infinity : isLive() ? p.available ?? 0 : 60; };

const phoneOrMail = text => /^\+?[\d\s-]{10,15}$/.test(text) || /^\S+@\S+\.\S+$/.test(text);
/** What is wrong with the buyer's details, by field. */
export const wrong = (shop, who, posted) => ({
  ...(!who.name?.trim() && { name: 'Please type your name.' }),
  ...(!phoneOrMail(who.contact?.trim() ?? '') && { contact: 'Please type a phone number with 10 digits, or an email address.' }),
  ...(posted && !who.address?.trim() && { address: 'Please type the address.' }),
  ...(posted && !/^[1-9]\d{5}$/.test(who.pin ?? '') && { pin: 'A PIN code has 6 digits.' }),
});

/** What is wrong with a delivery address, by field. The names are the server's. */
export const addressWrong = a => ({
  ...((a.name?.trim().length ?? 0) < 2 && { name: 'Please type a name.' }),
  ...(!/^(\+?91)?[6-9]\d{9}$/.test((a.phone ?? '').replace(/[\s-]/g, '')) && { phone: 'Please type a 10-digit mobile number.' }),
  ...((a.line1?.trim().length ?? 0) < 5 && { line1: 'Please type the house and street.' }),
  ...(!a.city?.trim() && { city: 'Please type the town or city.' }),
  ...(!a.stateCode && { stateCode: 'Please choose the state.' }),
  ...(!/^[1-9]\d{5}$/.test(a.pin ?? '') && { pin: 'A PIN code has 6 digits.' }),
});

/* ---- The return gift pack ---- */
export const EMPTY_GIFT = { books: 20, book: 'book-a5', theme: '', name: false, photo: false, addons: [], pouch: true, surprise: 'none', event: '', need: '', notes: '' };
export const addOns = () => onSale().filter(p => p.kind === 'toys' && !p.pdf);
export const giftBooks = () => onSale().filter(p => p.kind === 'books').flatMap(p => [p, ...(p.variants ?? []).map(v => byId(v.id))]).filter(p => !p.pdf);

/** Keeps a pack inside the rules. "told" says in words what had to go. */
export const fit = gift => {
  const told = [];
  const books = giftBooks();
  let next = { ...gift, book: books.some(b => b.id === gift.book) ? gift.book : books[0]?.id, books: Math.max(1, Math.min(MOST_BOOKS, Math.round(gift.books) || 1)) };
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

/** The price of one pack, line by line, and of all packs. */
export const priceGift = (shop, wanted) => {
  const { gift } = fit(wanted);
  const c = shop.charges;
  const rows = [
    [byId(gift.book).name, byId(gift.book).price],
    ...gift.addons.map(id => [byId(id).name, byId(id).price]),
    ...(gift.theme ? [[`Design: ${gift.theme}`, c.theme]] : []),
    ...(gift.name ? [['Printed name', c.name]] : []),
    ...(gift.photo ? [['Printed photo', c.photo]] : []),
    gift.pouch ? ['Pouch and ribbon', c.pouch] : ['Clear cover and ribbon', c.cover],
    ...(gift.surprise !== 'none' ? [['Surprise wrapping', c.wrap]] : []),
  ];
  const each = rows.reduce((sum, [, price]) => sum + price, 0);
  return { rows, each, goods: each * gift.books };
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
/** What the team needs to know about a pack, for the enquiry. The price is only our sum: the offer has the real one. */
export const giftDetails = (shop, wanted, who) => {
  const { gift } = fit(wanted);
  const price = priceGift(shop, gift);
  return {
    Packs: gift.books, Book: byId(gift.book).name, 'Add-ons': gift.addons.map(id => byId(id).name), Design: gift.theme || 'Standard', 'Printed name': gift.name, 'Printed photo': gift.photo,
    Packing: gift.pouch ? 'Pouch and ribbon' : 'Clear cover and ribbon', Surprise: surpriseText(gift), 'Party on': gift.event || null, 'Needed by': gift.need, Address: who.address, PIN: who.pin,
    'Shown price of one pack': price.each, 'Shown price of all packs': price.goods, 'Prices were samples': !isLive() || shop.sampleCharges,
  };
};
export const packing = gift => (gift.pouch
  ? 'The add-ons that fit go inside the pouch, and a ribbon ties the pouch to the book.'
  : 'The book and the add-ons go in a clear cover with a ribbon.');
export const surpriseText = gift => ({ none: 'No surprise wrapping', us: 'Dhi-Ruv chooses one item from the pack' })[gift.surprise] ?? `We wrap: ${byId(gift.surprise).name}`;
