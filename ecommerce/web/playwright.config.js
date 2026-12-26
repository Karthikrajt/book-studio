import { defineConfig } from '@playwright/test';

const size = (width, height, touch) => ({ viewport: { width, height }, hasTouch: touch, isMobile: touch });

export default defineConfig({
  testDir: './tests',
  timeout: 45_000,
  workers: 2,
  reporter: 'list',
  use: {
    baseURL: 'http://localhost:4173',
    launchOptions: { args: ['--enable-unsafe-swiftshader'] },
  },
  projects: [
    { name: 'phone-360', use: size(360, 640, true) },
    { name: 'phone-390', use: size(390, 844, true) },
    { name: 'tablet-768', use: size(768, 1024, true) },
    { name: 'computer-1440', use: size(1440, 810, false) },
  ],
  webServer: { command: 'npm run preview', url: 'http://localhost:4173', reuseExistingServer: true },
});
