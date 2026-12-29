/** Scrolls to a button on a shelf and presses it once it rests. A shelf rises 34 px as it comes into view, a moment after the
 *  scroll itself, so a click at the place the button had right after the scroll can miss it. */
export async function press(button) {
  await button.scrollIntoViewIfNeeded();
  let last;
  for (let still = 0, i = 0; still < 3 && i < 100; i++) {
    const box = await button.boundingBox();
    const now = box && `${box.x} ${box.y}`;
    still = now && now === last ? still + 1 : 0;
    last = now;
    await new Promise(done => setTimeout(done, 25));
  }
  await button.click();
}

/** Opens a page and gives the size of everything its first screen loads, as sent (specs/038-gift-shop: under 1 MB).
 *  Pictures that only wait further down (loading="lazy") don't count, however early the browser fetches them. */
export async function weigh(page, path) {
  const loads = [];
  const note = r => loads.push(r.finished().then(async problem => ({ url: r.url(), problem, size: problem ? 0 : (await r.request().sizes()).responseBodySize })));
  page.on('response', note);
  await page.goto(path, { waitUntil: 'networkidle' });
  page.off('response', note);
  const all = await Promise.all(loads);
  const failed = all.filter(l => l.problem).map(l => l.url);
  if (failed.length) throw new Error(`These did not load: ${failed.join(', ')}`);
  const later = await page.evaluate(() => {
    const pictures = [...document.images];
    const now = new Set(pictures.filter(i => i.loading !== 'lazy').map(i => i.currentSrc));
    return pictures.filter(i => i.loading === 'lazy' && !now.has(i.currentSrc)).map(i => i.currentSrc);
  });
  return all.filter(l => !later.includes(l.url)).reduce((sum, l) => sum + l.size, 0);
}
