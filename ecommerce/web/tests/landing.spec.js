import { test, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { END, STOPS, SETS, TIMES, frameAt, loadOrder, nearestLoaded, placeAt } from '../src/walk.js';
import { AGES, BUDGETS, CHILDREN, matches, sum } from '../src/products.js';

const film = page => page.locator("[data-walk=film]");
const frame = page => page.locator('canvas[data-frame]').getAttribute('data-frame').then(Number);
const loaded = (page, set) =>
  expect.poll(() => page.locator('.walk canvas').getAttribute('data-loaded').then(Number), { timeout: 30_000 }).toBe(set.count);
// The scroll stops on whole pixels, so the picture may be one away from the exact sum.
const showsFrame = (page, n) => expect.poll(async () => Math.abs((await frame(page)) - n)).toBeLessThanOrEqual(1);
const setFor = page => (page.viewportSize().width >= page.viewportSize().height ? SETS.wide : SETS.phone);
const goTo = (page, time) =>
  page.evaluate(([t, end]) => {
    const walk = document.querySelector('[data-walk]');
    window.scrollTo({ top: walk.offsetTop + ((walk.offsetHeight - innerHeight) * t) / end, behavior: 'instant' });
  }, [time, END]);

const INK = 0.0125; // how light the ink colour #1f1650 is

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
      .filter(e => e.offsetParent && !e.closest('.skip,dialog,.stop:not(.on)'))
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
      .filter(e => e.offsetHeight < 48 || !(e.getAttribute('aria-label') || e.textContent.trim()))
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

test('B. a link to one part opens the page there', async ({ page }) => {
  await page.goto('/#toys');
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
  for (const name of ['Cart', 'Open the doors', 'Add to cart: Brown teddy', 'Front', 'Back', 'age', 'children', 'budget', 'Choose Silk potli gift bags', 'Contact']) expect(names).toContain(name);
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

test('C. every mix of age, children and budget shows the gifts that fit', async ({ page }) => {
  await page.goto('/');
  const cards = page.locator('.finder li');
  for (const age of AGES)
    for (const budget of BUDGETS) {
      await page.getByRole('radio', { name: age.label, exact: true }).check();
      await page.getByRole('radio', { name: budget.label, exact: true }).check();
      const found = matches(age, budget);
      expect(found.length).toBeGreaterThan(0);
      for (const p of found) expect(p.price <= budget.to && p.ages.includes(age.id)).toBe(true);
      await expect(cards.getByRole('heading')).toHaveText(found.map(p => p.name));
      for (const children of CHILDREN) {
        await page.getByRole('radio', { name: children.label, exact: true }).check();
        await expect(cards.first().locator('p')).toHaveText(sum(found[0], children));
      }
    }
  expect(sum({ price: 199 }, { count: 50 })).toBe('₹199 × 50 = ₹9,950');
  await cards.first().getByRole('button').click();
  await expect(page.getByRole('dialog')).toContainText('50 × Brown teddy');
});

test('D. no accessibility problems are found', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/');
  const { violations } = await new AxeBuilder({ page }).analyze();
  expect(violations.map(v => `${v.id}: ${v.nodes.map(n => n.target).join(' ')}`)).toEqual([]);
});

test('D. dark words on the pictures have a contrast of at least 4.5', async ({ page }) => {
  await page.goto('/');
  await loaded(page, setFor(page));
  await page.addStyleTag({ content: '.words *{color:transparent!important}.stop{transition:none!important}' });
  for (const stop of STOPS)
    for (const time of [stop.from < 0 ? 0 : stop.from + 1, stop.at, Math.min(END, stop.to - 1)]) {
      await goTo(page, time);
      await showsFrame(page, frameAt(time));
      const boxes = await page.locator('.stop.on .words > *').evaluateAll(all =>
        all.map(e => {
          const r = document.createRange();
          r.selectNodeContents(e);
          const b = r.getBoundingClientRect();
          return { x: b.x, y: b.y, width: b.width, height: b.height };
        }));
      for (const clip of boxes) {
        const shot = (await page.screenshot({ clip })).toString('base64');
        const darkest = await page.evaluate(async data => {
          const image = await createImageBitmap(await (await fetch(`data:image/png;base64,${data}`)).blob());
          const c = new OffscreenCanvas(image.width, image.height);
          const g = c.getContext('2d');
          g.drawImage(image, 0, 0);
          const d = g.getImageData(0, 0, c.width, c.height).data;
          const lin = v => ((v /= 255) <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4);
          const all = [];
          for (let i = 0; i < d.length; i += 4) all.push(0.2126 * lin(d[i]) + 0.7152 * lin(d[i + 1]) + 0.0722 * lin(d[i + 2]));
          all.sort((a, b) => a - b);
          return all[Math.floor(all.length * 0.02)];
        }, shot);
        expect.soft((darkest + 0.05) / (INK + 0.05), `${stop.title} at ${time}`).toBeGreaterThanOrEqual(4.5);
      }
    }
});

test('E. the doors show the right picture, forwards and backwards', async ({ page }) => {
  const errors = watchErrors(page);
  await page.goto('/');
  const set = setFor(page);
  await loaded(page, set);
  for (const time of [0, 20, 44, 76, 108, 125, 76, 44, 0]) {
    await goTo(page, time);
    await showsFrame(page, frameAt(time));
  }
  expect(errors).toEqual([]);
});

test('E. a slow scroll glides: the picture changes with every small step', async ({ page }) => {
  await page.goto('/');
  const set = setFor(page);
  await loaded(page, set);
  await expect(page.locator('canvas[data-smooth=true]')).toBeVisible();
  const place = async () => (await page.locator('canvas[data-place]').getAttribute('data-place')).split('+').reduce((a, b) => +a + +b);
  const looks = new Set();
  let last = 0;
  for (let time = 38; time < 39.4; time += 0.3) {
    await goTo(page, time);
    await expect.poll(async () => Math.abs((await place()) - placeAt(time))).toBeLessThan(0.4);
    await page.waitForTimeout(500); // the picture follows the scroll softly
    const now = await place();
    if (last) {
      // Two pictures for one step of time here, so 0.3 of time is 0.6 of a picture.
      expect(now - last).toBeGreaterThan(0.45);
      expect(now - last).toBeLessThan(0.75);
    }
    last = now;
    looks.add((await page.locator('.walk .stage').screenshot()).toString('base64'));
  }
  expect(looks.size).toBe(5);
});

test('F. where fetch is refused, the doors still glide', async ({ page }) => {
  await page.addInitScript(() => { window.fetch = () => Promise.reject(new TypeError('refused')); });
  await page.goto('/');
  await loaded(page, setFor(page));
  await expect(page.locator('canvas[data-smooth=true]')).toBeVisible();
  await goTo(page, 76);
  await showsFrame(page, frameAt(76));
});

test('F. without WebGL the walk still shows its pictures', async ({ page }) => {
  await page.addInitScript(() => {
    const get = HTMLCanvasElement.prototype.getContext;
    HTMLCanvasElement.prototype.getContext = function (kind, ...rest) { return /webgl/.test(kind) ? null : get.call(this, kind, ...rest); };
  });
  await page.goto('/');
  const set = setFor(page);
  await loaded(page, set);
  await goTo(page, 76);
  await showsFrame(page, frameAt(76));
});

test('E. the children\'s film plays, then goes on in a loop, and rests out of sight', async ({ page }) => {
  await page.goto('/');
  const [loop, first] = [page.locator('.film video').first(), page.locator('.film video').last()];
  await expect.poll(() => first.evaluate(v => v.currentTime)).toBeGreaterThan(0.3);
  await expect.poll(() => loop.evaluate(v => v.currentTime), { timeout: 20_000 }).toBeGreaterThan(0.2);
  await expect(first).toBeHidden();
  await goTo(page, 60);
  await expect.poll(() => loop.evaluate(v => v.paused)).toBe(true);
  await page.evaluate(() => scrollTo({ top: 0, behavior: 'instant' }));
  await expect.poll(() => loop.evaluate(v => v.paused)).toBe(false);
});

test('E. "Open the doors" leads to the doors, and a door button to its room', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('link', { name: 'Open the doors' }).click();
  const heading = page.locator('.stop.on').getByRole('heading');
  await expect(heading).toHaveText(STOPS[0].title, { timeout: 15_000 });
  await page.locator('.stop.on').getByRole('link', { name: 'Return gifts' }).click();
  await expect(heading).toHaveText('Return gifts', { timeout: 15_000 });
});

test('F. if the children\'s film can\'t load, its still picture shows', async ({ page }) => {
  await page.route(/film\/.*\.mp4/, r => r.abort());
  await page.goto('/');
  await expect(page.locator('[data-opening=still] img')).toBeVisible();
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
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
  await page.route(/doors\/.*\.webp/, r => r.abort());
  await page.goto('/');
  await expectStills(page);
});

test('F. with the data saver on, the film is never fetched', async ({ page }) => {
  await page.addInitScript(() => Object.defineProperty(navigator, 'connection', { value: { saveData: true } }));
  const fetched = new Set();
  page.on('request', r => /doors\/|\.mp4/.test(r.url()) && fetched.add(r.url()));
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

test('H. the page and both films stay within their limits', async ({ page }) => {
  const sizes = { page: 0, film: 0, doors: 0 };
  page.on('response', async r => {
    const size = (await r.request().sizes().catch(() => null))?.responseBodySize ?? 0;
    sizes[/\.mp4/.test(r.url()) ? 'film' : /doors\//.test(r.url()) ? 'doors' : 'page'] += size;
  });
  await page.goto('/', { waitUntil: 'load' });
  await loaded(page, setFor(page));
  expect(sizes.page).toBeLessThan(1_000_000);
  expect(sizes.film).toBeLessThan(3_200_000);
  expect(sizes.doors).toBeLessThan(setFor(page) === SETS.phone ? 4_000_000 : 6_000_000);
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
    expect(TIMES).toHaveLength(set.count);
    const order = loadOrder(set.count);
    expect([...order].sort((a, b) => a - b)).toEqual([...Array(set.count).keys()]);
    expect(frameAt(0)).toBe(0);
    expect(frameAt(END)).toBe(set.count - 1);
    // The places never jump or go back.
    for (let t = 0; t < END; t += 0.1) {
      const step = placeAt(t + 0.1) - placeAt(t);
      expect(step).toBeGreaterThanOrEqual(0);
      expect(step).toBeLessThan(0.21);
    }
  }
  const some = new Array(10);
  some[2] = some[8] = {};
  expect(nearestLoaded(some, 4)).toBe(2);
  expect(nearestLoaded(some, 9)).toBe(8);
  expect(nearestLoaded(new Array(3), 1)).toBe(-1);
});
