// Runs after "vite build". It writes the page's first look into index.html, so the shop front shows before the script has arrived.
import { readFileSync, rmSync, writeFileSync } from 'node:fs';
import { createElement } from 'react';
import { renderToString } from 'react-dom/server';
import { build } from 'vite';

await build({ logLevel: 'warn', build: { ssr: 'src/App.jsx', outDir: '.first-look', copyPublicDir: false } });
const { default: App } = await import('./.first-look/App.js');
const page = readFileSync('dist/index.html', 'utf8');
const empty = '<div id="root"></div>';
if (!page.includes(empty)) throw new Error('No empty root in dist/index.html');
// The picture of the shop front goes before the script on a slow connection.
const first = (live, newYear, soon) => page
  .replace(empty, () => `<div id="root">${renderToString(createElement(App, { live, newYear, soon }))}</div>`)
  .replace('<script type="module"', '<script type="module" fetchpriority="low"');
const open = html => html.replace('<html lang="en">', '<html lang="en" data-shop="live">').replace(/<meta name="claude:search"[^>]*>\s*/, '');
writeFileSync('dist/index.html', first(false));
// The server sends this one as soon as real products are on sale (ShopPages.cs), so that no visitor and no search engine sees a sample.
writeFileSync('dist/open.html', open(first(true)));
// The same two around New Year: the storybook under the night sky stands where the blue doors are, and its picture is fetched first.
for (const phase of ['countdown', 'celebration']) {
  const festive = (live, soon) => first(live, phase, soon)
    .replace(/<link rel="preload" as="image"[^>]*scene-[^>]*>\s*/g, '')
    .replace('<link rel="icon"', '<link rel="preload" as="image" href="./pictures/ny-land.webp" type="image/webp" fetchpriority="high" />\n    <link rel="icon"');
  writeFileSync(`dist/index-${phase}.html`, festive(false).replace('<html lang="en"', `<html lang="en" data-new-year="${phase}"`));
  writeFileSync(`dist/open-${phase}.html`, open(festive(true)).replace('<html lang="en"', `<html lang="en" data-new-year="${phase}"`));
  // While the shop is closed, visitors get these: the countdown, then the wish, and nothing else.
  writeFileSync(phase === 'countdown' ? 'dist/soon.html' : 'dist/soon-celebration.html', festive(false, true).replace('<html lang="en"', `<html lang="en" data-shop="soon" data-new-year="${phase}"`));
}
rmSync('.first-look', { recursive: true });
