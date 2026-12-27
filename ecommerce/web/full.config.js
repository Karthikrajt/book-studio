import { defineConfig } from '@playwright/test';

// The whole shop in a browser: real pages, server, database and worker. Only Razorpay is a stand-in (full/stand.mjs).
export default defineConfig({
  testDir: './full',
  timeout: 90_000,
  workers: 1,
  reporter: 'list',
  use: { baseURL: 'http://localhost:4181', viewport: { width: 1280, height: 800 }, actionTimeout: 10_000 },
  webServer: { command: 'node full/stand.mjs', url: 'http://localhost:4182', timeout: 180_000, reuseExistingServer: true, gracefulShutdown: { signal: 'SIGTERM', timeout: 5000 } },
});
