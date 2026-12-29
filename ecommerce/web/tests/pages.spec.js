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

test('H. search and filters find products, and an empty search offers a request', async ({ page }) => {
  const sent = await enquiries(page);
  await open(page, 'search');
  await expect(page.locator('.tile')).toHaveCount(7);
  await page.getByLabel('Search', { exact: true }).last().fill('pongal');
  await expect(page.locator('.tile')).toHaveCount(1);
  await page.getByLabel('Search', { exact: true }).last().fill('');
  await page.getByText('Filters and order').click();
  await page.getByLabel('Price', { exact: true }).selectOption('60');
  await expect(page.locator('.tile')).toHaveCount(2);
  await page.getByLabel('Kind', { exact: true }).selectOption('toys');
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
    await expect(page.locator('.ways').getByRole('link', { name: 'Home' })).toBeInViewport();
  }
  await open(page, 'product/teddy');
  await page.locator('.ways').getByRole('link', { name: 'Home' }).click();
  await home();
  await open(page, 'toys');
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
