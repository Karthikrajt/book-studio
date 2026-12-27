import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// base './' keeps every address relative, so the page works from any folder or preview link.
// Two pages: the shop, and the team's admin portal, which shoppers never download.
export default defineConfig(({ isSsrBuild }) => ({
  base: './', plugins: [react()], build: { rollupOptions: isSsrBuild ? {} : { input: ['index.html', 'admin/index.html'] } },
}));
