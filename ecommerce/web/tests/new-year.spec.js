import { test, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { DEFAULTS, FRIENDS, fromAdmin, fromServer, partsOf, phaseAt, places, split, zoned } from '../src/newyear/rules.js';
import { press, weigh } from './helpers.js';

const MIDNIGHT = Date.parse('2027-01-01T00:00:00+05:30');
const HOUR = 36e5;
const answer = (now, change = {}) => ({
  open: false, hasProducts: false, categories: [], states: [], policies: {}, questions: [], homeSections: [], hiddenSections: [], giftCharges: {},
  newYear: { ...DEFAULTS, now: new Date(now).toISOString(), startsAt: '2026-12-27T18:30:00Z', targetAt: '2026-12-31T18:30:00Z', endsAt: '2027-01-03T18:30:00Z', year: 2027, ...change },
});
/** Opens the shop at this moment. server: what the server's clock says, when it isn't the visitor's. */
async function openAt(page, at, { change, server = at, path = '/index-countdown.html' } = {}) {
  await page.clock.install({ time: at });
  await page.route('**/api/v1/shop', r => r.fulfill({ json: answer(server, change) }));
  await page.goto(path);
}
const scene = page => page.locator('.new-year');
const clockSays = page => page.locator('.ny-unit').evaluateAll(all => all.map(u => Number([...u.querySelectorAll('.flap')].map(f => f.querySelector('i').textContent).join(''))));
const phone = page => page.viewportSize().width < 860;

test('the rules: time left, India\'s midnight, phases and places', () => {
  expect(partsOf(2 * 864e5 + 45296e3)).toEqual([2, 12, 34, 56]);
  expect(partsOf(1)).toEqual([0, 0, 0, 1]); // one second until the very moment
  expect(partsOf(0)).toEqual([0, 0, 0, 0]);
  expect(partsOf(-5000)).toEqual([0, 0, 0, 0]);
  expect(zoned('2027-01-01T00:00', 'Asia/Kolkata')).toBe(MIDNIGHT);
  expect(zoned('2027-01-01T00:00:00', 'America/New_York')).toBe(Date.parse('2027-01-01T05:00:00Z'));
  expect(zoned('2027-07-01T12:00', 'Europe/London')).toBe(Date.parse('2027-07-01T11:00:00Z'));
  const season = fromServer(answer(MIDNIGHT).newYear, MIDNIGHT);
  expect([season.start - 1, season.start, MIDNIGHT - 1, MIDNIGHT, season.end - 1, season.end].map(t => phaseAt(season, t))).toEqual(['off', 'countdown', 'countdown', 'celebration', 'celebration', 'off']);
  expect(fromServer(answer(MIDNIGHT).newYear, MIDNIGHT - HOUR).skew).toBe(HOUR);
  for (const [play, phase] of [['', 'countdown'], ['last', 'countdown'], ['party', 'celebration']]) {
    const now = Date.parse('2030-05-05T05:05:05Z');
    const s = fromAdmin(DEFAULTS, play, now);
    expect(phaseAt(s, now + s.skew)).toBe(phase);
  }
  expect(split('Happy New Year 2027!', 2027)).toEqual(['Happy New Year', '2027', '!']);
  expect(split('Welcome!', 2027)).toEqual(['Welcome!', '', '']);
  const all = places(Object.keys(FRIENDS));
  expect(all).toHaveLength(6);
  for (const some of [all, places(['grandpa']), places(['boy', 'brothers'])]) {
    expect(some[0].left).toBeGreaterThanOrEqual(-0.001);
    expect(some[0].left + some.at(-1).left + some.at(-1).width).toBeCloseTo(1, 2); // in the middle
  }
});

test('the clock shows the real time left, goes on every second, and is right again after a reload', async ({ page }) => {
  await openAt(page, MIDNIGHT - (2 * 864e5 + 45296e3));
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('New Year 2027 is coming!');
  await expect.poll(() => clockSays(page).then(c => c.slice(0, 3))).toEqual([2, 12, 34]);
  const [, , , before] = await clockSays(page);
  await page.clock.runFor(3000);
  expect(before - (await clockSays(page))[3]).toBeGreaterThanOrEqual(3);
  await page.clock.fastForward(HOUR);
  await expect.poll(() => clockSays(page).then(c => c.slice(0, 3))).toEqual([2, 11, 34]);
  await page.route('**/api/v1/shop', async r => r.fulfill({ json: answer(await page.evaluate(() => Date.now())) }));
  await page.reload();
  await expect.poll(() => clockSays(page).then(c => c.slice(0, 3))).toEqual([2, 11, 34]);
});

test('a wrong clock on the visitor\'s phone doesn\'t change the countdown', async ({ page }) => {
  await openAt(page, MIDNIGHT + 9 * HOUR, { server: MIDNIGHT - HOUR });
  await expect.poll(() => clockSays(page).then(c => c[0] * 24 + c[1] + c[2] / 60)).toBeGreaterThan(0.95);
  await expect(scene(page)).toHaveAttribute('data-stage', 'countdown');
});

test('at midnight in India the party begins by itself, without a reload, and ends by itself', async ({ page }) => {
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  await openAt(page, MIDNIGHT - 8000);
  await expect(page.locator('.ny-clock')).toHaveAttribute('data-last', 'true');
  await page.evaluate(() => { window.sameVisit = true; });
  await page.clock.runFor(8200);
  await expect(scene(page)).toHaveAttribute('data-stage', 'leaving');
  await page.clock.runFor(1500);
  await expect(scene(page)).toHaveAttribute('data-stage', 'celebration');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Happy New Year 2027!');
  await expect(page.locator('.ny-welcome')).toContainText('Wishing you and your family joy, good health and lots of smiles!');
  await expect(page.locator('.ny-confetti')).toHaveCount(1);
  await expect(page.locator('.ny-said')).toHaveText('Happy New Year 2027!');
  await expect(page.getByRole('link', { name: 'Explore gift shop' })).toBeVisible({ timeout: 10_000 });
  await page.clock.runFor(3000);
  // Something is really drawn on both canvases.
  for (const c of ['.ny-fireworks', '.ny-confetti']) expect(await page.locator(c).evaluate(e => e.getContext('2d').getImageData(0, 0, e.width, e.height).data.some(v => v > 0)), c).toBe(true);
  expect(await page.evaluate(() => window.sameVisit)).toBe(true);
  await page.clock.fastForward(73 * HOUR);
  await expect(page.locator('.hero .scene')).toBeVisible(); // the blue doors are back
  expect(errors).toEqual([]);
});

test('nothing is wider than the screen, nothing is cut, and the way to the shop is on the first screen', async ({ page }) => {
  for (const [at, path] of [[MIDNIGHT - 864e5, '/index-countdown.html'], [MIDNIGHT + HOUR, '/index-celebration.html']]) {
    await page.route('**/api/v1/shop', r => r.fulfill({ json: answer(at) }));
    await page.goto(path);
    await expect(scene(page)).toHaveAttribute('data-stage', path.includes('count') ? 'countdown' : 'celebration');
    await page.waitForTimeout(1500);
    const size = page.viewportSize();
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    const boxes = await page.locator('.ny-title, .ny-clock, .ny-news, .ny-welcome, .ny-go').evaluateAll(all => all.map(e => { const r = e.getBoundingClientRect(); return { is: e.className, left: r.left, right: r.right, top: r.top, bottom: r.bottom }; }));
    for (const [i, b] of boxes.entries()) {
      expect(b.left, b.is).toBeGreaterThanOrEqual(0);
      expect(b.right, b.is).toBeLessThanOrEqual(size.width + 0.5);
      if (i) expect(b.top, b.is).toBeGreaterThanOrEqual(boxes[i - 1].bottom - 1);
    }
    expect(boxes.at(-1).bottom).toBeLessThanOrEqual(size.height);
    // Nobody stands in front of the words.
    const friends = await page.locator('.ny-friend').evaluateAll(all => all.map(e => { const r = e.getBoundingClientRect(); return { is: e.className, left: r.left, right: r.right, top: r.top, bottom: r.bottom }; }));
    expect(friends).toHaveLength(6);
    for (const f of friends) for (const b of boxes) expect(Math.min(f.right, b.right) - Math.max(f.left, b.left) > 2 && Math.min(f.bottom, b.bottom) - Math.max(f.top, b.top) > 2, `${f.is} over ${b.is}`).toBe(false);
  }
});

test('the shop works during the celebration: menu, products, cart, and a quiet line on the other pages', async ({ page }) => {
  await page.route('**/api/v1/shop', r => r.fulfill({ json: answer(MIDNIGHT + HOUR) }));
  await page.goto('/index-celebration.html');
  await page.getByRole('link', { name: 'Explore gift shop' }).click();
  await press(page.getByRole('button', { name: 'Add to cart: Brown teddy' }));
  await expect(page.getByRole('button', { name: 'Cart, 1 item' })).toBeVisible();
  if (phone(page)) await page.getByRole('button', { name: 'Menu' }).click();
  await page.getByRole('navigation', { name: 'Shop', exact: true }).getByRole('link', { name: 'Books' }).click();
  await expect(page.locator('.ny-line')).toContainText('Happy New Year 2027!');
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await page.goto('/index-celebration.html#/checkout');
  await expect(page.locator('main h1')).toBeVisible();
  await expect(page.locator('.ny-line')).toHaveCount(0);
  await page.goto('/index-celebration.html#/books');
  await page.locator('.ny-line').click();
  await expect(scene(page)).toBeVisible();
});

test('before the shop opens there is only the countdown, and at midnight only the wish', async ({ page }) => {
  await page.clock.install({ time: MIDNIGHT - 6000 });
  await page.route('**/api/v1/shop', async r => r.fulfill({ json: { ...answer(await page.evaluate(() => Date.now())), onlyCountdown: true } }));
  await page.goto('/soon.html#/books');
  await expect(page.locator('.ny-clock')).toHaveAttribute('data-last', 'true');
  await page.waitForTimeout(300);
  const inside = page.locator('#root a, #root button:not(.ny-play, .ny-film *), footer, nav, .cards, .skip');
  await expect(inside).toHaveCount(0); // no way into the shop
  await expect(page.locator('.ny-news')).toBeInViewport({ ratio: 1 });
  const { width, height } = page.viewportSize();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  if (height >= 640) expect(await page.evaluate(() => document.documentElement.scrollHeight)).toBeLessThanOrEqual(height + 1);
  const words = await page.locator('.ny-title, .ny-clock, .ny-news').evaluateAll(all => all.map(e => e.getBoundingClientRect().toJSON()));
  for (const f of await page.locator('.ny-friend').evaluateAll(all => all.map(e => e.getBoundingClientRect().toJSON()))) for (const w of words) expect(Math.min(f.right, w.right) - Math.max(f.left, w.left) > 2 && Math.min(f.bottom, w.bottom) - Math.max(f.top, w.top) > 2, `${width}`).toBe(false);
  await page.evaluate(() => { window.sameVisit = true; });
  await page.clock.runFor(9000);
  await expect(scene(page)).toHaveAttribute('data-stage', 'celebration');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Happy New Year 2027!');
  await page.clock.fastForward(20 * 24 * HOUR); // no date opens the shop, only the owner
  await expect(scene(page)).toHaveAttribute('data-stage', 'celebration');
  await expect(inside).toHaveCount(0);
  expect(await page.evaluate(() => window.sameVisit)).toBe(true);
  await page.goto('/soon-celebration.html');
  await expect(scene(page)).toHaveAttribute('data-stage', 'celebration');
  await expect(page.locator('.ny-welcome')).toBeVisible();
  await expect(inside).toHaveCount(0);
});

test('the New Year film plays when someone asks for it, and nothing of it loads before', async ({ page }) => {
  const films = [];
  page.on('request', q => { if (q.url().endsWith('.mp4')) films.push(q.url()); });
  await page.emulateMedia({ reducedMotion: 'reduce' });
  let year = 2027;
  await page.route('**/api/v1/shop', r => r.fulfill({ json: { ...answer(MIDNIGHT + HOUR, { year }), onlyCountdown: true } }));
  await page.goto('/soon-celebration.html', { waitUntil: 'networkidle' });
  const play = page.getByRole('button', { name: 'Watch our New Year video' });
  await expect(play).toBeInViewport({ ratio: 1 });
  const { width, height } = page.viewportSize();
  expect(await page.evaluate(() => [document.documentElement.scrollWidth <= innerWidth, document.documentElement.scrollHeight <= innerHeight + 1])).toEqual([true, true]);
  const b = await play.boundingBox();
  for (const f of await page.locator('.ny-friend').evaluateAll(all => all.map(e => e.getBoundingClientRect().toJSON()))) expect(Math.min(f.right, b.x + b.width) - Math.max(f.left, b.x) > 2 && Math.min(f.bottom, b.y + b.height) - Math.max(f.top, b.y) > 2, `${width}`).toBe(false);
  const { violations } = await new AxeBuilder({ page }).include('.new-year').analyze();
  expect(violations.map(v => v.id)).toEqual([]);
  expect(films).toEqual([]);
  await play.click();
  const film = page.locator('.ny-film video');
  await expect(film).toBeInViewport({ ratio: 0.99 });
  await expect.poll(() => films.length).toBeGreaterThan(0);
  expect(films[0]).toContain(height > width ? '-tall.mp4' : '-wide.mp4');
  expect((await page.request.get(films[0])).headers()['content-type']).toBe('video/mp4');
  await page.getByRole('button', { name: 'Close the video' }).click();
  await expect(film).toHaveCount(0); // it stops, sound and all
  await expect(play).toBeFocused();
  year = 2028; // the film says 2027
  await page.reload();
  await expect(page.locator('.ny-welcome')).toBeVisible();
  await expect(play).toHaveCount(0);
});

test('when the shop\'s colours change, the New Year changes with them at once', async ({ page }) => {
  await openAt(page, MIDNIGHT + HOUR, { path: '/index-celebration.html' });
  await expect(scene(page)).toHaveAttribute('data-stage', 'celebration');
  const look = () => page.evaluate(() => { const css = (e, p) => getComputedStyle(document.querySelector(e))[p]; return [css('.new-year', 'backgroundImage'), css('.ny-title b', 'backgroundImage'), css('.ny-go', 'backgroundColor'), getComputedStyle(document.querySelector('.ny-fireworks')).getPropertyValue('--ny-1')]; });
  const before = await look();
  await page.evaluate(() => { for (const [name, value] of [['--night', '#123524'], ['--sun', '#7fffd4'], ['--red', '#0a7d55'], ['--books', '#1c6b48']]) document.documentElement.style.setProperty(name, value); });
  const after = await look();
  before.forEach((b, i) => expect(after[i], `part ${i}`).not.toBe(b));
  expect(after[3].trim()).toBe('#7fffd4');
});

test('the owner\'s choices count: friends, fireworks, confetti, screens, own colours', async ({ page }) => {
  await openAt(page, MIDNIGHT + HOUR, { path: '/index-celebration.html', change: { characters: ['grandpa', 'brothers'], fireworks: false, confetti: false, matchTheme: false, charactersMove: false, heading: 'Hello 2027' } });
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Hello 2027');
  await expect(page.locator('.ny-friend')).toHaveCount(2);
  await expect(page.locator('.new-year canvas')).toHaveCount(0);
  await expect(scene(page)).toHaveAttribute('data-own', 'true');
  expect(await page.locator('.grandpa .ny-arm').evaluate(e => e.getAnimations().length)).toBe(0);
  for (const here of [true, false]) { // only on this kind of screen, then only on the other
    await page.route('**/api/v1/shop', r => r.fulfill({ json: answer(MIDNIGHT + HOUR, { onPhones: phone(page) === here, onComputers: phone(page) !== here }) }));
    await page.reload();
    await expect(page.locator(here ? '.new-year' : '.hero .scene')).toBeVisible();
    await expect(page.locator(here ? '.hero .scene' : '.new-year')).toHaveCount(0);
  }
  await page.route('**/api/v1/shop', r => r.fulfill({ json: { ...answer(MIDNIGHT), newYear: null } }));
  await page.reload();
  await expect(page.locator('.hero .scene')).toBeVisible();
});

test('with reduced motion nothing moves, the clock still counts and the party still comes', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await openAt(page, MIDNIGHT - 5000);
  await expect(page.locator('.ny-clock')).toHaveAttribute('data-last', 'true');
  const before = (await clockSays(page))[3];
  await page.clock.runFor(2000);
  expect((await clockSays(page))[3]).toBeLessThan(before);
  await page.clock.runFor(4000);
  await expect(scene(page)).toHaveAttribute('data-stage', 'celebration');
  expect(await scene(page).evaluate(e => e.getAnimations({ subtree: true }).length)).toBe(0);
  const one = await scene(page).screenshot();
  await page.clock.runFor(1500);
  expect((await scene(page).screenshot()).equals(one)).toBe(true);
});

test('no accessibility problems, and the page stays light', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  for (const [at, path] of [[MIDNIGHT - 864e5, '/index-countdown.html'], [MIDNIGHT + HOUR, '/index-celebration.html']]) {
    await page.route('**/api/v1/shop', r => r.fulfill({ json: answer(at) }));
    const size = await weigh(page, path);
    expect(size).toBeGreaterThan(100_000);
    expect(size).toBeLessThan(1_000_000);
    await expect(page.locator('.ny-go')).toBeVisible();
    const { violations } = await new AxeBuilder({ page }).include('.new-year').analyze();
    expect(violations.map(v => `${v.id}: ${v.nodes.map(n => n.target).join(' ')}`)).toEqual([]);
  }
});

test('the words, the clock and the friends are there before the script arrives', async ({ page }) => {
  await page.route(/assets\/.*\.js/, r => r.abort());
  await page.goto('/index-countdown.html');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('New Year 2027 is coming!');
  await expect(page.locator('.ny-friend')).toHaveCount(6);
  await expect(page.getByRole('link', { name: 'Explore gift shop' })).toBeVisible();
  expect(await page.locator('.ny-land > img').evaluate(i => i.complete && i.naturalWidth)).toBeTruthy();
});
