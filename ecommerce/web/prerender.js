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
const first = live => page
  .replace(empty, () => `<div id="root">${renderToString(createElement(App, { live }))}</div>`)
  .replace('<script type="module"', '<script type="module" fetchpriority="low"');
writeFileSync('dist/index.html', first(false));
// The server sends this one as soon as real products are on sale (ShopPages.cs), so that no visitor and no search engine sees a sample.
writeFileSync('dist/open.html', first(true).replace('<html lang="en">', '<html lang="en" data-shop="live">').replace(/<meta name="claude:search"[^>]*>\s*/, ''));
rmSync('.first-look', { recursive: true });
