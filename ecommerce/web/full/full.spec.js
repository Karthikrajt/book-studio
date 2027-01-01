import { expect, test } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { DEFAULTS } from '../src/newyear/rules.js';

const API = '/api/v1/admin';
const POLICIES = ['terms', 'privacy', 'shipping', 'returns', 'refunds', 'cancel', 'contact'];
const shot = (page, name) => (process.env.SHOTS ? page.screenshot({ path: `${process.env.SHOTS}/${name}.png`, fullPage: true }) : null);
test.describe.configure({ mode: 'serial' });

/** Razorpay's window, played by the stand-in. window.closeIt makes the buyer close it. */
async function razorpay(context) {
  await context.route('https://checkout.razorpay.com/v1/checkout.js', r => r.fulfill({ contentType: 'text/javascript', body: `
    window.Razorpay = class { constructor(o) { this.o = o; } async open() {
      if (window.closeIt) { window.closeIt = false; this.o.modal.ondismiss(); return; }
      const r = await fetch('https://api.razorpay.com/pay', { method: 'POST', body: JSON.stringify({ order: this.o.order_id }) });
      this.o.handler(await r.json());
    } };` }));
  await context.route('https://api.razorpay.com/pay', async r => {
    const answer = await fetch('http://localhost:4180/v1/pay', { method: 'POST', body: r.request().postData() });
    await r.fulfill({ json: await answer.json(), headers: { 'access-control-allow-origin': '*' } });
  });
}
/** Anything the browser complains about fails the test. */
function strict(page) {
  const bad = [];
  page.on('pageerror', e => bad.push(String(e)));
  page.on('console', m => { if (m.type() === 'error' && !/status of 4\d\d/.test(m.text())) bad.push(m.text()); });
  page.on('response', r => { if (r.status() >= 500) bad.push(`${r.status()} ${r.url()}`); });
  return bad;
}
/** The admin's dropdown: open it, type a part of the name, tap it. */
async function choose(field, name, type = name) {
  await field.click();
  await field.pressSequentially(type);
  await field.page().getByRole('option', { name, exact: true }).click();
  await expect(field).toHaveAttribute('aria-expanded', 'false');
}
async function signIn(page) {
  await page.goto('/admin/');
  await page.getByLabel('Email').fill('owner@shop.test');
  await page.getByLabel('Password').fill('full-stack-password');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page.getByRole('heading', { name: /^Good / })).toBeVisible();
}
test('the admin portal and Book Studio can each be installed as an app, and the shop can’t', async ({ page, request }) => {
  // Book Studio's own files are only served by the published app, so its icons are checked in InstalledAppTests.
  await page.goto('/studio/account/login');
  await expect(page.locator('link[rel=manifest]')).toHaveJSProperty('href', 'http://localhost:4181/studio/app.webmanifest');
  await page.goto('/admin/');
  const answer = await request.get(await page.locator('link[rel=manifest]').evaluate(l => l.href));
  expect(answer.headers()['content-type']).toContain('manifest+json');
  for (const icon of (await answer.json()).icons) expect((await request.get(icon.src)).headers()['content-type'], icon.src).toBe('image/png');
  await expect(page.getByRole('link', { name: 'Owner: come in through Book Studio' })).toHaveAttribute('href', '../studio/shop-admin');
  await signIn(page);
  await page.goto('/admin/#/setup');
  // Chrome's test window never offers to install, so the button explains the menu instead.
  await page.getByRole('button', { name: /^Install as an app/ }).click();
  await expect(page.getByText('Open your browser’s menu')).toBeVisible();
  await page.goto('/');
  await expect(page.locator('link[rel=manifest]')).toHaveCount(0);
});
const save = page => page.getByRole('button', { name: 'Save', exact: true });
/** Presses Save and waits for the server: the note of the save before can still be on the screen. */
const saved = (page, button) => Promise.all([page.waitForResponse(r => r.request().method() === 'PUT' && r.ok()), button.click()]);
const said = (page, text) => expect(page.locator('.toast')).toContainText(text);

const PRODUCT = 'Test picnic colouring book';
let order;

test('the shop shows samples and takes no orders until it is opened', async ({ page }) => {
  await signIn(page); // before the New Year of the settings, only the team sees the shop
  await page.goto('/');
  await expect(page.locator('.preview').last()).toContainText('Sample products');
  await expect(page.getByRole('link', { name: 'Write to us on WhatsApp' })).toHaveCount(0); // no number yet
  expect((await page.request.post('/api/v1/checkout', { data: {}, headers: { 'X-Requested-With': 'shop' } })).status()).toBe(400);
});

test('the owner sets up the New Year with a live preview, and from here on the whole shop runs during the celebration', async ({ page }) => {
  const bad = strict(page);
  await signIn(page);
  await page.goto('/admin/#/setup');
  // The menu at the side stays short: Setup's own pages are only on the page Setup, which stays marked while one is open.
  await expect(page.locator('.side').getByRole('link', { name: 'Store details' })).toHaveCount(0);
  await page.getByRole('link', { name: /^New Year The countdown/ }).click();
  await expect(page.locator('.side .room[aria-current]')).toHaveText('Setup');
  await expect(page.locator('main .back')).toBeVisible();
  await expect(page.getByLabel('The New Year begins')).toHaveValue('2027-01-01T00:00');
  // The page's own starting values are the server's.
  const now = await (await page.request.get(`${API}/new-year`)).json();
  for (const [key, value] of Object.entries(DEFAULTS)) expect(typeof value === 'string' && /^20/.test(value) ? now[key].slice(0, 16) : now[key], key).toEqual(value);

  // The frame shows the real shop with what the form says, before anything is saved.
  const shop = page.frameLocator('iframe[title="Preview of the shop"]');
  await expect(shop.getByRole('heading', { level: 1 })).toHaveText('New Year 2027 is coming!');
  await page.getByLabel('Heading of the countdown').fill('Ten, nine, eight');
  await expect(shop.getByRole('heading', { level: 1 })).toHaveText('Ten, nine, eight');
  await page.getByLabel('Prithvik', { exact: true }).uncheck();
  await expect(shop.locator('.ny-friend')).toHaveCount(5);
  await page.getByRole('button', { name: 'Last ten seconds' }).click();
  await expect(shop.locator('.new-year')).toHaveAttribute('data-stage', 'celebration', { timeout: 20_000 }); // it really counts down to it
  await page.getByRole('button', { name: 'Celebration', exact: true }).click();
  await page.getByRole('button', { name: 'Phone', exact: true }).click();
  await expect(shop.getByRole('heading', { level: 1 })).toHaveText('Happy New Year 2027!');
  await page.waitForTimeout(1500);
  await shot(page, 'admin-new-year');
  expect((await (await page.request.get('/api/v1/shop')).json()).newYear.countdownHeading).toBe('New Year 2027 is coming!');

  // What can't be is refused beside its field; preview mode hides it from visitors.
  const day = back => new Date(Date.now() - back * 864e5).toLocaleDateString('en-CA', { timeZone: 'Asia/Kolkata' });
  await page.getByLabel('The New Year begins').fill(`${day(1)}T00:00`);
  await page.getByLabel('The countdown starts').fill(`${day(0)}T00:00`);
  await save(page).click();
  await expect(page.getByText('The countdown has to start before the New Year does.')).toBeVisible();
  await page.getByLabel('The countdown starts').fill(`${day(5)}T00:00`);
  await page.getByLabel('Keep the shop closed: visitors see only this page').uncheck();
  await page.getByLabel('Preview mode: only the team sees it').check();
  await saved(page, save(page));
  const visitor = await page.context().browser().newPage();
  await visitor.goto('/');
  await expect(visitor.locator('.hero .scene')).toBeVisible();
  await visitor.goto('/?new-year-preview=party');
  await expect(visitor.locator('.hero .scene')).toBeVisible(); // the team's preview needs the team's sign-in
  await page.getByLabel('Preview mode: only the team sees it').uncheck();
  await saved(page, save(page));
  await expect(page.getByText('Celebrating now')).toBeVisible();
  await visitor.goto('/');
  await expect(visitor.locator('html')).toHaveAttribute('data-new-year', 'celebration'); // the server sent the right first look
  await expect(visitor.getByRole('heading', { level: 1 })).toHaveText('Happy New Year 2027!');
  await expect(visitor.locator('.ny-friend')).toHaveCount(5);
  await visitor.close();
  await expect(page.locator('.new-year')).toHaveCount(0); // the admin portal itself has none of it
  const { violations } = await new AxeBuilder({ page }).exclude('iframe').analyze();
  expect(violations.map(v => `${v.id}: ${v.nodes.map(n => n.target).join(' ')}`)).toEqual([]);
  expect(bad).toEqual([]);
});

test('visitors see only the New Year page and the team the shop, until the owner opens it', async ({ page, browser }) => {
  const bad = strict(page);
  await signIn(page);
  const before = await (await page.request.get(`${API}/new-year`)).json();
  const put = change => page.request.put(`${API}/new-year`, { data: { ...before, ...change }, headers: { 'X-Requested-With': 'shop' } });
  const day = ahead => new Date(Date.now() + ahead * 864e5).toLocaleDateString('en-CA', { timeZone: 'Asia/Kolkata' });
  expect((await put({ target: `${day(2)}T00:00:00`, onlyCountdown: true })).ok()).toBe(true);
  const visitor = await browser.newPage();
  await visitor.goto('/#/books');
  await expect(visitor.locator('.ny-clock')).toHaveAttribute('aria-label', /1 day/);
  await expect(visitor.locator('#root a, #root button, footer')).toHaveCount(0);
  expect((await visitor.request.get('/api/v1/products')).status()).toBe(403);
  await shot(visitor, 'visitor-before-opening');
  await page.goto('/');
  await expect(page.getByText('Only your team sees the shop.')).toBeVisible();
  await expect(page.getByRole('link', { name: 'Explore gift shop' })).toBeVisible();
  await expect(page.locator('footer')).toBeVisible();
  await page.goto('/admin/#/new-year');
  await expect(page.getByText('Visitors see only the New Year page', { exact: true })).toBeVisible();
  const shop = page.frameLocator('iframe[title="Preview of the shop"]');
  await expect(shop.locator('.ny-clock')).toBeVisible(); // the preview shows what visitors see
  await expect(shop.locator('footer')).toHaveCount(0);
  expect((await put({ onlyCountdown: true })).ok()).toBe(true); // the New Year has come, and the shop stays closed
  await visitor.goto('/');
  await expect(visitor.getByRole('heading', { level: 1 })).toHaveText(before.heading);
  // A celebration of 2027 has the New Year film, and nothing else to press.
  await expect(visitor.locator('#root a, #root button:not(.ny-play, .ny-film *), footer')).toHaveCount(0);
  await page.reload();
  await page.getByLabel('Keep the shop closed: visitors see only this page').uncheck();
  await saved(page, save(page));
  await visitor.goto('/');
  await expect(visitor.getByRole('link', { name: 'Explore gift shop' })).toBeVisible();
  await visitor.close();
  expect(bad).toEqual([]);
});

test('the owner sets the shop up, adds a product and opens it', async ({ page }) => {
  const bad = strict(page);
  await signIn(page);
  await expect(page.getByText('The shop isn’t open for orders yet')).toBeVisible();
  await expect(page.getByRole('link', { name: 'Put a product on sale' })).toBeVisible();
  if (process.env.SHOTS) { await page.setViewportSize({ width: 390, height: 844 }); await shot(page, 'phone-first-day'); await page.setViewportSize({ width: 1280, height: 800 }); await shot(page, 'computer-first-day'); }

  await page.goto('/admin/#/store');
  await page.getByRole('button', { name: 'Open the shop' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Open the shop' }).click();
  await expect(page.getByRole('dialog')).toContainText('The shop can\'t open yet');
  await page.getByRole('dialog').getByRole('button', { name: 'Back' }).click();
  for (const [label, value] of [['Legal name of the business', 'Test Shop'], ['Address', '1 Test Street'], ['Town or city', 'Chennai'], ['PIN code', '600001'], ['Email for customers', 'hello@shop.test'], ['Phone for customers', '9876543210'], ['WhatsApp number for customers', '98765 43210'], ['Web address of the shop', 'http://localhost:4181']]) await page.getByLabel(label, { exact: true }).fill(value);
  await save(page).click();
  await said(page, 'Saved');

  await page.goto('/admin/#/delivery');
  await page.getByLabel('Delivery charge for one order (₹)').fill('50');
  await saved(page, save(page).first());
  await said(page, 'Saved');

  // Seven policy texts, typed one by one, would test nothing more: one goes through the page, the rest through the API.
  const store = (await (await page.request.get(`${API}/settings`)).json()).store;
  await page.request.put(`${API}/settings/content`, { headers: { 'X-Requested-With': 'shop' }, data: { policies: Object.fromEntries(POLICIES.slice(1).map(p => [p, 'A test text.'])), questions: [{ group: 'Books', ask: 'An old question?', answer: 'An old answer.' }], homeSections: store.homeSections, hiddenSections: [] } });
  await page.goto('/admin/#/content');
  await page.getByText('Terms and conditions (draft)').click();
  await page.getByRole('button', { name: 'Start from the draft' }).first().click();
  await page.getByRole('button', { name: /^Use our \d+ questions$/ }).click();
  await expect(page.getByText('An old question?')).toHaveCount(0);
  await saved(page, save(page));
  await said(page, 'Saved');

  await page.goto('/admin/#/products/new');
  await page.getByLabel('Name', { exact: true }).fill(PRODUCT);
  await choose(page.getByLabel('Category', { exact: true }), 'Books', 'boo');
  await page.getByLabel('One sentence, for the shelf').fill('A picnic to colour.');
  await page.getByLabel('Description', { exact: true }).fill('Dishu and Ruva have a picnic.\nThirty pages.');
  await page.getByLabel('What the buyer gets, one thing on each line').fill('One printed book');
  await page.getByLabel('Ages').fill('4-8');
  await page.getByLabel('Add pictures (JPG or PNG)').setInputFiles('public/pictures/icon.png');
  await expect(page.getByLabel('What it shows')).toBeVisible();
  await page.getByLabel('What it shows').fill('The cover');
  await page.getByLabel('Kind', { exact: true }).first().fill('Paperback A4');
  await page.getByLabel('Price, with tax (₹)').fill('120');
  await page.getByLabel('Weight when packed (grams)').fill('200');
  await page.getByRole('button', { name: 'Save as a draft' }).click();
  await expect(page.getByRole('heading', { name: PRODUCT })).toBeVisible();
  await page.getByRole('button', { name: 'Add another kind' }).click();
  await page.getByLabel('Kind', { exact: true }).last().fill('PDF to print');
  await page.getByLabel('This is a file to download').last().check();
  await page.getByLabel('Price, with tax (₹)').last().fill('60');
  await save(page).click();
  await expect(page.getByLabel('The PDF file to download')).toBeVisible();
  await page.getByRole('button', { name: 'Put on sale' }).click();
  await expect(page.getByRole('alert')).toContainText('file of the digital version');
  await page.getByLabel('The PDF file to download').setInputFiles({ name: 'book.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.4\n1 0 obj<<>>endobj\ntrailer<<>>\n%%EOF'.padEnd(200)) });
  await said(page, 'The file is saved');
  await page.getByRole('button', { name: 'Put on sale' }).click();
  await expect(page.getByRole('link', { name: 'See it in the shop' })).toBeVisible();
  await shot(page, 'admin-product');

  await page.goto('/admin/#/inventory');
  await page.getByRole('button', { name: 'Change' }).click();
  await page.getByLabel('How many are there').fill('3');
  await page.getByRole('dialog').getByRole('button', { name: 'Save' }).click();
  await said(page, 'Written down');
  await expect(page.locator('td[data-label="Free to sell"]')).toContainText('3');
  // Two more are made, and one of those numbers was wrong.
  for (const [what, label, number, total] of [['New pieces made', 'How many new ones', '2', '5'], ['Counted', 'How many you counted', '3', '3']]) {
    await page.getByRole('button', { name: 'Change' }).click();
    await choose(page.getByLabel('What happened?'), what);
    await page.getByLabel(label).fill(number);
    await page.getByRole('dialog').getByRole('button', { name: 'Save' }).click();
    await expect(page.locator('td[data-label="Free to sell"]')).toContainText(total);
  }

  // Suppliers stay away until the owner says that the shop buys from others.
  const suppliers = page.locator('.side').getByRole('link', { name: 'Suppliers' });
  await expect(page.locator('.side').getByRole('link', { name: 'Warehouses' })).toBeVisible();
  await expect(suppliers).toHaveCount(0);
  await page.goto('/admin/#/suppliers');
  await expect(page.getByRole('heading', { name: 'Suppliers are switched off' })).toBeVisible();
  await page.goto('/admin/#/reports');
  await page.getByLabel('Report').click();
  await expect(page.getByRole('option', { name: 'Refunds' })).toHaveCount(1);
  await expect(page.getByRole('option', { name: /supplier/ })).toHaveCount(0);
  await page.goto('/admin/#/store');
  await page.getByLabel('We also buy from suppliers').check();
  await saved(page, save(page));
  await page.goto('/admin/#/suppliers');
  await expect(page.getByRole('button', { name: 'New supplier' })).toBeVisible();
  await expect(suppliers).toBeVisible();

  // The master list of places: a new area gives its PIN code to every address.
  await page.goto('/admin/#/places');
  await page.getByRole('searchbox', { name: 'State' }).fill('tamil');
  await page.getByRole('link', { name: 'Tamil Nadu' }).click();
  await page.getByRole('searchbox', { name: 'Town or city' }).fill('chennai');
  await expect(page.locator('tbody tr')).toHaveCount(1);
  await page.getByRole('button', { name: 'Change' }).click();
  await page.getByRole('button', { name: 'Add an area' }).click();
  await page.getByLabel('Area', { exact: true }).fill('T Nagar');
  await page.getByLabel('PIN code').fill('600017');
  await page.getByRole('dialog').getByRole('button', { name: 'Save' }).click();
  await expect(page.locator('tbody')).toContainText('T Nagar 600017');
  await page.goto('/admin/#/warehouses');
  await page.getByRole('button', { name: 'Change' }).click();
  await choose(page.getByLabel('State'), 'Tamil Nadu', 'nadu');
  await choose(page.getByLabel('Town or city'), 'Chennai', 'chenn');
  await choose(page.getByLabel('PIN code'), 'T Nagar, 600017', 'nagar');
  await expect(page.getByLabel('PIN code')).toHaveValue('600017');
  await page.getByLabel('Town or city').fill('A village not listed'); // Any other name is fine too.
  await page.getByRole('dialog').getByRole('button', { name: 'Save' }).click();
  await expect(page.getByText('A village not listed, Tamil Nadu, 600017')).toBeVisible();
  await page.goto('/admin/#/places');
  await page.getByRole('searchbox', { name: 'State' }).fill('goa');
  await page.getByRole('row', { name: /^Goa/ }).getByRole('button', { name: 'Stop delivery' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Stop delivery' }).click();
  await expect(page.getByRole('row', { name: /^Goa/ })).toContainText('No delivery');

  await page.goto('/admin/#/coupons');
  await page.getByRole('button', { name: 'New coupon' }).click();
  await page.getByLabel('Code', { exact: true }).fill('PICNIC10');
  await page.getByLabel('How much').fill('10');
  await page.getByRole('dialog').getByRole('button', { name: 'Save' }).click();
  await expect(page.getByText('10% off')).toBeVisible();

  await page.goto('/admin/#/store');
  await page.getByRole('button', { name: 'Open the shop' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Open the shop' }).click();
  await expect(page.getByText('The shop is open')).toBeVisible();
  expect(bad).toEqual([]);
});

test('a customer registers, orders with a code, pays, follows the parcel, reviews and returns it', async ({ page, context, browser }) => {
  const bad = strict(page);
  await razorpay(context);
  await page.goto('/');
  await expect(page.locator('.preview')).toHaveCount(0);
  await expect(page.getByText('Brown teddy')).toHaveCount(0); // no sample beside real products

  await page.goto('/#/login');
  await page.getByRole('button', { name: 'Make an account' }).click();
  await page.getByLabel('Your name').fill('Asha Kumar');
  await page.getByLabel('Email').fill('asha@buyer.test');
  await page.getByLabel('Password', { exact: true }).fill('a long password');
  await page.getByRole('button', { name: 'Make my account' }).click();
  await expect(page.getByRole('heading', { name: 'Hello, Asha' })).toBeVisible();

  await page.goto('/#/books');
  await page.getByRole('button', { name: /Put on my wish list/ }).click();
  await page.getByRole('link', { name: PRODUCT }).click();
  await expect(page.getByRole('heading', { name: PRODUCT })).toBeVisible();
  await shot(page, 'shop-product');
  await expect(page.getByRole('link', { name: 'Write to us on WhatsApp' })).toHaveAttribute('href', `https://wa.me/919876543210?text=${encodeURIComponent(`Hello Dhi-Ruv’s Adventure! I have a question about ${PRODUCT}.`)}`);
  await page.locator('.product-page').getByRole('button', { name: /add/i }).first().click();
  await page.goto('/#/checkout');
  await page.getByLabel('Name', { exact: true }).fill('Asha Kumar');
  await page.getByLabel('Mobile number').fill('9876543210');
  await page.getByLabel('House and street').fill('12 Beach Road');
  await page.getByLabel('Town or city').fill('Chennai');
  await page.getByLabel('PIN code').fill('600004');
  await page.getByLabel('State').selectOption({ label: 'Tamil Nadu' });
  const total = page.locator('.sum-up .all b');
  await expect(total).toHaveText('₹170');
  await page.getByText('I have a discount code').click();
  await page.getByLabel('Discount code').fill('picnic10');
  await page.getByRole('button', { name: 'Use', exact: true }).click();
  await expect(total).toHaveText('₹158');
  await page.getByRole('button', { name: 'Pay ₹158' }).click();
  await expect(page.getByText('Please read and tick this.')).toBeVisible();
  await page.getByLabel(/I have read the/).check();
  await shot(page, 'shop-checkout');
  // The buyer closes the window, and pays from the page of the order.
  await page.evaluate(() => { window.closeIt = true; });
  await page.getByRole('button', { name: 'Pay ₹158' }).click();
  await expect(page.getByRole('heading', { name: 'Almost done' })).toBeVisible();
  await page.getByRole('button', { name: 'Pay ₹158' }).click();
  await expect(page.getByRole('heading', { name: 'Thank you! Your order is confirmed' })).toBeVisible();
  order = (await page.locator('.page-head b').textContent()).trim();
  const [file] = await Promise.all([page.waitForEvent('download'), page.getByRole('link', { name: /^Invoice/ }).click()]);
  expect(file.suggestedFilename()).toMatch(/\.pdf$/);
  await page.goto('/#/account/wishes');
  await expect(page.getByRole('link', { name: PRODUCT })).toBeVisible();

  // The team packs and sends it.
  const team = await (await browser.newContext({ baseURL: 'http://localhost:4181', viewport: { width: 1280, height: 800 } })).newPage();
  const badTeam = strict(team);
  await signIn(team);
  await team.goto('/admin/#/orders');
  // Five filters, and the other states behind "More".
  await expect(team.locator('.chips .chip')).toHaveText(['All', 'To pack', 'Packed', 'On the way', 'Returns']);
  await team.getByLabel('More').click();
  await team.getByRole('option', { name: 'Cancelled' }).click();
  await expect(team.getByRole('link', { name: order })).toHaveCount(0);
  await expect(team.locator('.chips .pill')).toHaveClass(/\bon\b/);
  await expect(team.locator('.chips .chip[aria-pressed=true]')).toHaveCount(0);
  await team.getByRole('button', { name: 'To pack' }).click();
  await expect(team.locator('.chips .pill')).not.toHaveClass(/\bon\b/);
  await team.getByRole('link', { name: order }).click();
  const next = team.getByRole('region', { name: 'Next step' });
  await expect(next.getByRole('heading', { name: 'Ready to pack' })).toBeVisible();
  await next.getByRole('button', { name: 'New parcel' }).click();
  for (const [label, value] of [['Length (cm)', '30'], ['Width (cm)', '22'], ['Height (cm)', '2'], ['Courier', 'India Post'], ['Tracking number', 'EN123456789IN']]) await team.getByLabel(label).fill(value);
  await team.getByRole('button', { name: 'Make the parcel' }).click();
  await expect(next.getByRole('heading', { name: 'Packed for India Post' })).toBeVisible();
  await next.getByRole('button', { name: 'It was sent' }).click();
  await expect(next.getByRole('heading', { name: 'On its way with India Post' })).toBeVisible();
  await expect(next).toContainText('Tracking number EN123456789IN, sent on');
  // The rare steps are one tap away.
  await expect(next.getByRole('button', { name: 'It couldn’t be delivered' })).toHaveCount(0);
  await next.getByRole('button', { name: 'Something else happened' }).click();
  await expect(next.getByRole('button', { name: 'It is coming back undelivered' })).toBeVisible();
  await next.getByRole('button', { name: 'It couldn’t be delivered' }).click();
  await expect(next.getByRole('heading', { name: 'India Post couldn’t deliver it' })).toBeVisible();
  await shot(team, 'admin-order');
  await page.goto('/#/account');
  await page.getByRole('link', { name: `Open order ${order}` }).click();
  await expect(page.getByText('EN123456789IN')).toBeVisible();
  await next.getByRole('button', { name: 'It was delivered' }).click();
  await expect(team.locator('.head .tag')).toHaveText('Delivered');
  await expect(next).toHaveCount(0);

  await page.reload();
  await page.getByText(`Write a review of ${PRODUCT}`).click();
  await page.getByRole('radio', { name: /Lovely/ }).check();
  await page.getByLabel('In your words (optional)').fill('We coloured all day.');
  await page.getByRole('button', { name: 'Send' }).click();
  await expect(page.getByText(/We look at your review/)).toBeVisible();
  await shot(page, 'shop-order');
  await team.goto('/admin/#/reviews');
  await team.getByRole('button', { name: 'Show it' }).click();
  await team.getByRole('dialog').getByRole('button', { name: 'Show it' }).click();
  await expect(team.getByRole('table').getByText('Shown')).toBeVisible();

  await page.getByRole('button', { name: 'Return something' }).click();
  await page.getByLabel('What is wrong?').fill('Two pages are torn.');
  await page.getByRole('button', { name: 'Ask for a return' }).click();
  await expect(page.getByText('Return: we look at it')).toBeVisible();
  await team.goto('/admin/#/orders');
  await team.getByRole('link', { name: order }).click();
  await next.getByRole('button', { name: 'Agree' }).click();
  await team.getByLabel(/What shall the buyer do now/).fill('Please send it back.');
  await team.getByRole('dialog').getByRole('button', { name: 'Agree' }).click();
  await next.getByRole('button', { name: 'The goods are back' }).click();
  await team.getByLabel(/damaged, of 1/).fill('1');
  await team.getByRole('button', { name: 'Book them in' }).click();
  await expect(team.locator('.head .tag')).toHaveText('Returned');
  await next.getByRole('button', { name: 'Send money back' }).click();
  await team.getByLabel('Why').fill('Torn pages');
  await team.getByRole('button', { name: 'Send it back' }).click();
  await expect(team.locator('.head .tag')).toHaveText('Refunded');
  await page.reload();
  await expect(page.getByText(/₹158 went back the way you paid/)).toBeVisible();
  await team.goto('/admin/#/inventory');
  await expect(team.locator('td[data-label="Free to sell"]')).toContainText('2');
  await expect(team.locator('td[data-label="Damaged"]')).toContainText('1');

  // Closing an account is on the customer's own page, and asks first.
  await team.goto('/admin/#/customers');
  await expect(team.getByRole('button', { name: 'Close the account' })).toHaveCount(0);
  await team.getByRole('link', { name: 'Asha Kumar' }).click();
  await team.getByRole('button', { name: 'Close the account' }).click();
  await team.getByRole('dialog').getByRole('button', { name: 'Close the account' }).click();
  await expect(team.locator('.head .tag')).toHaveText('Closed');
  await team.getByRole('button', { name: 'Open it again' }).click();
  await team.getByRole('dialog').getByRole('button', { name: 'Open it again' }).click();
  await expect(team.locator('.head .tag')).toHaveText('Open');
  await team.getByRole('link', { name: 'See the orders' }).click();
  await expect(team.getByRole('link', { name: order })).toBeVisible();
  expect(bad).toEqual([]);
  expect(badTeam).toEqual([]);
});

test('a guest buys the PDF on a phone and downloads it', async ({ browser }) => {
  const context = await browser.newContext({ baseURL: 'http://localhost:4181', viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });
  await razorpay(context);
  const page = await context.newPage();
  const bad = strict(page);
  await page.goto('/product/test-picnic-colouring-book');
  await expect(page.getByRole('heading', { name: PRODUCT })).toBeVisible();
  await expect(page.getByText('We coloured all day.')).toBeVisible();
  // The WhatsApp button is readable, and the note about the cart doesn't cover it.
  const chat = page.getByRole('link', { name: 'Write to us on WhatsApp' });
  await expect(chat).toBeInViewport();
  bad.push(...(await new AxeBuilder({ page }).include('.chat').analyze()).violations.map(v => `chat ${v.id}`));
  await page.getByRole('radio', { name: /PDF to print/ }).check();
  await page.locator('.product-page').getByRole('button', { name: /add/i }).first().click();
  await expect.poll(async () => { const [a, b] = [await chat.boundingBox(), await page.locator('.note').boundingBox()]; return a.y + a.height <= b.y; }).toBe(true);
  // The price and the button stand at the bottom of the screen, and both of these stay above them.
  const bar = await page.locator('.buy-bar').boundingBox();
  expect(bar.y + bar.height).toBeCloseTo(844, 0);
  await expect.poll(async () => { const note = await page.locator('.note').boundingBox(); return note.y + note.height; }).toBeLessThanOrEqual(bar.y); // it slides up
  await expect.poll(async () => { const [a, b] = [await chat.boundingBox(), await page.locator('.note').boundingBox()]; return a.y + a.height <= b.y; }).toBe(true);
  if (process.env.SHOTS) await page.screenshot({ path: `${process.env.SHOTS}/phone-chat-note.png` });
  await page.goto('/');
  await expect(chat).toBeVisible();
  if (process.env.SHOTS) { await page.waitForTimeout(900); await page.screenshot({ path: `${process.env.SHOTS}/phone-chat-home.png` }); await page.evaluate(() => window.scrollTo(0, document.body.scrollHeight)); await page.waitForTimeout(900); await page.screenshot({ path: `${process.env.SHOTS}/phone-chat-end.png` }); }
  await page.goto('/#/checkout');
  // What stops an order is said beside Pay too, because the list at the top is out of sight there.
  const no = 'Sorry, we don\'t deliver to this PIN code yet.';
  await page.route('**/checkout/quote', async r => { const was = await r.fetch(); await r.fulfill({ response: was, json: { ...await was.json(), problems: [no] } }); });
  await page.reload();
  await expect(page.locator('form .again').first()).toHaveText(no);
  await expect(page.getByRole('button', { name: 'Pay ₹60' })).toBeDisabled();
  await page.unroute('**/checkout/quote');
  await page.reload();
  // On a phone the order and its total come before the questions and Pay.
  await expect(page.locator('.sum-up .all')).toBeInViewport({ ratio: 1 });
  const top = async l => (await l.boundingBox()).y;
  expect(await top(page.locator('.sum-up'))).toBeLessThan(await top(page.getByLabel('Email')));
  await expect(page.locator('.checkout .again')).toHaveText('Total₹60');
  await page.getByLabel('Email').fill('guest@buyer.test');
  await page.getByLabel('Your name').fill('Ravi');
  await page.getByLabel('State').selectOption({ label: 'Kerala' });
  await page.getByLabel(/I have read the/).check();
  await shot(page, 'phone-checkout');
  await page.getByRole('button', { name: 'Pay ₹60' }).click();
  await expect(page.getByRole('heading', { name: 'Thank you! Your files are ready' })).toBeVisible();
  const [file] = await Promise.all([page.waitForEvent('download'), page.locator('.pay a[download]').click()]);
  expect(file.suggestedFilename()).toMatch(/\.pdf$/);
  await shot(page, 'phone-order');
  const number = (await page.locator('.page-head b').textContent()).trim();
  await page.goto('/#/track');
  await page.getByLabel('Order or request number').fill(number);
  await page.getByLabel('Phone number or email').fill('someone@else.test');
  await page.getByRole('button', { name: 'Look' }).click();
  await expect(page.getByRole('alert')).toBeVisible();
  await page.getByLabel('Phone number or email').fill('guest@buyer.test');
  await page.getByRole('button', { name: 'Look' }).click();
  await expect(page.getByRole('heading', { name: 'Thank you! Your files are ready' })).toBeVisible();
  // Without the link's own key, another browser gets the same answer as for a number that does not exist.
  expect((await (await browser.newContext({ baseURL: 'http://localhost:4181' })).request.get(`/api/v1/orders/${number}?t=`)).status()).toBe(400);
  expect(bad).toEqual([]);
});

for (const [size, view] of [['computer', { viewport: { width: 1280, height: 800 } }], ['phone', { viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true }]]) {
  test(`every admin page opens on a ${size}, fits the screen and can be used by everyone`, async ({ browser }) => {
    test.setTimeout(240_000);
    const page = await (await browser.newContext({ baseURL: 'http://localhost:4181', ...view })).newPage();
    const bad = strict(page);
    await signIn(page);
    const addresses = list => list.evaluateAll(links => links.map(a => a.getAttribute('href')));
    const menu = await addresses(page.locator('.side nav a'));
    await page.goto('/admin/#/setup');
    await expect(page.getByRole('heading', { level: 2 })).toHaveText(['Your shop', 'Connections and email', 'Team and sign-in', 'This device']);
    const pages = [...new Set([...menu, ...await addresses(page.locator('.jobs a[href^="#/"]'))])];
    expect(pages.length).toBeGreaterThan(28);
    const first = async list => (await (await page.request.get(`${API}/${list}`)).json()).items.at(-1).id;
    for (const address of [...pages, '#/setup', '#/me', `#/orders/${await first('orders')}`, `#/customers/${await first('customers')}`, `#/products/${await first('products')}`, '#/products/new', '#/places/33']) {
      await page.goto(`/admin/${address}`);
      await expect(page.locator('main h1')).toBeVisible();
      await expect(page.locator('main .loading')).toHaveCount(0);
      bad.push(...(await page.locator('main .error[role=alert]').allTextContents()).map(t => `${address}: ${t}`));
      if (await page.evaluate(() => document.documentElement.scrollWidth - innerWidth) > 1) bad.push(`${address} is too wide`);
      // The frame on the New Year's page holds the shop, a page of its own with its own check (new-year.spec.js).
      const { violations } = await new AxeBuilder({ page }).exclude('iframe').analyze();
      bad.push(...violations.map(v => `${address} ${v.id}: ${v.nodes[0].html}`));
      await shot(page, `${size}-${address.replace(/[#/]+|[\da-f-]{36}/g, (x, i) => (i > 2 && x === '/' ? '-' : '')) || 'home'}`);
    }
    // A form in its dialog.
    await page.goto('/admin/#/inventory');
    await page.getByRole('button', { name: 'Change' }).click();
    await expect(page.getByLabel('How many you counted')).toBeInViewport();
    bad.push(...(await new AxeBuilder({ page }).include('dialog').analyze()).violations.map(v => `dialog ${v.id}: ${v.nodes[0].html}`));
    await shot(page, `${size}-dialog`);
    // A dropdown in it: open, it is on the screen and readable for everyone.
    await page.getByLabel('What happened?').click();
    await expect(page.getByRole('option', { name: 'Damaged' })).toBeInViewport();
    bad.push(...(await new AxeBuilder({ page }).include('dialog').analyze()).violations.map(v => `dropdown ${v.id}: ${v.nodes[0].html}`));
    if (process.env.SHOTS) await page.screenshot({ path: `${process.env.SHOTS}/${size}-dropdown.png` });
    expect(bad).toEqual([]);
  });
}
