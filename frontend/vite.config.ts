import { defineConfig, loadEnv, type Plugin } from 'vite';
import vue from '@vitejs/plugin-vue';
import { fileURLToPath, URL } from 'node:url';
import { buildFrontendCsp, buildFrontendSecurityHeaders } from './securityHeaders';

const devProxy = {
  '/api': {
    target: 'http://localhost:5000',
    changeOrigin: true,
    secure: false
  }
};

function securityHeadersMetaPlugin(cspContent: string): Plugin {
  return {
    name: 'security-headers-meta',
    apply: 'build',
    transformIndexHtml(html) {
      return {
        html,
        tags: [
          {
            tag: 'meta',
            attrs: {
              'http-equiv': 'Content-Security-Policy',
              content: cspContent
            },
            injectTo: 'head-prepend'
          }
        ]
      };
    }
  };
}

// https://vitejs.dev/config/
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '');
  const isDev = mode === 'development';
  const apiBaseUrl = env.VITE_API_BASE_URL;

  return {
    plugins: [
      vue(),
      securityHeadersMetaPlugin(
        buildFrontendCsp({
          apiBaseUrl,
          isDev: false,
          forMeta: true
        })
      )
    ],
    optimizeDeps: {
      include: ['three', 'three/examples/jsm/controls/OrbitControls.js']
    },
    build: {
      rollupOptions: {
        output: {
          manualChunks(id) {
            if (id.includes('node_modules/three/') || id.includes('node_modules\\three\\')) {
              return 'three-vendor';
            }
          }
        }
      }
    },
    resolve: {
      alias: {
        '@': fileURLToPath(new URL('./src', import.meta.url))
      }
    },
    server: {
      port: 5173,
      proxy: devProxy,
      headers: buildFrontendSecurityHeaders({
        apiBaseUrl,
        isDev
      })
    },
    preview: {
      proxy: devProxy,
      headers: buildFrontendSecurityHeaders({
        apiBaseUrl,
        isDev: false
      })
    }
  };
});
