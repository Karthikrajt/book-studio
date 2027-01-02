// The pages behind the home page, as a page without a server shows them: with samples, and nothing can be ordered.
// Buying, accounts and the admin portal are tested with the real server in full/full.spec.js.
import { test, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

const PAGES = ['books', 'gifts', 'toys', 'search', 'product/book', 'product/teddy', 'wishlist', 'gift-builder', 'checkout', 'track', 'account', 'request/other', 'request/back/teddy', 'request/help', 'help', 'about', 'policy/returns', 'nowhere'];
const later = days => new Date(Date.now() + days * 864e5).toISOString().slice(0, 10);
const open = async (page, path) => {
  await page.goto('about:blank');
  await page.goto(`/#/${path}`);
  await expect(page.locator('.page').getByRole('heading').first()).toBeVisible();
};
/** Plays the server for one enquiry, and says what the page sent. */
const enquiries = async page => {
  const sent = [];
  await page.route('**/api/v1/enquiries', r => { sent.push(r.request().postDataJSON()); return r.fulfill({ json: { number: 'RQ-TEST22' } }); });
  return sent;
};
const fillWho = async (page, posted = true) => {
  await page.getByLabel('Your name').fill('Test Parent');
  await page.getByLabel('Phone number or email').fill('9000000000');
  if (!posted) return;
  await page.getByLabel('Address', { exact: true }).fill('1 Test Street');
  await page.getByLabel('PIN code').fill('600001');
};

for (const [i, some] of [PAGES.slice(0, 6), PAGES.slice(6, 12), PAGES.slice(12)].entries()) test(`E${i + 1}. every page fits the screen, has one heading, no errors and no accessibility problems`, async ({ page }, info) => {
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  page.on('console', m => m.type() === 'error' && errors.push(m.text()));
  await page.emulateMedia({ reducedMotion: 'reduce' });
  for (const path of some) {
    await open(page, path);
    await expect(page.getByRole('heading', { level: 1 }), path).toHaveCount(1);
    const wide = await page.evaluate(() => [...document.querySelectorAll('.page *')].filter(e => { const r = e.getBoundingClientRect(); return r.width > 1 && (r.right > innerWidth + 1 || r.left < -1); }).map(e => e.outerHTML.slice(0, 90)));
    expect(wide, path).toEqual([]);
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), path).toBe(true);
    const small = await page.evaluate(() => [...document.querySelectorAll('.page :is(button, .button, input:not([type=radio], [type=checkbox]), select, summary)')].filter(e => e.checkVisibility() && e.getBoundingClientRect().height < 44).map(e => e.outerHTML.slice(0, 90)));
    expect(small, path).toEqual([]);
    if (['phone-390', 'computer-1280'].includes(info.project.name)) {
      const { violations } = await new AxeBuilder({ page }).analyze();
      expect(violations.map(v => `${path} ${v.id}: ${v.nodes.map(n => n.target).join(' ')}`)).toEqual([]);
    }
  }
  expect(errors).toEqual([]);
});

test('G. a gift pack: 26 books open the own design, 25 close it, and the enquiry is sent', async ({ page }) => {
  const sent = await enquiries(page);
  await open(page, 'gift-builder');
  const next = page.getByRole('button', { name: 'Next' });
  await page.getByRole('button', { name: '26', exact: true }).click();
  await next.click();
  await page.getByRole('radio', { name: /^Space/ }).check();
  await page.getByLabel(/Personalised Name Printing/).check();
  await expect(page.locator('.sum-up')).toContainText('Custom Theme / Cover Design: Space');
  await page.getByRole('button', { name: 'Back' }).click();
  await page.getByLabel(/Number of books/).fill('25');
  await page.getByLabel(/Number of books/).blur();
  await expect(page.locator('.told')).toContainText('26 books or more');
  await expect(page.locator('.sum-up')).not.toContainText('Custom Theme / Cover Design: Space');
  await next.click();
  await expect(page.getByRole('radio', { name: /^Space/ })).toBeDisabled();
  await page.getByRole('button', { name: 'Back' }).click();
  await page.getByRole('button', { name: '26', exact: true }).click();
  await next.click();
  await page.getByRole('radio', { name: /^Space/ }).check();
  await next.click();
  await page.getByLabel(/Little wooden train/).check();
  // Every step has its name, and one price is always in sight: in the bar of a phone, or beside the form.
  for (const name of ['Books', 'Design', 'Add-ons', 'Packing', 'Dates', 'Check']) await expect(page.locator('.steps-bar').getByText(name, { exact: true })).toBeVisible();
  await expect(page.locator('.steps-bar')).toBeInViewport();
  const price = page.locator('.pack-bar .price, .sum-up .all').filter({ visible: true }).first();
  await expect(price).toBeInViewport();
  await expect(price).toContainText('26 packs');
  await expect(next).toBeInViewport();
  await next.click();
  await page.getByRole('radio', { name: 'Wrap: Little wooden train' }).check();
  await next.click();
  await next.click();
  await expect(page.getByText('Please choose the date you need the gifts.')).toBeVisible();
  await page.getByLabel('Date you need the gifts').fill(later(20));
  await next.click();
  await expect(page.locator('.facts')).toContainText('We wrap: Little wooden train');
  await fillWho(page);
  await page.getByRole('button', { name: 'Send enquiry' }).click();
  await expect(page.locator('.thanks')).toContainText('RQ-TEST22');
  expect(sent[0]).toMatchObject({ kind: 'gift', name: 'Test Parent', details: { Packs: 26, Design: 'Space', 'Printed name': false, 'Prices were samples': true, PIN: '600001' } });
});

test('F. a sample can’t be ordered, and the checkout says so', async ({ page }) => {
  await open(page, 'product/teddy');
  await page.locator('.buy-row').getByRole('button', { name: 'Add to cart' }).click();
  await open(page, 'checkout');
  await expect(page.locator('.page')).toContainText(/not open yet/i);
  await expect(page.getByRole('button', { name: /pay/i })).toHaveCount(0);
});

test('M. the price and the button of a product are on the first screen, and nothing covers them', async ({ page }) => {
  for (const id of ['book', 'teddy', 'potli']) {
    await open(page, `product/${id}`);
    const bar = page.locator('.buy-bar');
    await expect(bar.locator('.price b')).toBeInViewport({ ratio: 1 });
    await expect(bar.getByRole('button', { name: /Add to cart/ })).toBeInViewport({ ratio: 1 });
    await bar.getByRole('button', { name: /Add to cart/ }).click();
    await expect(bar.getByRole('button', { name: /^Remove/ })).toBeInViewport({ ratio: 1 });
    await expect(page.locator('.note')).toHaveAttribute('data-on', 'true');
    const inside = await bar.evaluate(e => [...e.querySelectorAll('button, b, p')].every(x => { const [a, b] = [x.getBoundingClientRect(), e.getBoundingClientRect()]; return a.left >= b.left && a.right <= b.right + 1; }));
    expect(inside, id).toBe(true);
    if (page.viewportSize().width < 860) await expect.poll(async () => { const [n, b] = [await page.locator('.note').boundingBox(), await bar.boundingBox()]; return n.y + n.height <= b.y; }).toBe(true);
    await bar.getByRole('button', { name: /^Remove/ }).click();
    await expect(bar.getByRole('button', { name: /Add to cart/ })).toBeFocused();
  }
  // The end of the page is not hidden behind the bar.
  await page.evaluate(() => window.scrollTo(0, document.body.scrollHeight));
  if (page.viewportSize().width < 860) expect(await page.evaluate(() => document.querySelector('.rights').getBoundingClientRect().bottom <= document.querySelector('.buy-bar').getBoundingClientRect().top)).toBe(true);
});

test('N. a real product: few left, sold out, and the WhatsApp button, all clear of the price and the button', async ({ page }) => {
  const form = (id, name, price, available, isDigital = false) => ({ id, name, price, available, isDigital });
  const product = { id: 'p1', slug: 'picnic', kind: 'books', name: 'Picnic colouring book', shortDescription: 'A day out.', description: 'We pack a basket.', contents: ['One book'], ageRange: '4-8', images: [], rating: 0, reviews: 0, variants: [form('v1', 'PDF to print', 60, 1, true), form('v2', 'Printed, A5', 1120, 2), form('v3', 'Printed, A4', 149, 0)] };
  const shop = { open: true, hasProducts: true, categories: [], states: [], policies: {}, questions: [], homeSections: [], hiddenSections: [], giftCharges: {}, deliveryCharge: 50, freeDeliveryFrom: 499, whatsApp: '919876543210' };
  await page.route('**/api/v1/**', r => {
    const path = new URL(r.request().url()).pathname.replace(/.*\/api\/v1/, '');
    return path === '/shop' ? r.fulfill({ json: shop }) : path === '/products' ? r.fulfill({ json: { items: [product], total: 1 } }) : path === '/products/picnic' ? r.fulfill({ json: { ...product, reviews: [] } }) : r.fulfill({ status: 404, json: {} });
  });
  await open(page, 'product/picnic');
  const bar = page.locator('.buy-bar');
  const ready = page.locator('.ready');
  const phone = page.viewportSize().width < 860;
  const clear = async () => {
    if (!phone) return;
    const [chat, at] = [await page.getByRole('link', { name: 'Write to us on WhatsApp' }).boundingBox(), await bar.boundingBox()];
    expect(chat.y + chat.height).toBeLessThanOrEqual(at.y);
  };
  await expect(ready).toContainText('Nothing is sent by post');
  await page.getByRole('radio', { name: /Printed, A5/ }).check();
  await expect(ready).toContainText('Only 2 left');
  await expect(ready).toContainText('Delivery ₹50 for the whole order, free from ₹499');
  await expect(bar.locator('.price')).toContainText('₹1,120');
  await bar.getByRole('button', { name: 'One more' }).click();
  await expect(bar.getByRole('button', { name: 'One more' })).toBeDisabled();
  await clear();
  await bar.getByRole('button', { name: /Add to cart/ }).click();
  await expect(bar).toContainText('2 in cart');
  expect(await bar.evaluate(e => e.scrollWidth <= e.clientWidth)).toBe(true);
  await page.getByRole('radio', { name: /Printed, A4/ }).check();
  await expect(ready).toContainText('Out of stock');
  await expect(bar.getByRole('link', { name: 'Tell me when it is back' })).toBeInViewport({ ratio: 1 });
  await expect(page.getByRole('link', { name: 'Request this product' })).toBeVisible();
  await expect(bar.getByRole('button')).toHaveCount(0);
});

test('H. search and filters find products, and an empty search offers a request', async ({ page }) => {
  const sent = await enquiries(page);
  await open(page, 'search');
  await expect(page.locator('.tile')).toHaveCount(7);
  await page.getByLabel('Search', { exact: true }).last().fill('pongal');
  await expect(page.locator('.tile')).toHaveCount(1);
  await page.getByLabel('Search', { exact: true }).last().fill('');
  // The everyday filters are buttons: pressed once they are on, pressed again they are off.
  const filters = page.getByRole('group', { name: 'Filters' });
  await expect(filters.getByRole('button', { name: 'All' })).toHaveAttribute('aria-pressed', 'true');
  await filters.getByRole('button', { name: 'Return gifts' }).click();
  await expect(page.locator('.tile')).toHaveCount(3);
  await filters.getByRole('button', { name: 'All' }).click();
  await filters.getByRole('button', { name: 'Up to ₹100' }).click();
  await expect(page.locator('.tile')).toHaveCount(4);
  await filters.getByRole('button', { name: 'Up to ₹100' }).click();
  await expect(page.locator('.tile')).toHaveCount(7);
  await expect(page.getByLabel('Price', { exact: true })).toBeHidden();
  await filters.getByRole('button', { name: 'More filters' }).click();
  for (const name of ['Theme', 'Size', 'Language', 'Age', 'Price', 'Stock', 'Order']) await expect(page.getByLabel(name, { exact: true })).toBeVisible();
  await page.getByLabel('Order', { exact: true }).selectOption('low');
  await expect(page.locator('.tile strong').first()).toHaveText('Small potli bag');
  await page.getByRole('button', { name: 'Clear all' }).click();
  await expect(page.locator('.tile strong').first()).toHaveText('Kaanum Pongal colouring book');
  await page.getByLabel('Price', { exact: true }).selectOption('60');
  await expect(page.locator('.tile')).toHaveCount(2);
  await filters.getByRole('button', { name: 'Add-ons' }).click();
  await expect(page.getByText('Nothing fits yet')).toBeVisible();
  await page.getByRole('link', { name: 'Ask for something else' }).click();
  await page.getByLabel('What are you looking for?').fill('A kite');
  await fillWho(page, false);
  await page.getByRole('button', { name: 'Send', exact: true }).click();
  await expect(page.locator('.thanks')).toContainText('RQ-TEST22');
  expect(sent).toMatchObject([{ kind: 'other', contact: '9000000000', text: 'A kite' }]);
});

test('J. the help page finds an answer by its topic and by a search, and always offers a way to ask', async ({ page }) => {
  await open(page, 'help');
  const topics = page.getByRole('group', { name: 'Topics' }).getByRole('button');
  await expect(topics).toHaveText(['Books', 'Return Gifts', 'Add-ons', 'Payments', 'Delivery', 'Returns & Help']);
  const groups = page.locator('.questions h2');
  await expect(groups).toHaveCount(6);
  await topics.nth(1).click();
  await expect(topics.nth(1)).toHaveAttribute('aria-pressed', 'true');
  await expect(groups).toHaveText(['Return Gifts & Customisation']);
  await expect(groups).toBeInViewport();
  await page.getByText('What if I need fewer than 26 books?').click();
  await expect(page.getByText('The 26-book minimum is only for your own theme')).toBeVisible();
  // A search looks through every topic, also the ones the tile had hidden.
  await page.getByLabel('Search your question').fill('payment fails');
  await expect(topics.nth(1)).toHaveAttribute('aria-pressed', 'false');
  await expect(page.locator('.questions summary')).toHaveText(['What if my payment fails?']);
  await page.getByLabel('Search your question').fill('dinosaur submarine');
  await expect(page.getByText('No question fits these words')).toBeVisible();
  await topics.nth(4).click();
  await expect(page.getByLabel('Search your question')).toHaveValue('');
  await page.getByRole('button', { name: 'Show all questions' }).click();
  await expect(groups).toHaveCount(6);
  await expect(page.locator('.help-more').getByRole('link')).toHaveText(['Ask us or complain', 'Follow my order', 'Ask for something else']); // no WhatsApp number yet
});

test('K. the back button, a sheet and the parts of the home page work together', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: 'Look at Brown teddy' }).click();
  await page.getByRole('dialog').getByRole('link', { name: 'All details' }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Brown teddy');
  await expect(page).toHaveTitle(/Brown teddy/);
  await page.goBack();
  await expect(page.locator('.hero h1')).toBeVisible();
  await expect(page.getByRole('dialog')).toBeHidden();
  await open(page, 'help');
  if (page.viewportSize().width < 860) await page.locator('footer').getByRole('button', { name: 'Shop' }).click();
  await page.getByRole('link', { name: 'Party gift finder' }).click();
  await expect(page.locator('#party h2')).toBeInViewport({ timeout: 10_000 });
});

test('K. every page leads back to the top of the home page', async ({ page }) => {
  const home = async () => {
    await expect(page.locator('.hero h1')).toBeVisible();
    await expect.poll(() => page.evaluate(() => scrollY)).toBe(0);
    await expect(page.locator('.page')).toHaveCount(0);
  };
  for (const path of PAGES) {
    await open(page, path);
    await expect(page.getByRole('navigation', { name: 'Way back' }).getByRole('link', { name: 'Home' })).toBeInViewport();
  }
  await open(page, 'product/teddy');
  await page.getByRole('navigation', { name: 'Way back' }).getByRole('link', { name: 'Home' }).click();
  await home();
  await open(page, 'track');
  await page.getByRole('link', { name: 'Back to the home page' }).click();
  await home();
  await open(page, 'help');
  await page.locator('.brand').click();
  await home();
  await open(page, 'about');
  if (page.viewportSize().width < 860) await page.getByRole('button', { name: 'Menu' }).click();
  await page.getByRole('navigation', { name: 'Shop', exact: true }).getByRole('link', { name: 'Home' }).click();
  await home();
});

test('L. the home page loads no other page, and buyers never download the admin portal', async ({ page }) => {
  const got = [];
  page.on('request', r => got.push(r.url()));
  await page.goto('/');
  await page.waitForLoadState('networkidle');
  expect(got.filter(u => /Pages-|admin/.test(u))).toEqual([]);
  await open(page, 'books');
  expect(got.filter(u => /admin/.test(u))).toEqual([]);
  expect(got.filter(u => !u.startsWith('http://localhost:4173') && !u.startsWith('about:') && !u.startsWith('data:'))).toEqual([]);
});
