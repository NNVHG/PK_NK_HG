import { defineConfig } from 'vite';
import vue from '@vitejs/plugin-vue';
import { fileURLToPath, URL } from 'node:url';

const devProxy = {
  '/api': {
    target: 'http://localhost:5000',
    changeOrigin: true,
    secure: false
  }
};

// https://vitejs.dev/config/
export default defineConfig({
  plugins: [vue()],
  optimizeDeps: {
    include: ['three', 'three/examples/jsm/controls/OrbitControls.js']
  },
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url))
    }
  },
  server: {
    port: 5173,
    proxy: devProxy
  },
  preview: {
    proxy: devProxy
  }
});
