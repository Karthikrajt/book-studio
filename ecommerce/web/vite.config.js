import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// base './' keeps every address relative, so the page works from any folder or preview link.
export default defineConfig({ base: './', plugins: [react()] });
