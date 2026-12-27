// The pages behind the home page, used the way a parent and the owner would. Everything runs in the browser: there is no server yet.
import { test, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

const PAGES = ['books', 'gifts', 'toys', 'search', 'product/book', 'product/teddy', 'gift-builder', 'track', 'request/other', 'request/back/teddy', 'request/help', 'help', 'about', 'policy/returns', 'owner/orders', 'owner/products', 'owner/pricing', 'owner/gifts', 'owner/pages', 'owner/reports', 'nowhere'];
const later = days => new Date(Date.now() + days * 864e5).toISOString().slice(0, 10);
const open = async (page, path) => {
  await page.goto('about:blank');
  await page.goto(`/#/${path}`);
  await expect(page.locator('.page').getByRole('heading').first()).toBeVisible();
};
const fillWho = async (page, posted = true) => {
  await page.getByLabel('Your name').fill('Test Parent');
  await page.getByLabel('Phone number or email').fill('9000000000');
  if (!posted) return;
  await page.getByLabel('Address', { exact: true }).fill('1 Test Street');
  await page.getByLabel('PIN code').fill('600001');
};
const orderId = page => page.url().split('/').pop();

for (const [i, some] of [PAGES.slice(0, 7), PAGES.slice(7, 14), PAGES.slice(14)].entries()) test(`E${i + 1}. every page fits the screen, has one heading, no errors and no accessibility problems`, async ({ page }, info) => {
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

test('F. from a product to a delivered order, with a payment that fails first', async ({ page }) => {
  await open(page, 'toys');
  await page.getByRole('link', { name: 'Brown teddy' }).click();
  await page.getByRole('button', { name: 'One more' }).click();
  await page.locator('.buy-row').getByRole('button', { name: 'Add to cart' }).click();
  await expect(page.locator('.buy-row')).toContainText('2 in cart');
  await page.getByRole('button', { name: 'Cart, 2 items' }).click();
  await page.getByRole('dialog').getByRole('link', { name: 'Try the checkout' }).click();
  await expect(page.getByRole('dialog')).toBeHidden();
  await expect(page.locator('.row.all b')).toHaveText('₹458'); // 2 × 199 + 60
  await page.getByRole('button', { name: 'Go to payment' }).click();
  await expect(page.getByText('Please type your name.')).toBeVisible();
  await expect(page.getByLabel('Your name')).toBeFocused();
  await fillWho(page);
  await page.getByRole('checkbox').check();
  await page.getByRole('button', { name: 'Go to payment' }).click();
  await expect(page.getByRole('heading', { name: 'Pay ₹458' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Cart, 0 items' })).toBeVisible();
  const id = orderId(page);
  await page.getByRole('button', { name: 'Payment fails' }).click();
  await expect(page.getByText('Nothing was taken')).toBeVisible();
  await expect(page.locator('.way [aria-current]')).toContainText('Waiting for payment');
  await page.getByRole('button', { name: 'Payment works' }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Confirmed');
  await open(page, 'owner/orders');
  for (const next of ['Checked and packed', 'On its way', 'Delivered']) await page.getByRole('button', { name: `Mark: ${next}` }).click();
  await open(page, 'track');
  await page.getByLabel('Order or request number').fill(id);
  await page.getByLabel('Phone number or email').fill('9111111111');
  await page.getByRole('button', { name: 'Look' }).click();
  await expect(page.getByText('We found nothing')).toBeVisible();
  await page.getByLabel('Phone number or email').fill('9000000000');
  await page.getByRole('button', { name: 'Look' }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Delivered');
});

test('G. a gift pack: 26 books open the own design, 25 close it, and the offer is accepted, paid and approved', async ({ page }) => {
  await open(page, 'gift-builder');
  const next = page.getByRole('button', { name: 'Next' });
  await page.getByRole('button', { name: '26', exact: true }).click();
  await next.click();
  await page.getByRole('radio', { name: /^Space/ }).check();
  await page.getByLabel(/The child’s name/).check();
  await expect(page.locator('.sum-up')).toContainText('Design: Space');
  await page.getByRole('button', { name: 'Back' }).click();
  await page.getByLabel(/Number of books/).fill('25');
  await page.getByLabel(/Number of books/).blur();
  await expect(page.locator('.told')).toContainText('26 books or more');
  await expect(page.locator('.sum-up')).not.toContainText('Design: Space');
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
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('We have your enquiry');
  const id = orderId(page);
  const owner = async name => { await open(page, 'owner/orders'); await page.getByRole('button', { name: `Mark: ${name}` }).click(); await open(page, `order/${id}`); };
  await owner('Price offer ready');
  await page.getByRole('button', { name: 'Accept the offer' }).click();
  await page.getByRole('button', { name: 'Payment works' }).click();
  await owner('Design ready to check');
  await page.getByRole('button', { name: 'Approve the design' }).click();
  await owner('Being made');
  await expect(page.locator('.way [aria-current]')).toContainText('Being made');
});

test('H. search and filters find products, and an empty search offers a request', async ({ page }) => {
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
  await expect(page.getByText(/RQ-/)).toBeVisible();
  await open(page, 'owner/requests');
  await expect(page.locator('.cards-list')).toContainText('A kite');
});

test('I. the owner changes a price, a stock and the home page, and the shop follows', async ({ page }) => {
  await open(page, 'owner/products');
  const teddy = page.locator('.cards-list li', { hasText: 'Brown teddy' });
  await teddy.getByLabel('Price in the shop').fill('210');
  await teddy.getByLabel('Price in the shop').blur();
  await teddy.getByLabel('Pieces on the shelf').fill('0');
  await teddy.getByLabel('Pieces on the shelf').blur();
  await open(page, 'product/teddy');
  await expect(page.locator('.big')).toContainText('₹210');
  await expect(page.getByRole('button', { name: 'Add to cart' })).toHaveCount(0);
  await expect(page.getByRole('link', { name: 'Tell me when it is back' })).toBeVisible();
  await open(page, 'owner/pages');
  await page.getByRole('checkbox', { name: 'The book to turn' }).uncheck();
  await page.goto('/');
  await expect(page.locator('#party')).toBeVisible();
  await expect(page.locator('#book')).toHaveCount(0);
  await expect(page.locator('.product h4').first()).toHaveText('Kaanum Pongal colouring book'); // now the shelf has it
  await open(page, 'owner/reports');
  await expect(page.locator('.owner')).toContainText('Brown teddy: price ₹199 to ₹210');
});

test('J. a price is approved only by the owner, with a reason when there is a warning', async ({ page }) => {
  await open(page, 'owner/pricing');
  await page.getByLabel(/Supplier or printing price/).fill('100');
  await page.getByLabel(/Supplier or printing price/).blur();
  await expect(page.locator('.advice')).toContainText('₹129');
  const approve = page.getByRole('button', { name: 'Approve this price' });
  await expect(approve).toBeDisabled();
  await page.getByLabel('Why do you still want this price?').fill('First try');
  await expect(page.locator('.advice')).toContainText('The price in the shop is ₹199');
  await approve.click();
  await expect(page.locator('.advice')).toContainText('The price in the shop is ₹129');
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

test('L. buyers don’t download the owner’s pages, and the home page loads no other page', async ({ page }) => {
  const got = [];
  page.on('request', r => got.push(r.url()));
  await page.goto('/');
  await page.waitForLoadState('networkidle');
  expect(got.filter(u => /Pages-|Owner-/.test(u))).toEqual([]);
  await open(page, 'books');
  expect(got.filter(u => /Owner-/.test(u))).toEqual([]);
  expect(got.filter(u => !u.startsWith('http://localhost:4173') && !u.startsWith('about:') && !u.startsWith('data:'))).toEqual([]);
});
