// The shop's rules without a browser: gift packs, the server's products and smart pricing. The names in brackets are the tests of the owner's document.
// Prices, stock, payments and orders are the server's work: tests/BookStudio.Tests/Shop.
import { test, expect } from '@playwright/test';
import { byId, cleanCart, isLive, onSale, pageOf, setCatalogue } from '../src/products.js';
import { EMPTY_GIFT, QUESTIONS, START, addressWrong, chatLink, fit, giftDetails, giftWrong, left, priceGift, shopFrom, topicOf, wrong } from '../src/rules.js';
import { NO_COST, market, profit, recommend, unitCost, warnings } from '../src/admin/pricing.js';
import { orderNext, parcelNext, unpacked } from '../src/admin/steps.js';

test.beforeEach(({}, info) => test.skip(info.project.name !== 'phone-390', 'the same on every screen'));

const NOW = Date.UTC(2027, 0, 10);
const WHO = { name: 'Test', contact: '9000000000', address: '1 Test Street', pin: '600001' };
const own = { ...EMPTY_GIFT, books: 26, theme: 'Space', name: true, photo: true, addons: ['teddy'], surprise: 'teddy', need: '2027-02-01' };

test('own designs need 26 books, and go away with their charges at 25 (A02)', () => {
  expect(fit(own).gift).toMatchObject({ theme: 'Space', name: true, photo: true });
  const less = fit({ ...own, books: 25 });
  expect(less.gift).toMatchObject({ theme: '', name: false, photo: false });
  expect(less.told.join()).toContain('26 books or more');
  const { theme, name, photo } = START.charges;
  expect(priceGift(START, own).each - priceGift(START, { ...own, books: 25 }).each).toBe(theme + name + photo);
  // An enquiry that was made up by hand is put right too.
  expect(giftDetails(START, { ...own, books: 25 }, WHO)).toMatchObject({ Packs: 25, Design: 'Standard', 'Printed name': false, 'Printed photo': false });
});

test('the pack price is the sum of its lines, times the books', () => {
  const price = priceGift({ ...START, charges: { ...START.charges, pouch: 12, wrap: 6 } }, { ...EMPTY_GIFT, books: 10, addons: ['teddy'], surprise: 'us' });
  expect(price.each).toBe(byId('book-a5').price + byId('teddy').price + 12 + 6);
  expect(price.goods).toBe(price.each * 10);
});

test('the extra charges are the owner’s, until the admin portal changes one', () => {
  expect(START.charges).toEqual({ theme: 5, name: 2, photo: 3, pouch: 18, cover: 5, wrap: 2 });
  expect(priceGift(START, own).rows.slice(2)).toEqual([['Custom Theme / Cover Design: Space', 5], ['Personalised Name Printing', 2], ['Personalised Photo Printing', 3], ['Gift Pouch + Ribbon', 18], ['Individual Surprise Wrapping', 2]]);
});

test('dates, contact, PIN code and address are checked', () => {
  expect(giftWrong(START, { ...own, need: '' }, NOW)).toHaveProperty('need');
  expect(giftWrong(START, { ...own, need: '2027-01-01' }, NOW)).toHaveProperty('need');
  expect(giftWrong(START, { ...own, event: '2027-01-20', need: '2027-01-21' }, NOW)).toHaveProperty('need');
  expect(giftWrong(START, own, NOW)).toEqual({});
  expect(Object.keys(wrong(START, {}, true))).toEqual(['name', 'contact', 'address', 'pin']);
  expect(wrong(START, { ...WHO, contact: 'me@home.in' }, true)).toEqual({});
  expect(Object.keys(addressWrong({}))).toEqual(['name', 'phone', 'line1', 'city', 'stateCode', 'pin']);
  expect(addressWrong({ name: 'Asha', phone: '+91 98765 43210', line1: '12 Beach Road', city: 'Chennai', stateCode: '33', pin: '600004' })).toEqual({});
});

test('a page of the shop shown before the server answers takes no orders', () => {
  expect(START).toMatchObject({ open: false, payments: false });
  const answer = { open: true, hasProducts: false, payments: true, google: false, guestCheckout: true, states: [], policies: {}, returnDays: 0, freeDeliveryFrom: null, deliveryCharge: null, homeSections: ['party', 'gone', 'cards'], hiddenSections: [], questions: [], giftCharges: {}, legalName: null };
  expect(shopFrom(answer).open).toBe(false);
  expect(shopFrom({ ...answer, hasProducts: true }).open).toBe(true);
  // The owner's order of the home page, without a part that is gone, and with the parts it doesn't name.
  const { sections } = shopFrom(answer);
  expect(sections.slice(0, 2)).toEqual(['party', 'cards']);
  expect([...sections].sort()).toEqual([...START.sections].sort());
});

test('only our own themes and real add-ons can be ordered (A02)', () => {
  expect(fit({ ...own, theme: 'Spider-Man' }).gift.theme).toBe('');
  expect(fit({ ...own, addons: ['teddy', 'book', 'sword'] }).gift.addons).toEqual(['teddy']);
});

test('a surprise item that leaves the pack has to be chosen again (A04)', () => {
  const next = fit({ ...own, addons: [] });
  expect(next.gift.surprise).toBe('none');
  expect(next.told.join()).toContain('choose again');
});

test('smart pricing follows the owner’s formulas (PR-03, A12)', () => {
  const cheap = { ...NO_COST, buy: 100, pack: 10, fee: 2, margin: 20 };
  expect(unitCost(cheap)).toBeCloseTo(10);
  expect(recommend(cheap)).toMatchObject({ breakEven: 11, price: 13 }); // 10 / 0.98 and 10 / 0.78, rounded up
  const dear = { ...cheap, buy: 1000 };
  expect(recommend(dear).price).toBe(129);
  // No fixed markup: the rupees between cost and price differ.
  expect(recommend(dear).price - 100).not.toBe(recommend(cheap).price - 10);
  expect(profit(cheap, 13).rupees).toBeCloseTo(13 * 0.98 - 10);
  expect(recommend({ ...cheap, least: 5 }).price).toBe(16);
  expect(recommend({ ...cheap, wastage: 50 }).cost).toBeCloseTo(20);
  expect(recommend({ ...cheap, fee: 50, margin: 50 })).toBeNull();
  expect(recommend(NO_COST)).toBeNull();
});

test('only fresh shop prices for one piece are compared (PR-04)', () => {
  const offer = (price, more) => ({ seller: `S${price}`, link: '', price, shipping: 0, pack: 1, kind: 'retail', available: true, date: '2027-01-05', ...more });
  const found = market([offer(100), offer(100), offer(220, { shipping: 20, pack: 2 }), offer(150), offer(10, { kind: 'wholesale' }), offer(11, { available: false }), offer(12, { date: '2026-10-01' })], NOW);
  expect(found).toMatchObject({ count: 3, low: 100, high: 150, median: 120, stale: 1, confidence: 'fair' });
  expect(found.average).toBeCloseTo(123.33);
  expect(market([], NOW)).toMatchObject({ count: 0, confidence: 'too few offers' });
});

test('the owner is warned about a loss, a thin profit, a high price and a bad fit', () => {
  const cost = { ...NO_COST, buy: 100, fee: 0, margin: 20 };
  const shops = { count: 3, stale: 0, low: 80, high: 110 };
  expect(warnings(cost, 90, shops).join()).toContain('loses');
  expect(warnings(cost, 105, shops).join()).toContain('below your target');
  expect(warnings(cost, 125, shops).join()).toMatch(/don’t fit the market.*more than other shops/);
  expect(warnings(cost, 125, { ...shops, high: 140 })).toEqual([]);
});

// Last: it takes the samples away.
test('real products replace every sample, each kind with its own price and stock', () => {
  expect(byId('teddy').sample).toBe(true);
  setCatalogue([{ id: 'p1', slug: 'picnic', kind: 'books', category: 'Books', name: 'Picnic', shortDescription: 'A picnic.', images: [], contents: null, ageRange: '4-8', variants: [
    { id: 'v1', name: 'PDF', price: 60, isDigital: true, available: 0 }, { id: 'v2', name: 'Paperback', price: 120, before: 150, isDigital: false, available: 3, lengthCm: 30, widthCm: 21, heightCm: 1 }] }]);
  expect(isLive()).toBe(true);
  expect(onSale().map(p => p.id)).toEqual(['v1']);
  expect(byId('teddy')).toBeUndefined();
  expect(byId('v2')).toMatchObject({ name: 'Picnic, Paperback', price: 120, before: 150, of: 'v1', measure: '30 × 21 × 1 cm', ages: ['4', '7'] });
  expect([left(START, 'v1'), left(START, 'v2')]).toEqual([Infinity, 3]);
  expect(pageOf(byId('v2'))).toBe('#/product/picnic');
  expect(cleanCart({ teddy: 2, v2: 1, v1: 5 })).toEqual({ v2: 1, v1: 1 });
});

test('the WhatsApp chat starts with what the visitor looks at, and never with the key of an order', () => {
  const says = (path, product) => new URL(chatLink('919876543210', path, product)).searchParams.get('text');
  expect(chatLink('919876543210', '')).toMatch(/^https:\/\/wa\.me\/919876543210\?text=/);
  expect(says('')).toBe('Hello Dhi-Ruv’s Adventure! I have a question.');
  expect(says('product/picnic', { name: 'Picnic & more' })).toBe('Hello Dhi-Ruv’s Adventure! I have a question about Picnic & more.');
  expect(says('order/DR-7KQ2M9XA?t=secret')).toBe('Hello Dhi-Ruv’s Adventure! I have a question about my order DR-7KQ2M9XA.');
  expect(says('gift-builder')).toContain('about return gifts');
});

test('every group of questions gets a tile, also one the owner wrote', () => {
  expect(topicOf('Orders & Payments')).toMatchObject({ short: 'Payments', icon: 'card' });
  expect(topicOf('Cancellations, Returns & Support').short).toBe('Returns & Help');
  expect(topicOf('Return gifts')).toMatchObject({ short: 'Return gifts', icon: 'gift' }); // the names used before
  expect(topicOf('Returns')).toMatchObject({ short: 'Returns', icon: 'headset' });
  expect(topicOf('School visits')).toMatchObject({ short: 'School visits', icon: 'chat' });
  expect(QUESTIONS.every(([group, ask, answer]) => group.length <= 60 && ask.length <= 300 && answer.length <= 3000)).toBe(true); // the server's limits
});

const parcel = (status, more = {}) => ({ status, courierName: 'India Post', steps: [], say: [], items: [{ orderItemId: 1, quantity: 2 }], ...more });
const sale = (status, more = {}) => ({ status, needsDelivery: true, next: [], parcels: [], returns: [], refundable: 0, items: [{ id: 1, quantity: 2 }], ...more });

test('a parcel’s everyday step stands first', () => {
  const all = ['Shipped', 'OutForDelivery', 'DeliveryFailed', 'Delivered', 'RtoInitiated'];
  expect(parcelNext(parcel('AwbGenerated', { say: all, steps: ['cancel'] }))).toBe('Shipped');
  expect(parcelNext(parcel('Shipped', { say: all.slice(1) }))).toBe('Delivered');
  expect(parcelNext(parcel('RtoInitiated', { say: ['Delivered', 'RtoDelivered'] }))).toBe('RtoDelivered');
  expect(parcelNext(parcel('ReturnRequested', { isReturn: true, say: ['ReturnInTransit', 'Returned'] }))).toBe('ReturnInTransit');
  // With a courier of its own: the label, the pickup, the list, then only asking.
  expect(parcelNext(parcel('Pending', { steps: ['send', 'cancel'] }))).toBe('send');
  expect(parcelNext(parcel('AwbGenerated', { steps: ['label', 'pickup', 'track'] }))).toBe('label');
  expect(parcelNext(parcel('AwbGenerated', { steps: ['label', 'pickup', 'track'], labelUrl: 'x' }))).toBe('pickup');
  expect(parcelNext(parcel('InTransit', { steps: ['label', 'track'] }))).toBe('track');
  expect(parcelNext(parcel('Delivered'))).toBe(null);
});

test('an order says where it is and what comes next', () => {
  expect(orderNext(sale('PendingPayment'))).toMatchObject({ title: 'Waiting for payment' });
  expect(orderNext(sale('PendingPayment')).main).toBeUndefined();
  expect(orderNext(sale('Confirmed', { next: ['Processing', 'Packed'] }))).toMatchObject({ title: 'Ready to pack', main: 'new' });
  expect(orderNext(sale('Confirmed', { needsDelivery: false, next: ['Processing', 'Packed', 'Delivered'] })).main).toBe('Delivered');
  const made = parcel('AwbGenerated');
  expect(orderNext(sale('Packed', { next: ['Shipped'], parcels: [made] }))).toMatchObject({ title: 'Packed for India Post', parcel: made });
  // Two parcels: what isn't packed yet comes before what is already on its way.
  const half = parcel('Shipped', { items: [{ orderItemId: 1, quantity: 1 }] });
  expect(unpacked(sale('Packed', { parcels: [half, parcel('Cancelled')] }))).toBe(1);
  expect(orderNext(sale('Packed', { parcels: [half] }))).toMatchObject({ title: '1 piece is still to pack', main: 'new' });
  expect(orderNext(sale('Shipped', { parcels: [parcel('Delivered'), parcel('Shipped')] })).title).toBe('On its way with India Post');
  expect(orderNext(sale('Shipped', { next: ['Delivered'] })).main).toBe('Delivered');
  const [asked, agreed] = [{ status: 'Requested', reason: 'Torn' }, { status: 'Approved', reason: 'Torn' }];
  expect(orderNext(sale('ReturnRequested', { returns: [agreed, asked] }))).toMatchObject({ main: 'return', back: asked });
  expect(orderNext(sale('ReturnRequested', { returns: [agreed] })).title).toBe('Waiting for the goods to come back');
  expect(orderNext(sale('Returned', { refundable: 158 })).main).toBe('refund');
  for (const done of ['Delivered', 'Cancelled', 'Refunded', 'Returned']) expect(orderNext(sale(done))).toBe(null);
});
