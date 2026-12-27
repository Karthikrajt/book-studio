import { defineConfig } from '@playwright/test';

const size = (width, height, touch) => ({ viewport: { width, height }, hasTouch: touch, isMobile: touch });

export default defineConfig({
  testDir: './tests',
  timeout: 45_000,
  workers: 2,
  reporter: 'list',
  use: {
    baseURL: 'http://localhost:4173',
  },
  projects: [
    { name: 'phone-360', use: size(360, 640, true) },
    { name: 'phone-375', use: size(375, 667, true) },
    { name: 'phone-390', use: size(390, 844, true) },
    { name: 'phone-430', use: size(430, 932, true) },
    { name: 'tablet-768', use: size(768, 1024, true) },
    { name: 'computer-1024', use: size(1024, 768, false) },
    { name: 'computer-1280', use: size(1280, 800, false) },
    { name: 'computer-1440', use: size(1440, 810, false) },
  ],
  webServer: { command: 'npm run preview', url: 'http://localhost:4173', reuseExistingServer: true },
});
