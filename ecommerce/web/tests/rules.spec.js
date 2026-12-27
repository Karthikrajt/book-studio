// The shop's rules without a browser: sums, stock, order steps and smart pricing. The names in brackets are the tests of the owner's document.
import { test, expect } from '@playwright/test';
import { applyEdits, byId } from '../src/products.js';
import { START, EMPTY_GIFT, askGift, askRequest, cancel, cleanShop, csv, find, fit, giftWrong, isCustom, kept, left, nextStep, onHand, orderCart, priceGift, step, wrong } from '../src/rules.js';
import { NO_COST, market, profit, recommend, unitCost, warnings } from '../src/pricing.js';

test.beforeEach(({}, info) => test.skip(info.project.name !== 'phone-390', 'the same on every screen'));
test.afterEach(() => applyEdits({}));

const NOW = Date.UTC(2027, 0, 10);
const WHO = { name: 'Test', contact: '9000000000', address: '1 Test Street', pin: '600001' };
const own = { ...EMPTY_GIFT, books: 26, theme: 'Space', name: true, photo: true, addons: ['teddy'], surprise: 'teddy', need: '2027-02-01' };
const go = (shop, id, ...who) => who.reduce((s, by) => step(s, id, by, NOW), shop);

test('own designs need 26 books, and go away with their charges at 25 (A02)', () => {
  const shop = cleanShop(null);
  expect(isCustom(fit(own).gift)).toBe(true);
  const less = fit({ ...own, books: 25 });
  expect(isCustom(less.gift)).toBe(false);
  expect(less.told.join()).toContain('26 books or more');
  const { theme, name, photo } = shop.charges;
  expect(priceGift(shop, own).each - priceGift(shop, { ...own, books: 25 }).each).toBe(theme + name + photo);
  // An order that was made up by hand is put right too.
  const sent = askGift(shop, { ...own, books: 25 }, WHO, NOW).shop.orders[0];
  expect(sent.gift).toMatchObject({ theme: '', name: false, photo: false, custom: false });
});

test('only our own themes and real add-ons can be ordered (A02)', () => {
  expect(fit({ ...own, theme: 'Spider-Man' }).gift.theme).toBe('');
  expect(fit({ ...own, addons: ['teddy', 'book', 'sword'] }).gift.addons).toEqual(['teddy']);
});

test('the pack price is the sum of its lines, times the books, with delivery', () => {
  const shop = cleanShop({ giftPrices: { teddy: 150 }, charges: { pouch: 12, wrap: 6 } });
  const price = priceGift(shop, { ...EMPTY_GIFT, books: 10, addons: ['teddy'], surprise: 'us' });
  expect(price.each).toBe(byId('book-a5').price + 150 + 12 + 6);
  expect(price.total).toBe(price.each * 10 + shop.delivery);
});

test('a surprise item that leaves the pack has to be chosen again (A04)', () => {
  const next = fit({ ...own, addons: [] });
  expect(next.gift.surprise).toBe('none');
  expect(next.told.join()).toContain('choose again');
});

test('two orders can never sell the same piece, and a cancelled order gives it back (A03)', () => {
  let shop = cleanShop({ stock: { teddy: 3 } });
  const first = orderCart(shop, { teddy: 2 }, WHO, NOW);
  shop = first.shop;
  expect(left(shop, 'teddy')).toBe(1);
  expect(orderCart(shop, { teddy: 2 }, WHO, NOW)).toBeNull();
  shop = cancel(shop, first.id, NOW);
  expect(left(shop, 'teddy')).toBe(3);
  // A PDF never runs out.
  expect(orderCart(cleanShop(null), { book: 1 }, WHO, NOW).shop.orders[0].delivery).toBe(0);
});

test('the shelf goes down once, when the parcel leaves', () => {
  const made = orderCart(cleanShop({ stock: { teddy: 5 } }), { teddy: 2 }, WHO, NOW);
  let shop = go(made.shop, made.id, 'buyer', 'owner');
  expect([onHand(shop, 'teddy'), kept(shop, 'teddy')]).toEqual([5, 2]);
  shop = go(shop, made.id, 'owner');
  expect([onHand(shop, 'teddy'), kept(shop, 'teddy'), left(shop, 'teddy')]).toEqual([3, 0, 3]);
  shop = go(shop, made.id, 'owner', 'owner', 'owner');
  expect(shop.orders[0].status).toBe('delivered');
  expect(nextStep(shop.orders[0])).toBeNull();
});

test('an own design is never made before it is paid and approved (A06)', () => {
  const made = askGift(cleanShop(null), own, WHO, NOW);
  let shop = made.shop;
  // The owner can only make the offer. Trying on and on changes nothing until the buyer has acted.
  shop = go(shop, made.id, 'owner', 'owner', 'owner', 'owner');
  expect(shop.orders[0].status).toBe('quoted');
  shop = go(shop, made.id, 'buyer', 'owner', 'buyer', 'owner', 'owner');
  expect(shop.orders[0].status).toBe('design');
  shop = go(shop, made.id, 'buyer', 'owner');
  expect(shop.orders[0].status).toBe('production');
  expect(shop.orders[0].steps.map(([s]) => s)).toEqual(['enquiry', 'quoted', 'accepted', 'paid', 'design', 'approved', 'production']);
  expect(cancel(shop, made.id).orders[0].status).toBe('production');
});

test('an offer ends after 7 days, and can’t be accepted when the things have gone', () => {
  const made = askGift(cleanShop({ stock: { teddy: 30 } }), own, WHO, NOW);
  const shop = go(made.shop, made.id, 'owner');
  expect(step(shop, made.id, 'buyer', NOW + 8 * 864e5).orders[0].status).toBe('quoted');
  expect(step({ ...shop, stock: { teddy: 25 } }, made.id, 'buyer', NOW).orders[0].status).toBe('quoted');
  expect(step(shop, made.id, 'buyer', NOW).orders[0].status).toBe('accepted');
});

test('an accepted price stays when the shop price changes (PR-06)', () => {
  const made = orderCart(cleanShop(null), { teddy: 1 }, WHO, NOW);
  applyEdits({ teddy: { price: 999 } });
  expect(made.shop.orders[0].lines[0].price).toBe(199);
  expect(orderCart(made.shop, { teddy: 1 }, WHO, NOW).shop.orders[0].lines[0].price).toBe(999);
});

test('dates, contact and PIN code are checked', () => {
  const shop = cleanShop({ noPins: '19, 744' });
  expect(giftWrong(shop, { ...own, need: '' }, NOW)).toHaveProperty('need');
  expect(giftWrong(shop, { ...own, need: '2027-01-01' }, NOW)).toHaveProperty('need');
  expect(giftWrong(shop, { ...own, event: '2027-01-20', need: '2027-01-21' }, NOW)).toHaveProperty('need');
  expect(giftWrong(shop, own, NOW)).toEqual({});
  expect(Object.keys(wrong(shop, {}, true))).toEqual(['name', 'contact', 'address', 'pin']);
  expect(wrong(shop, { ...WHO, pin: '744101' }, true)).toHaveProperty('pin');
  expect(wrong(shop, { ...WHO, contact: 'me@home.in' }, true)).toEqual({});
});

test('an order opens only with its number and the right contact (A09)', () => {
  const made = orderCart(cleanShop(null), { teddy: 1 }, WHO, NOW);
  expect(find(made.shop, made.id.toLowerCase(), '+91 90000 00000').order.id).toBe(made.id);
  expect(find(made.shop, made.id, '9111111111')).toBeNull();
  expect(find(made.shop, made.id, '')).toBeNull();
  const asked = askRequest(made.shop, { kind: 'back', about: 'teddy', name: 'T', contact: 'A@b.in' }, NOW);
  expect(find(asked.shop, asked.id, 'a@B.in').request.status).toBe('New');
});

test('broken saved data starts fresh, and a table can’t carry a formula', () => {
  expect(cleanShop({ orders: 'x', low: null, charges: { pouch: 1 } })).toMatchObject({ orders: [], low: 10, charges: { pouch: 1, wrap: 6 } });
  expect(csv([['=1+1', 5, 'a "b"']])).toBe('"\'=1+1","5","a ""b"""');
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

test('a home page order saved before its parts changed still works', () => {
  const kept = cleanShop({ sections: ['why', 'party', 'gifts', 'cards'], hidden: ['why'] }).sections;
  expect(kept.slice(0, 2)).toEqual(['party', 'cards']);
  expect([...kept].sort()).toEqual([...START.sections].sort());
});
