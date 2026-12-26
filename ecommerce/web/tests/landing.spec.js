import { test, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { END, STOPS, SETS, frameAt, loadOrder, nearestLoaded, placeAt } from '../src/walk.js';

const film = page => page.locator('[data-walk=film]');
const frame = page => page.locator('canvas[data-frame]').getAttribute('data-frame').then(Number);
const loaded = (page, set) =>
  expect.poll(() => page.locator('.stage canvas').getAttribute('data-loaded').then(Number), { timeout: 30_000 }).toBe(set.count);
// The scroll stops on whole pixels, so the picture may be one away from the exact sum.
const showsFrame = (page, n) => expect.poll(async () => Math.abs((await frame(page)) - n)).toBeLessThanOrEqual(1);
const setFor = page => (page.viewportSize().width >= page.viewportSize().height ? SETS.wide : SETS.phone);
const goTo = (page, time) =>
  page.evaluate(([t, end]) => {
    const walk = document.querySelector('[data-walk]');
    window.scrollTo({ top: walk.offsetTop + ((walk.offsetHeight - innerHeight) * t) / end, behavior: 'instant' });
  }, [time, END]);

function watchErrors(page) {
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  page.on('console', m => m.type() === 'error' && errors.push(m.text()));
  return errors;
}

test('A. nothing is wider than the screen and no words are cut', async ({ page }) => {
  const errors = watchErrors(page);
  await page.goto('/');
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  const cut = await page.evaluate(() =>
    [...document.querySelectorAll('h1,h2,h3,p,dt,dd,a,button,legend,.choice span')]
      .filter(e => e.offsetParent && !e.closest('.skip,dialog'))
      .filter(e => {
        const r = e.getBoundingClientRect();
        return r.width > 0 && (r.left < -1 || r.right > innerWidth + 1 || e.scrollWidth > e.clientWidth + 2);
      })
      .map(e => e.textContent));
  expect(cut).toEqual([]);
  expect(errors).toEqual([]);
});

test('A. at every stop the words and the button fit on the screen', async ({ page }) => {
  await page.goto('/');
  for (const stop of STOPS) {
    await goTo(page, stop.at);
    const part = page.locator('.stop.on');
    await expect(part.getByRole('heading')).toHaveText(stop.title);
    const words = await part.locator('.words').boundingBox();
    const actions = await part.locator('.actions').boundingBox();
    const header = await page.locator('header').boundingBox();
    expect(words.y).toBeGreaterThanOrEqual(header.y + header.height - 4);
    expect(words.y + words.height).toBeLessThanOrEqual(actions.y);
    expect(actions.y + actions.height).toBeLessThanOrEqual(page.viewportSize().height);
  }
});

test('B. every button and link has a name and is at least 48 px high', async ({ page }) => {
  await page.goto('/');
  const bad = await page.evaluate(() =>
    [...document.querySelectorAll('a[href],button,.choice label')]
      .filter(e => e.offsetParent || getComputedStyle(e).position === 'fixed')
      .filter(e => e.getBoundingClientRect().height < 48 || !(e.getAttribute('aria-label') || e.textContent.trim()))
      .map(e => e.outerHTML.slice(0, 90)));
  expect(bad).toEqual([]);
});

test('B. every link leads to a part of the page', async ({ page }) => {
  await page.goto('/');
  const missing = await page.evaluate(() =>
    [...document.querySelectorAll('a[href^="#"]')].map(a => a.getAttribute('href').slice(1)).filter(id => !document.getElementById(id)));
  expect(missing).toEqual([]);
});

test('B. the menu goes to the toys, by touch or click', async ({ page }) => {
  await page.goto('/');
  if (page.viewportSize().width < 768) await page.getByRole('button', { name: 'Menu' }).click();
  await page.getByRole('navigation').getByRole('link', { name: 'Toys' }).click();
  await expect(page.locator('.stop.on').getByRole('heading')).toHaveText('Toys', { timeout: 10_000 });
});

test('B. the page works with the keyboard alone', async ({ page }) => {
  await page.goto('/');
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  await page.keyboard.press('Tab');
  await expect(page.getByRole('link', { name: 'Skip to the products' })).toBeFocused();
  const names = [];
  for (let i = 0; i < 40; i++) {
    await page.keyboard.press('Tab');
    names.push(await page.evaluate(() => {
      const e = document.activeElement;
      return e.value && e.name ? e.name : e.getAttribute('aria-label') || e.textContent.trim();
    }));
  }
  for (const name of ['Cart', 'Open the gift', 'Shop now', 'Front', 'Back', 'children', 'budget', 'Show 20 gifts', 'Contact']) expect(names).toContain(name);
  // Words that can't be seen must not take the focus.
  expect(names).not.toContain('See toys');
});

test('B. the cart opens a message that closes with Escape', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: 'Cart', exact: true }).click();
  await expect(page.getByRole('dialog')).toContainText('Coming soon');
  await page.keyboard.press('Escape');
  await expect(page.getByRole('dialog')).toBeHidden();
  await page.getByRole('button', { name: 'Cart', exact: true }).click();
  await expect(page.getByRole('dialog')).toBeVisible();
});

test('C. every mix of children and budget gives the right words', async ({ page }) => {
  await page.goto('/');
  const button = page.locator('.finder button');
  const total = page.locator('.total');
  const totals = {
    '10|Under ₹50': 'In all: under ₹500', '10|₹50 to ₹100': 'In all: ₹500 to ₹1,000', '10|₹100 to ₹200': 'In all: ₹1,000 to ₹2,000',
    '20|Under ₹50': 'In all: under ₹1,000', '20|₹50 to ₹100': 'In all: ₹1,000 to ₹2,000', '20|₹100 to ₹200': 'In all: ₹2,000 to ₹4,000',
    '30|Under ₹50': 'In all: under ₹1,500', '30|₹50 to ₹100': 'In all: ₹1,500 to ₹3,000', '30|₹100 to ₹200': 'In all: ₹3,000 to ₹6,000',
    '50 or more|Under ₹50': 'For 50 children: under ₹2,500', '50 or more|₹50 to ₹100': 'For 50 children: ₹2,500 to ₹5,000', '50 or more|₹100 to ₹200': 'For 50 children: ₹5,000 to ₹10,000',
  };
  for (const [mix, words] of Object.entries(totals)) {
    const [children, budget] = mix.split('|');
    await page.getByRole('radio', { name: children, exact: true }).check();
    await page.getByRole('radio', { name: budget, exact: true }).check();
    await expect(button).toHaveText(`Show ${children} gifts`);
    await expect(total).toHaveText(words);
  }
  await button.click();
  await expect(page.getByRole('dialog')).toContainText('50 or more return gifts, ₹100 to ₹200 each');
});

test('D. no accessibility problems are found', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/');
  const { violations } = await new AxeBuilder({ page }).analyze();
  expect(violations.map(v => `${v.id}: ${v.nodes.map(n => n.target).join(' ')}`)).toEqual([]);
});

test('D. white words on the pictures have a contrast of at least 4.5', async ({ page }) => {
  await page.goto('/');
  await loaded(page, setFor(page));
  await page.addStyleTag({ content: '.words *{color:transparent!important}.stop{transition:none!important}' });
  for (const stop of STOPS)
    for (const time of [stop.from < 0 ? 0 : stop.from + 1, stop.at, Math.min(END, stop.to - 1)]) {
      await goTo(page, time);
      await showsFrame(page, frameAt(setFor(page), time));
      const boxes = await page.locator('.stop.on .words > *').evaluateAll(all =>
        all.map(e => {
          const r = document.createRange();
          r.selectNodeContents(e);
          const b = r.getBoundingClientRect();
          return { x: b.x, y: b.y, width: b.width, height: b.height };
        }));
      for (const clip of boxes) {
        const shot = (await page.screenshot({ clip })).toString('base64');
        const lightest = await page.evaluate(async data => {
          const image = await createImageBitmap(await (await fetch(`data:image/png;base64,${data}`)).blob());
          const c = new OffscreenCanvas(image.width, image.height);
          const g = c.getContext('2d');
          g.drawImage(image, 0, 0);
          const d = g.getImageData(0, 0, c.width, c.height).data;
          const lin = v => ((v /= 255) <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4);
          const all = [];
          for (let i = 0; i < d.length; i += 4) all.push(0.2126 * lin(d[i]) + 0.7152 * lin(d[i + 1]) + 0.0722 * lin(d[i + 2]));
          all.sort((a, b) => a - b);
          return all[Math.floor(all.length * 0.98)];
        }, shot);
        expect.soft(1.05 / (lightest + 0.05), `${stop.title} at ${time}`).toBeGreaterThanOrEqual(4.5);
      }
    }
});

test('E. the walk shows the right picture, forwards and backwards', async ({ page }) => {
  const errors = watchErrors(page);
  await page.goto('/');
  const set = setFor(page);
  await loaded(page, set);
  for (const time of [0, 20, 65, 90, 113, 158, 113, 65, 0]) {
    await goTo(page, time);
    await showsFrame(page, frameAt(set, time));
  }
  expect(errors).toEqual([]);
});

test('E. a slow scroll glides: the picture changes with every small step', async ({ page }) => {
  await page.goto('/');
  const set = setFor(page);
  await loaded(page, set);
  await expect(page.locator('canvas[data-smooth=true]')).toBeVisible();
  const places = new Set();
  for (let time = 60; time < 61; time += 0.2) {
    await goTo(page, time);
    await expect.poll(async () => Math.abs(Number((await page.locator('canvas[data-place]').getAttribute('data-place')).split('+').reduce((a, b) => +a + +b)) - placeAt(set, time))).toBeLessThan(0.1);
    places.add((await page.locator('.stage').screenshot()).toString('base64'));
  }
  expect(places.size).toBeGreaterThanOrEqual(5);
});

test('F. without WebGL the walk still shows its pictures', async ({ page }) => {
  await page.addInitScript(() => {
    const get = HTMLCanvasElement.prototype.getContext;
    HTMLCanvasElement.prototype.getContext = function (kind, ...rest) { return /webgl/.test(kind) ? null : get.call(this, kind, ...rest); };
  });
  await page.goto('/');
  const set = setFor(page);
  await loaded(page, set);
  await goTo(page, 90);
  await showsFrame(page, frameAt(set, 90));
});

test('E. "Open the gift" walks to the books, and a touch or wheel stops it', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: 'Open the gift' }).click();
  await expect(page.locator('.stop.on').getByRole('heading')).toHaveText('Books', { timeout: 15_000 });
  await page.waitForTimeout(3500); // the walk goes on a little after the words appear
  await goTo(page, 0);
  await expect(page.locator('.stop.on').getByRole('heading')).toHaveText(STOPS[0].title);
  await page.getByRole('button', { name: 'Open the gift' }).click();
  await page.waitForTimeout(1500);
  await page.evaluate(() => window.dispatchEvent(new Event('touchstart')));
  await page.waitForTimeout(300);
  const at = await page.evaluate(() => scrollY);
  await page.waitForTimeout(700);
  expect(Math.abs((await page.evaluate(() => scrollY)) - at)).toBeLessThan(5);
});

test('E. the book turns to its back and front, and by dragging', async ({ page }) => {
  await page.goto('/');
  await page.locator('#turn').scrollIntoViewIfNeeded();
  const stage = page.locator('[data-book]');
  await expect(stage).toHaveAttribute('data-book', '3d', { timeout: 20_000 });
  await expect(stage.locator('canvas')).toBeVisible({ timeout: 20_000 });
  await stage.scrollIntoViewIfNeeded();
  await page.waitForTimeout(2500);
  const front = await stage.screenshot();
  await page.getByRole('button', { name: 'Back' }).click();
  await page.waitForTimeout(2500);
  const back = await stage.screenshot();
  expect(back.equals(front)).toBe(false);
  const box = await stage.boundingBox();
  await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
  await page.mouse.down();
  await page.mouse.move(box.x + box.width / 2 - 120, box.y + box.height / 2, { steps: 4 });
  await page.mouse.up();
  await page.waitForTimeout(2000);
  expect((await stage.screenshot()).equals(back)).toBe(false);
});

async function expectStills(page) {
  const stills = page.locator('[data-walk=stills] .still');
  await expect(stills).toHaveCount(STOPS.length, { timeout: 15_000 });
  for (const [i, stop] of STOPS.entries()) {
    await stills.nth(i).scrollIntoViewIfNeeded();
    await expect(stills.nth(i).getByRole('heading')).toHaveText(stop.title);
    await expect(stills.nth(i).locator('.actions > *').last()).toBeVisible();
  }
}

test('F. if the film pictures are blocked, still pages take over', async ({ page }) => {
  await page.route(/walk\/.*\.webp/, r => r.abort());
  await page.goto('/');
  await expectStills(page);
});

test('F. with the data saver on, the film is never fetched', async ({ page }) => {
  await page.addInitScript(() => Object.defineProperty(navigator, 'connection', { value: { saveData: true } }));
  const fetched = new Set();
  page.on('request', r => /walk\//.test(r.url()) && fetched.add(r.url()));
  await page.goto('/');
  await expectStills(page);
  expect(fetched.size).toBeLessThanOrEqual(STOPS.length);
});

test('F. without 3D the book is a still picture', async ({ page }) => {
  await page.addInitScript(() => {
    const get = HTMLCanvasElement.prototype.getContext;
    HTMLCanvasElement.prototype.getContext = function (kind, ...rest) { return /webgl/.test(kind) ? null : get.call(this, kind, ...rest); };
  });
  await page.goto('/');
  await page.locator('#turn').scrollIntoViewIfNeeded();
  await expect(page.locator('[data-book=flat] img')).toBeVisible();
});

test('G. with reduced motion nothing moves', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/');
  await expect(film(page)).toHaveCount(0);
  await expectStills(page);
  await page.evaluate(() => scrollTo(0, 0));
  await page.waitForTimeout(500);
  const one = await page.screenshot();
  await page.waitForTimeout(1000);
  expect((await page.screenshot()).equals(one)).toBe(true);
});

test('H. the first screen is under 1 MB and the film is within its limit', async ({ page }) => {
  let first = 0;
  let walk = 0;
  let done = false;
  page.on('response', async r => {
    const isWalk = /walk\/.*\.webp/.test(r.url()) && !/000\.webp/.test(r.url());
    const size = (await r.request().sizes().catch(() => null))?.responseBodySize ?? 0;
    if (isWalk) walk += size;
    else if (!done) first += size;
  });
  await page.goto('/', { waitUntil: 'load' });
  await loaded(page, setFor(page));
  done = true;
  expect(first).toBeLessThan(1_000_000);
  expect(walk).toBeLessThan(setFor(page) === SETS.phone ? 4_000_000 : 8_000_000);
});

test('the page loads nothing from other sites and stays out of search engines', async ({ page }) => {
  const others = [];
  page.on('request', r => { if (!/^(http:\/\/localhost:4173|data:|blob:)/.test(r.url())) others.push(r.url()); });
  await page.goto('/');
  await page.locator('#turn').scrollIntoViewIfNeeded();
  await page.waitForTimeout(1500);
  expect(others).toEqual([]);
  await expect(page.locator('meta[name=robots]')).toHaveAttribute('content', /noindex/);
  expect(await page.context().cookies()).toEqual([]);
});

test('the walk rules: loading order and nearest picture', () => {
  for (const set of Object.values(SETS)) {
    const order = loadOrder(set.count);
    expect([...order].sort((a, b) => a - b)).toEqual([...Array(set.count).keys()]);
    expect(frameAt(set, 0)).toBe(0);
    expect(frameAt(set, END)).toBe(set.count - 1);
    // The places never jump or go back.
    for (let t = 0; t < END; t += 0.1) {
      const step = placeAt(set, t + 0.1) - placeAt(set, t);
      expect(step).toBeGreaterThanOrEqual(0);
      expect(step).toBeLessThan(0.31);
    }
  }
  const some = new Array(10);
  some[2] = some[8] = {};
  expect(nearestLoaded(some, 4)).toBe(2);
  expect(nearestLoaded(some, 9)).toBe(8);
  expect(nearestLoaded(new Array(3), 1)).toBe(-1);
});
