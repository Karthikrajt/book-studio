// The rules of the pages, with no screen and no storage, so the tests can check them alone. The server has the last word on
// prices, stock and orders (src/BookStudio.Core/Shop).
import { byId, isLive, onSale } from './products.js';

/** From this many books on, a buyer may choose a design, a printed name and a photo (the owner's rule in the requirements, RG-01). */
export const CUSTOM_FROM = 26;
export const MOST_BOOKS = 500;
export const THEMES = ['Cars', 'Animals', 'Space', 'Dinosaurs', 'Nature', 'Our own heroes'];

/** What a gift pack can cost extra: the names and the prices of one pack, from the owner (2026-12-29). The admin portal can change the prices. */
export const CHARGES = {
  theme: ['Custom Theme / Cover Design', 5], name: ['Personalised Name Printing', 2], photo: ['Personalised Photo Printing', 3],
  pouch: ['Gift Pouch + Ribbon', 18], cover: ['Transparent Gift Wrap + Ribbon', 5], wrap: ['Individual Surprise Wrapping', 2],
};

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

/** The six topics of the help page: the group's full name, the short name on its tile, the tile's picture and colour, and the words that find it. */
const TOPICS = [
  { group: 'Books & Digital Downloads', short: 'Books', icon: 'book', look: 'sun', like: /book/i },
  { group: 'Return Gifts & Customisation', short: 'Return Gifts', icon: 'gift', look: 'rose', like: /gift/i },
  { group: 'Add-ons & Special Requests', short: 'Add-ons', icon: 'puzzle', look: 'leaf', like: /add-?on/i },
  { group: 'Orders & Payments', short: 'Payments', icon: 'card', look: 'sky', like: /pay|order/i },
  { group: 'Shipping & Delivery', short: 'Delivery', icon: 'truck', look: 'peach', like: /deliver|shipping/i },
  { group: 'Cancellations, Returns & Support', short: 'Returns & Help', icon: 'headset', look: 'lilac', like: /return|refund|cancel|help|support/i },
];
/** The tile of a group. The owner can write other groups in the admin portal: those get a tile with their own name. */
export const topicOf = group => TOPICS.find(t => t.group === group) ?? { icon: 'chat', look: 'lilac', ...TOPICS.find(t => t.like.test(group)), group, short: group };

const [BOOKS, GIFTS, ADD_ONS, ORDERS, SHIPPING, SUPPORT] = TOPICS.map(t => t.group);
export const QUESTIONS = [
  [BOOKS, 'What types of books do you offer?', 'We offer children’s colouring books, activity books, tracing books, storybooks and other creative resources. Explore our current collection to see available titles and age recommendations.'],
  [BOOKS, 'What is a PDF book?', 'A file that you download and print at home. Nothing is sent by post, and you can print it again for your own family as often as you like.'],
  [BOOKS, 'Can I buy a printed book?', 'Yes, when the book’s page offers it. Choose the printed size there, and we send the book to your address. Some titles may be PDF only.'],
  [BOOKS, 'Who are Dishu and Ruva?', 'Two little brothers, and the heroes of Dhi-Ruv’s Adventure. They are our own characters, and they love a good outing.'],
  [BOOKS, 'Are your books available in Tamil and English?', 'It depends on the title. The page of each book shows its language, so please look there before you buy. If you can’t find the language you want, ask us.'],
  [BOOKS, 'How do I download my PDF book?', 'Once your payment is confirmed, open your order in the shop and press the name of your book under “Your files”. You can come back to it with your order number and the phone number or email you gave.'],
  [GIFTS, 'How do I order return gifts for a party?', 'Open “Build a gift pack”. Choose how many, a book, the add-ons and the packing, then send it to us. We check everything and send you an offer with the real price. You pay only when you accept it.'],
  [GIFTS, 'Can I customise my gift pack according to my budget?', 'Yes. The gift pack builder shows the price of one pack while you add or remove things, so you can stop where it suits you. Or choose “Ask for something else”, tell us your budget and the number of guests, and we suggest a pack.'],
  [GIFTS, 'Can you print the birthday child’s name or photo?', `Yes, when you order ${CUSTOM_FROM} books or more. You can choose the name, the photo or both, and each has its own charge. We need the permission of a parent or guardian.`],
  [GIFTS, `What if I need fewer than ${CUSTOM_FROM} books?`, `You are welcome to order fewer. The ${CUSTOM_FROM}-book minimum is only for your own theme, a printed name or a photo in the book. Smaller orders get our standard book, with blank lines for the birthday child’s name and the guest’s name. Would you like a name on another part of the gift, such as the pouch or a tag? Write it in the notes, and we tell you if we can do it and what it costs.`],
  [GIFTS, 'Can I choose my own theme?', `Yes, from ${CUSTOM_FROM} books. Our themes are ${THEMES.slice(0, -1).join(', ')} and ${THEMES.at(-1)}. For another idea, write it in the notes and we tell you if we can make it. We can’t print film or cartoon characters, brands or logos.`],
  [GIFTS, 'Will I see the design before printing?', 'Yes. For customised books we send you the design first. Please check the spelling, photo, theme and layout slowly. We print only after you approve it, and we print what you approved.'],
  [GIFTS, 'How are the gifts packed?', 'With a pouch, the add-ons that fit go inside, and a ribbon ties the pouch to the book. Without a pouch, everything goes in a transparent gift wrap with a ribbon.'],
  [GIFTS, 'What is surprise wrapping?', 'We wrap one thing that is already in the pack, so the child has something to open. It is not an extra gift.'],
  [ADD_ONS, 'Can I buy an add-on without a book?', 'Yes. Every add-on can be bought alone or go into a return gift pack.'],
  [ADD_ONS, 'What if something is out of stock?', 'Open the product and press “Tell me when it is back”. We write to you when it is in stock again, and you pay nothing for asking.'],
  [ADD_ONS, 'I can’t find what I want. Can you help?', 'Yes. Choose “Ask for something else” on this page and tell us about it. We look for it, but we can’t promise that we find it. It is not an order.'],
  [ADD_ONS, 'Are all add-ons suitable for every age?', 'No. Please check the age on the product’s page before you choose, and think of the youngest guest. Small parts are not safe for children under 3. If you are not sure, ask us first.'],
  [ORDERS, 'Do I need an account to order?', 'No. You can follow an order with its number and the phone number or email you gave. With an account you also keep your addresses and wish list.'],
  [ORDERS, 'How can I pay?', 'Online, in the window of a payment company. It shows you the ways you can pay before you choose one. We never see your card number, UPI PIN or OTP.'],
  [ORDERS, 'Do you offer cash on delivery?', 'Not at the moment. All orders are paid online.'],
  [ORDERS, 'When do I pay for customised gifts?', 'Only after we have checked your request and you have accepted our offer with the real price. Sending us a gift pack costs nothing.'],
  [ORDERS, 'What if my payment fails?', 'Your order isn’t confirmed until the payment arrives. We keep your things for a short time, so open your order and pay again before the time shown there. If money left your account but your order still waits for payment, please don’t pay twice. Write to us with your order number, and we check it.'],
  [SHIPPING, 'Do you deliver across India?', 'We deliver to addresses in India. If we can’t reach your PIN code, the checkout tells you before you pay.'],
  [SHIPPING, 'What does delivery cost?', 'You see the charge at checkout, before you pay. PDF books have no delivery charge.'],
  [SHIPPING, 'Will the gifts arrive before the party?', 'Tell us the date of the party and the day you need the gifts. We check it before you pay, and we never promise a date that we have not checked. Customised gifts need more time, so please ask early.'],
  [SHIPPING, 'How can I track my order?', 'Choose “Follow my order” and type your order number with the phone number or email you gave. When the parcel leaves us, we also email you its tracking number.'],
  [SUPPORT, 'Can I cancel my order?', 'Yes, until it is packed. Open your order and choose to cancel it. You get back everything you paid. For customised gifts, please tell us at once: what is possible depends on whether we have started to make them.'],
  [SUPPORT, 'What if something arrives damaged or incorrect?', 'Tell us as soon as you can. Open your order and ask for a return, or write to us with your order number. A photo of the item and the parcel helps. Please keep the packing until we have answered. Your legal rights always stay.'],
  [SUPPORT, 'Can I return a personalised product?', 'If it arrives damaged, faulty or different from the design you approved, yes, tell us and we will help. After a change of mind it may not be returnable, because we can’t sell a gift with a child’s name or photo to anyone else.'],
  [SUPPORT, 'When will I receive my refund?', 'We email you when we have sent it, with the amount. It goes back the way you paid, where that is possible, and your bank may need a few days to show it.'],
  [SUPPORT, 'Are my child’s photographs kept private?', 'Yes. We ask for a photo only after we accept your order, and only with the permission of a parent or guardian. We use it to make your gift, and never for advertising.'],
  [SUPPORT, 'How can I contact you?', 'Choose “Ask us or complain” on this page. Every message gets a number, so you can follow it. When you see a WhatsApp button in the shop, you can also chat with us there.'],
];

export const SECTIONS = { cards: 'Three cards', shelf: 'All our little gifts', book: 'The book to turn', party: 'Party gift finder', request: 'Something else in mind', faq: 'Questions' };

const questions = list => list.map((q, i) => ({ id: i + 1, group: q.group, ask: q.ask, answer: q.answer }));
/** The shop before the server has answered, and on a page without a server. */
export const START = {
  open: false, payments: false, google: false, guest: true, sections: Object.keys(SECTIONS), hidden: [], faqs: questions(QUESTIONS.map(([group, ask, answer]) => ({ group, ask, answer }))), policies: {}, states: [],
  charges: Object.fromEntries(Object.entries(CHARGES).map(([id, [, price]]) => [id, price])), delivery: 60, freeFrom: null, returnDays: 0, low: 10, seller: null, whatsApp: '',
};
/** The server's answer (GET /shop) in the shape the pages use. */
export const shopFrom = s => ({
  ...START, open: s.open && s.hasProducts, payments: s.payments, google: s.google, guest: s.guestCheckout, states: s.states, policies: s.policies, returnDays: s.returnDays, freeFrom: s.freeDeliveryFrom, delivery: s.deliveryCharge,
  sections: [...new Set([...s.homeSections.filter(id => SECTIONS[id]), ...START.sections])], hidden: s.hiddenSections, faqs: s.questions.length ? questions(s.questions) : START.faqs,
  charges: { ...START.charges, ...s.giftCharges },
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
    ...(gift.theme ? [[`${CHARGES.theme[0]}: ${gift.theme}`, c.theme]] : []),
    ...(gift.name ? [[CHARGES.name[0], c.name]] : []),
    ...(gift.photo ? [[CHARGES.photo[0], c.photo]] : []),
    gift.pouch ? [CHARGES.pouch[0], c.pouch] : [CHARGES.cover[0], c.cover],
    ...(gift.surprise !== 'none' ? [[CHARGES.wrap[0], c.wrap]] : []),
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
    Packing: CHARGES[gift.pouch ? 'pouch' : 'cover'][0], Surprise: surpriseText(gift), 'Party on': gift.event || null, 'Needed by': gift.need, Address: who.address, PIN: who.pin,
    'Shown price of one pack': price.each, 'Shown price of all packs': price.goods, 'Prices were samples': !isLive(),
  };
};
export const packing = gift => (gift.pouch
  ? 'The add-ons that fit go inside the pouch, and a ribbon ties the pouch to the book.'
  : 'The book and the add-ons go in a transparent gift wrap with a ribbon.');
export const surpriseText = gift => ({ none: 'No surprise wrapping', us: 'Dhi-Ruv chooses one item from the pack' })[gift.surprise] ?? `We wrap: ${byId(gift.surprise).name}`;
