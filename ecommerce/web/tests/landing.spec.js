import { test, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { AGES, BUDGETS, CHILDREN, KINDS, MOST_CHILDREN, PRODUCTS, byId, cleanCart, from, matches, places, rupees, total, withAmount } from '../src/products.js';
import { FACTS } from '../src/facts.jsx';
import { press, weigh } from './helpers.js';

const phone = page => page.viewportSize().width < 860;
const cartButton = page => page.getByRole('button', { name: /^Cart, / });
const products = page => page.locator('.product');

function watchErrors(page) {
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  page.on('console', m => m.type() === 'error' && errors.push(m.text()));
  return errors;
}

/** Waits until a glide to a part of the page has ended: the browser ignores a second glide to the same place. */
const atRest = page => page.evaluate(() => new Promise(done => {
  let [last, still] = [scrollY, 0];
  const look = () => { still = scrollY === last ? still + 1 : 0; last = scrollY; if (still > 12) done(); else requestAnimationFrame(look); };
  look();
}));

const cutWords = page => page.evaluate(() =>
  [...document.querySelectorAll('h1,h2,h3,p,dt,dd,a,button,legend,strong,label span')]
    .filter(e => e.checkVisibility({ visibilityProperty: true }) && !e.closest('.skip,.note'))
    .filter(e => {
      const r = e.getBoundingClientRect();
      return r.width > 0 && (r.left < -1 || r.right > innerWidth + 1 || e.scrollWidth > e.clientWidth + 2 && getComputedStyle(e).display !== 'inline');
    })
    .map(e => e.textContent));

test('A. nothing is wider than the screen and no words are cut', async ({ page }) => {
  const errors = watchErrors(page);
  await page.goto('/');
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  expect(await cutWords(page)).toEqual([]);
  expect(errors).toEqual([]);
});

test('A. the first screen says what the shop sells and shows the way in', async ({ page }) => {
  await page.goto('/');
  const height = page.viewportSize().height;
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Little gifts. Big adventures.');
  await expect(page.locator('.hero p')).toHaveText(/books, toys and return gifts/i);
  const box = await page.getByRole('link', { name: 'Explore gifts' }).boundingBox();
  expect(box.y + box.height).toBeLessThanOrEqual(height);
});

test('A. a price is seen within two screens, and products within three', async ({ page }) => {
  await page.goto('/');
  const place = async sel => ((await page.locator(sel).first().boundingBox()).y) / page.viewportSize().height;
  expect(await place('.card b')).toBeLessThan(2);
  expect(await place('.product .price')).toBeLessThan(3);
});

test('B. every button and link has a name and is at least 48 px high', async ({ page }) => {
  await page.goto('/');
  const bad = () => page.evaluate(() =>
    [...document.querySelectorAll('a[href],button,.party label')]
      .filter(e => e.checkVisibility({ visibilityProperty: true }))
      .filter(e => e.offsetHeight < 48 || !(e.getAttribute('aria-label') || e.textContent.trim() || e.querySelector('img[alt]')?.alt))
      .map(e => e.outerHTML.slice(0, 90)));
  expect(await bad()).toEqual([]);
  await press(products(page).first().getByRole('button', { name: /Add to cart/ }));
  await cartButton(page).click();
  expect(await bad()).toEqual([]);
});

test('B. every link leads to a part of the page or to a kind of product', async ({ page }) => {
  await page.goto('/');
  const missing = await page.evaluate(kinds =>
    [...document.querySelectorAll('a[href^="#"]')].map(a => a.getAttribute('href').slice(1)).filter(id => !id.startsWith('/') && !kinds.includes(id) && !document.getElementById(id)), Object.keys(KINDS));
  expect(missing).toEqual([]);
});

test('B. the menu, a card and an old link each open the page of that kind', async ({ page }) => {
  const shows = async kind => {
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(KINDS[kind].name);
    await expect(page.locator('.tile strong')).toHaveText(PRODUCTS.filter(p => p.kind === kind).map(p => p.name));
  };
  await page.goto('/');
  if (phone(page)) await page.getByRole('button', { name: 'Menu' }).click();
  await page.getByRole('navigation', { name: 'Shop', exact: true }).getByRole('link', { name: 'Add-ons' }).click();
  await shows('toys');
  await page.goto('/');
  await page.locator('.card.books').click();
  await shows('books');
  for (const [old, kind] of [['return-gifts', 'gifts'], ['toys', 'toys']]) {
    await page.goto('about:blank');
    await page.goto(`/#${old}`);
    await shows(kind);
  }
});

test('B. nothing on the home page is shown twice', async ({ page }) => {
  await page.goto('/');
  // The book has its own part, so the shelf shows four of the others, the kinds in turn.
  const [toys, gifts] = ['toys', 'gifts'].map(kind => PRODUCTS.filter(p => p.kind === kind).map(p => p.name));
  await expect(products(page).locator('h3')).toHaveText([toys[0], gifts[0], toys[1], gifts[1]]);
  await expect(page.getByRole('button', { name: `Add to cart: ${byId('book').name}` })).toHaveCount(1);
  const headings = await page.locator('main h2').allTextContents();
  expect(new Set(headings).size).toBe(headings.length);
  for (const to of ['#/books', '#/toys', '#/gifts', '#/gift-builder']) await expect(page.locator(`main a[href="${to}"]`)).toHaveCount(1);
});

test('B. the hero and the footer lead to their parts of the page', async ({ page }) => {
  await page.goto('/');
  // Each link is pressed once the page has come to rest, as a person would, and the part must rest right under the header.
  const gap = part => page.evaluate(id => Math.round(document.querySelector(id).getBoundingClientRect().top - document.querySelector('header').getBoundingClientRect().bottom), part);
  for (const [name, part] of [['Discover our books', '#book'], ['Explore gifts', '#shop'], ['Party gift finder', '#party']]) {
    if (name === 'Party gift finder' && phone(page)) await page.locator('footer').getByRole('button', { name: 'Shop' }).click();
    await page.getByRole('link', { name }).click();
    await expect.poll(async () => { const at = await gap(part); return at >= 0 && at <= 20; }, { timeout: 10_000 }).toBe(true);
    await atRest(page);
    expect(await gap(part)).toBeGreaterThanOrEqual(0);
    expect(await gap(part)).toBeLessThanOrEqual(20);
  }
});

test('B. the shelf leads to every product, and "Add to cart" has one colour', async ({ page }) => {
  await page.goto('/');
  const colours = await page.locator('main .buy .button').evaluateAll(all => [...new Set(all.map(e => getComputedStyle(e).backgroundColor))]);
  expect(colours).toHaveLength(1);
  await page.getByRole('link', { name: `See all ${PRODUCTS.filter(p => !p.of).length} gifts` }).click();
  await expect(page.locator('.tile')).toHaveCount(PRODUCTS.filter(p => !p.of).length);
});

test('B. the lists at the end of the page open with a tap on a phone, and are open on a computer', async ({ page }) => {
  await page.goto('/');
  const refunds = page.locator('footer').getByRole('link', { name: 'Refunds' });
  const open = page.locator('footer').getByRole('button', { name: /^Policies/ });
  if (await open.isVisible()) {
    await expect(refunds).toBeHidden();
    await open.click();
    await expect(open).toHaveAttribute('aria-expanded', 'true');
  } else expect(phone(page)).toBe(false);
  await refunds.click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Refunds');
});

test('B. nothing on the page is a placeholder', async ({ page }) => {
  await page.goto('/');
  await expect(page.locator('#root')).not.toContainText(/to be confirmed|will be written|coming soon|lorem/i);
});

test('B. a tap outside closes the phone menu', async ({ page }) => {
  test.skip(!phone(page), 'computers show the whole menu');
  await page.goto('/');
  const menu = page.getByRole('button', { name: 'Menu' });
  await menu.click();
  await page.mouse.click(20, page.viewportSize().height - 20);
  await expect(menu).toHaveAttribute('aria-expanded', 'false');
});

test('B. cards of one kind have the same size', async ({ page }) => {
  await page.goto('/');
  const sizes = sel => page.locator(sel).evaluateAll(all => new Set(all.map(e => `${Math.round(e.offsetWidth / 2)} x ${Math.round(e.offsetHeight / 2)}`)).size);
  expect(await sizes('.card')).toBe(1);
  expect(await sizes('.product .stand')).toBe(1);
  expect(await sizes('.product .button')).toBe(1);
});

test('B. the children never cover a button, a heading or a product name', async ({ page }) => {
  await page.goto('/');
  const covered = () => page.evaluate(() => {
    const words = [...document.querySelectorAll('.shelf :is(.button, h2, h3), .party :is(h2, p, label)')];
    return [...document.querySelectorAll('.party-head img')].flatMap(img => {
      const a = img.getBoundingClientRect();
      return words.filter(e => {
        const b = e.getBoundingClientRect();
        return Math.min(a.right, b.right) - Math.max(a.left, b.left) > 4 && Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top) > 4;
      }).map(e => e.textContent);
    });
  });
  expect(await covered()).toEqual([]);
  if (phone(page)) return;
  // Between the usual screen sizes too.
  for (const width of [860, 900, 960, 1100, 1199, 1200, 1320]) {
    await page.setViewportSize({ width, height: 800 });
    expect(await covered(), `${width} px wide`).toEqual([]);
  }
});

test('B. every product is marked as a sample', async ({ page }) => {
  await page.goto('/');
  await expect(products(page).locator('.sample')).toHaveCount(await products(page).count());
  await expect(page.locator('.book-buy .sample')).toBeVisible();
});

test('B. an old link to the parents\' part still works', async ({ page }) => {
  await page.goto('/#parents');
  await expect(page.locator('#faq h2')).toBeInViewport({ timeout: 10_000 });
});

test('B. the page works with the keyboard alone', async ({ page }) => {
  await page.goto('/');
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  await page.keyboard.press('Tab');
  await expect(page.getByRole('link', { name: 'Skip to the products' })).toBeFocused();
  const names = [];
  for (let i = 0; i < 70; i++) {
    await page.keyboard.press('Tab');
    names.push(await page.evaluate(() => {
      const e = document.activeElement;
      if (e === document.body) return 'the end';
      const ring = e.matches('input') ? e.nextElementSibling : e;
      return `${e.name || e.getAttribute('aria-label') || e.textContent.trim()}${getComputedStyle(ring).outlineStyle === 'none' ? ' WITHOUT A RING' : ''}`;
    }));
  }
  for (const name of ['Cart, 0 items', 'Explore gifts', 'Discover our books', 'Look at Brown teddy', 'Add to cart: Brown teddy', 'Turn it round', 'age', 'children', 'budget', 'gift', 'Or build your own gift pack', 'Add 20 to cart', phone(page) ? 'Policies (drafts)' : 'Privacy policy']) expect(names).toContain(name);
  expect(names.filter(n => n.includes('WITHOUT A RING'))).toEqual([]);
});

test('B. the phone menu closes with Escape and gives the focus back', async ({ page }) => {
  test.skip(!phone(page), 'computers show the whole menu');
  await page.goto('/');
  const menu = page.getByRole('button', { name: 'Menu' });
  await menu.click();
  await expect(menu).toHaveAttribute('aria-expanded', 'true');
  await page.keyboard.press('Escape');
  await expect(menu).toHaveAttribute('aria-expanded', 'false');
  await expect(menu).toBeFocused();
});

test('C. the party helper shows the gifts that fit, one for each guest, and the right total', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/');
  const party = page.locator('#party');
  const pick = label => party.getByRole('radio', { name: label, exact: true }).check();
  for (const age of AGES)
    for (const budget of BUDGETS) {
      await pick(age.label);
      await pick(budget.label);
      const found = matches(age, budget);
      expect(found.length).toBeGreaterThan(0);
      for (const p of found) expect(p.price <= budget.to && p.ages.includes(age.id) && !p.pdf).toBe(true);
      await expect(party.locator('.gifts strong')).toHaveText(found.map(p => p.name));
      await party.locator('.gifts label').last().click();
      const last = found.at(-1);
      for (const n of CHILDREN) {
        await pick(String(n));
        await expect(party.getByRole('status')).toHaveText(`${rupees(last.price * n)} for ${n} × ${last.name}`);
        await expect(party.locator('.table i')).toHaveCount(n);
      }
    }
  await party.getByRole('button', { name: 'One child fewer' }).click();
  await expect(party.getByRole('button', { name: 'Add 49 to cart' })).toBeVisible();
  for (let n = 49; n < MOST_CHILDREN; n++) await party.getByRole('button', { name: 'One child more' }).click();
  await expect(party.getByRole('button', { name: 'One child more' })).toBeDisabled();
});

test('C. the cart: add, change, remove, and it is still there after a reload', async ({ page }) => {
  await page.goto('/');
  await press(page.getByRole('button', { name: 'Add to cart: Brown teddy' }));
  await expect(page.locator('.note')).toContainText('Brown teddy added.');
  await expect(page.locator('.flying')).toHaveCount(0);
  await page.getByRole('button', { name: 'Add 20 to cart' }).click();
  await expect(cartButton(page)).toHaveAccessibleName('Cart, 21 items');
  await page.reload();
  await expect(cartButton(page)).toHaveAccessibleName('Cart, 21 items');
  await cartButton(page).click();
  const cart = page.getByRole('dialog');
  await expect(cart.locator('.sum b')).toHaveText('₹1,399');
  await cart.getByRole('button', { name: 'One more: Brown teddy' }).click();
  await expect(cart.locator('.sum b')).toHaveText('₹1,598');
  await cart.getByRole('button', { name: 'Remove Silk potli gift bags' }).click();
  await expect(cart.locator('.sum b')).toHaveText('₹398');
  await expect(cart).toContainText('Ordering is not open yet');
  await cart.getByRole('button', { name: 'Remove Brown teddy' }).click();
  await expect(cart).toContainText('Your cart is empty');
  await cart.getByRole('button', { name: 'Back to the shop' }).click();
  await expect(cart).toBeHidden();
});

test('C. a product in the cart says how many, and can be changed and removed right there', async ({ page }) => {
  await page.goto('/');
  const teddy = products(page).filter({ hasText: 'Brown teddy' });
  await press(teddy.getByRole('button', { name: 'Add to cart: Brown teddy' }));
  await expect(teddy.getByRole('status')).toHaveText('1 in cart');
  await expect(teddy.getByRole('button', { name: 'One fewer: Brown teddy' })).toBeDisabled();
  await expect(teddy.getByRole('button', { name: 'One more: Brown teddy' })).toBeFocused();
  for (let i = 0; i < 2; i++) await teddy.getByRole('button', { name: 'One more: Brown teddy' }).click();
  await teddy.getByRole('button', { name: 'One fewer: Brown teddy' }).click();
  await expect(teddy.getByRole('status')).toHaveText('2 in cart');
  await expect(cartButton(page)).toHaveAccessibleName('Cart, 2 items');
  // Nothing sticks out of its product, however many there are.
  const party = page.locator('#party');
  await party.getByRole('button', { name: 'Add 20 to cart' }).click();
  await party.getByRole('radio', { name: '50', exact: true }).check();
  await party.getByRole('button', { name: 'Make it 50' }).click();
  await expect(party.getByRole('group', { name: /In your cart/ }).getByRole('status')).toHaveText('50 in cart');
  expect(await cutWords(page)).toEqual([]);
  expect(await page.evaluate(() => [...document.querySelectorAll('.product .buy *')].filter(e => e.getBoundingClientRect().right > e.closest('.product').getBoundingClientRect().right).length)).toBe(0);
  await teddy.getByRole('button', { name: 'Remove Brown teddy' }).click();
  await expect(teddy.getByRole('button', { name: 'Add to cart: Brown teddy' })).toBeFocused();
  await expect(cartButton(page)).toHaveAccessibleName('Cart, 50 items');
});

test('C. the cart groups the products by kind', async ({ page }) => {
  await page.goto('/');
  for (const name of ['Silk potli gift bags', 'Brown teddy', byId('book').name, 'Wooden stacking rings']) await press(page.getByRole('button', { name: `Add to cart: ${name}` }));
  await cartButton(page).click();
  const cart = page.getByRole('dialog');
  await expect(cart.locator('h3')).toHaveText(['Books', 'Add-ons', 'Return gifts']);
  await expect(cart.getByRole('region', { name: 'Add-ons' }).locator('strong')).toHaveText(['Brown teddy', 'Wooden stacking rings']);
  await cart.getByRole('button', { name: 'Remove Silk potli gift bags' }).click();
  await expect(cart.locator('h3')).toHaveText(['Books', 'Add-ons']);
});

test('C. a PDF book goes into the cart once, and says that nothing is posted', async ({ page }) => {
  await page.goto('/');
  const book = page.locator('#book');
  await press(book.getByRole('button', { name: `Add to cart: ${byId('book').name}` }));
  await expect(page.locator('.note')).toContainText('added.');
  await expect(book).toContainText('1 in cart');
  await expect(book.getByRole('button', { name: /One more|Add to cart/ })).toHaveCount(0);
  await expect(cartButton(page)).toHaveAccessibleName('Cart, 1 item');
  await cartButton(page).click();
  await expect(page.getByRole('dialog')).toContainText('No delivery charge: a PDF is a file.');
  await page.keyboard.press('Escape');
  await book.getByRole('button', { name: /^Remove/ }).click();
  await expect(cartButton(page)).toHaveAccessibleName('Cart, 0 items');
});

test('C. a product opens with what you get, and closes with Escape, the cross and the back button', async ({ page }) => {
  await page.goto('/');
  const look = page.getByRole('button', { name: 'Look at Wooden stacking rings' });
  const sheet = page.getByRole('dialog');
  await look.click();
  await expect(sheet).toContainText('One stand and five rings');
  expect(await cutWords(page)).toEqual([]);
  await page.keyboard.press('Escape');
  await expect(sheet).toBeHidden();
  await expect(look).toBeFocused();
  await look.click();
  await sheet.getByRole('button', { name: 'Close' }).click();
  await expect(sheet).toBeHidden();
  await page.waitForTimeout(200);
  await look.click();
  await expect(sheet).toBeVisible();
  await page.goBack();
  await expect(sheet).toBeHidden();
  await expect(page).toHaveURL('/');
  await look.click();
  await sheet.getByRole('button', { name: 'Add to cart' }).click();
  await expect(sheet).toContainText('1 in cart');
  await sheet.getByRole('button', { name: 'View cart' }).click();
  await expect(sheet.getByRole('heading', { name: 'Your cart' })).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(cartButton(page)).toHaveAccessibleName('Cart, 1 item');
});

test('C. every help button opens its own text', async ({ page }) => {
  await page.goto('/');
  if (phone(page)) await page.locator('footer').getByRole('button', { name: 'Help' }).click();
  for (const name of Object.values(FACTS).map(f => f.title)) {
    await page.getByRole('navigation', { name: 'Help' }).getByRole('button', { name }).click();
    await expect(page.getByRole('dialog').getByRole('heading')).toHaveText(name);
    await page.keyboard.press('Escape');
    await expect(page.getByRole('dialog')).toBeHidden();
    await page.waitForTimeout(150);
  }
});

test('D. no accessibility problems are found, on the page, in the details and in the cart', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/');
  const check = async () => {
    const { violations } = await new AxeBuilder({ page }).analyze();
    expect(violations.map(v => `${v.id}: ${v.nodes.map(n => n.target).join(' ')}`)).toEqual([]);
  };
  if (phone(page)) for (const list of await page.locator('.foot-open').all()) await list.click();
  await check();
  await page.getByRole('button', { name: 'Look at Brown teddy' }).click();
  await check();
  await page.getByRole('dialog').getByRole('button', { name: 'Add to cart' }).click();
  await check();
  await page.keyboard.press('Escape');
  await expect(page.getByRole('dialog')).toBeHidden();
  await check();
  await cartButton(page).click();
  await check();
});

const swing = page => page.locator('.leaf.right').evaluate(e => {
  const m = new DOMMatrix(getComputedStyle(e).transform);
  return Math.abs(Math.round(Math.atan2(-m.m13, m.m11) * 180 / Math.PI));
});

test('E. the blue doors start shut and open once by themselves; words and button are there from the start', async ({ page }) => {
  let free;
  const held = new Promise(done => { free = done; });
  await page.route(/door-.*webp/, async r => { await held; await r.continue(); });
  await page.goto('/', { waitUntil: 'commit' });
  await expect(page.getByRole('link', { name: 'Explore gifts' })).toBeVisible();
  expect(await swing(page)).toBe(0);
  free();
  await expect.poll(() => swing(page)).toBe(98);
});

test('E. the open doors cover no words', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/');
  const [door, top] = await page.locator('.leaf.left').evaluate(e => { const r = e.getBoundingClientRect(); return [r.left, r.top]; });
  for (const part of ['.hero h1 span', '.hero p', '.hero .button']) {
    const box = await page.locator(part).evaluate(e => { const r = document.createRange(); r.selectNodeContents(e); const b = r.getBoundingClientRect(); return { right: b.right, bottom: b.bottom }; });
    expect(box.right <= door || box.bottom <= top + 1).toBe(true);
  }
});

test('E. all five children are inside the doorway, and no face is covered', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/');
  const way = await page.locator('.doorway').evaluate(e => { const { left, right, top } = e.getBoundingClientRect(); return { left, right, top }; });
  const children = await page.locator('.children img').evaluateAll(all => all.map(e => { const r = e.getBoundingClientRect(); return { left: r.left, right: r.right, top: r.top, bottom: r.bottom }; }));
  expect(children).toHaveLength(4); // Dishu and Ruva share one picture
  const slack = (way.right - way.left) * 0.03; // the pictures have a clear edge
  for (const c of children) {
    expect(c.left).toBeGreaterThanOrEqual(way.left - slack);
    expect(c.right).toBeLessThanOrEqual(way.right + slack);
    expect(c.top).toBeGreaterThan(way.top);
  }
  // The little boy sits in front of the girl, below her face, and beside the others.
  const [brothers, girl, boy, little] = children;
  expect(little.top).toBeGreaterThan(girl.top + (girl.bottom - girl.top) * 0.6);
  expect(little.left).toBeGreaterThanOrEqual(brothers.right - slack);
  expect(little.right).toBeLessThanOrEqual(boy.left + slack);
});

test('E. the book turns to its back and front, and by dragging', async ({ page }) => {
  await page.goto('/');
  const book = page.locator('.turning');
  await page.locator('.book-stage').scrollIntoViewIfNeeded();
  await expect(book).toHaveAttribute('data-side', 'front');
  await page.getByRole('button', { name: 'Turn it round' }).click();
  await expect(book).toHaveAttribute('data-side', 'back');
  await page.getByRole('button', { name: 'Turn it round' }).click();
  await expect(book).toHaveAttribute('data-side', 'front');
  await page.locator('.book-stage').evaluate(e => e.scrollIntoView({ block: 'center', behavior: 'instant' }));
  const box = await page.locator('.book-stage').boundingBox();
  await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
  await page.mouse.down();
  await page.mouse.move(box.x + box.width / 2 - 150, box.y + box.height / 2, { steps: 5 });
  await page.mouse.up();
  await expect(book).toHaveAttribute('data-side', 'back');
});

test('F. if the door pictures can\'t load, the way into the shop is open', async ({ page }) => {
  await page.route(/door-.*webp/, r => r.abort());
  await page.goto('/');
  await expect(page.locator('.leaf')).toHaveCount(0);
  await expect(page.locator('.wall')).toBeVisible();
});

test('F. the shop front, its words and the products show before the script arrives', async ({ page }) => {
  await page.route(/assets\/.*\.js/, r => r.abort());
  await page.goto('/');
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  await expect(products(page)).toHaveCount(4);
});

test('F. a visitor who scrolls before the script arrives stays where they are', async ({ page }) => {
  const errors = watchErrors(page);
  let free;
  const held = new Promise(done => { free = done; });
  await page.route(/assets\/.*\.js/, async r => { await held; await r.continue(); });
  await page.goto('/', { waitUntil: 'commit' });
  await expect(page.locator('#party h2')).toBeVisible();
  await page.evaluate(() => scrollTo({ top: 1500, behavior: 'instant' }));
  const before = await page.evaluate(() => scrollY);
  free();
  await page.waitForFunction(() => document.querySelector('.scene').dataset.ready === 'true');
  expect(Math.abs(await page.evaluate(() => scrollY) - before)).toBeLessThan(5);
  expect(errors).toEqual([]);
});

test('F. where the browser refuses to keep things, the cart still works', async ({ page }) => {
  const errors = watchErrors(page);
  await page.addInitScript(() => {
    Object.defineProperty(window, 'localStorage', { get() { throw new DOMException('refused', 'SecurityError'); } });
    history.pushState = () => { throw new DOMException('refused', 'SecurityError'); };
  });
  await page.goto('/');
  await press(page.getByRole('button', { name: 'Add to cart: Brown teddy' }));
  await cartButton(page).click();
  await expect(page.getByRole('dialog').locator('.sum b')).toHaveText('₹199');
  await page.keyboard.press('Escape');
  await expect(page.getByRole('dialog')).toBeHidden();
  expect(errors).toEqual([]);
});

test('G. with reduced motion nothing moves and everything still works', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/');
  expect(await swing(page)).toBe(98);
  await page.waitForTimeout(500);
  const one = await page.screenshot();
  await page.waitForTimeout(800);
  expect((await page.screenshot()).equals(one)).toBe(true);
  await page.getByRole('button', { name: 'Turn it round' }).click();
  await expect(page.locator('.turning')).toHaveAttribute('data-side', 'back');
});

test('H. the page is light: under 1 MB', async ({ page }) => {
  const size = await weigh(page, '/');
  expect(size).toBeGreaterThan(100_000);
  expect(size).toBeLessThan(1_000_000);
});

test('the page loads nothing from other sites, sets no cookies and stays out of search engines', async ({ page }) => {
  const others = [];
  page.on('request', r => { if (!/^(http:\/\/localhost:4173|data:|blob:)/.test(r.url())) others.push(r.url()); });
  await page.goto('/');
  await page.locator('footer').scrollIntoViewIfNeeded();
  await page.waitForTimeout(500);
  expect(others).toEqual([]);
  await expect(page.locator('meta[name=robots]')).toHaveAttribute('content', /noindex/);
  expect(await page.context().cookies()).toEqual([]);
});

test('the rules: cart, prices and places at the table', () => {
  expect(withAmount({}, 'teddy', 2)).toEqual({ teddy: 2 });
  expect(withAmount({ teddy: 2, book: 1 }, 'teddy', 0)).toEqual({ book: 1 });
  expect(withAmount({}, 'book', 5)).toEqual({ book: 1 });
  expect(total({ teddy: 2, book: 1 })).toBe(477);
  expect(cleanCart({ teddy: 3, gone: 1, rings: -2, train: 1.5, book: 9 })).toEqual({ teddy: 3, book: 1 });
  for (const broken of [null, 'x', [1], 4]) expect(cleanCart(broken)).toEqual({});
  expect(from('gifts')).toBe(45);
  for (let n = 1; n <= MOST_CHILDREN; n++) {
    const all = places(n);
    expect(all).toHaveLength(n);
    for (const p of all) expect(p.across > 0.05 && p.across < 0.95 && p.down > 0.5 && p.down < 0.75 && p.size > 0.03).toBe(true);
  }
});
