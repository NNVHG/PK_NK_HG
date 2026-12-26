import { createApp } from 'vue';
import { createPinia } from 'pinia';
import App from './App.vue';
import router from './router';
import { setUnauthorizedHandler } from './services/api';
import { installVietnameseFormValidation } from './utils/formValidation';
import './assets/modern-dental-theme.css';

const app = createApp(App);
const pinia = createPinia();

let redirectingToLogin = false;

function redirectToLoginOnExpiry() {
  if (redirectingToLogin) return;
  const currentRoute = router.currentRoute.value;
  if (currentRoute.path === '/login' || currentRoute.meta?.requiresAuth === false) return;
  redirectingToLogin = true;
  const query: Record<string, string> = { sessionExpired: '1' };
  if (currentRoute.fullPath && currentRoute.fullPath !== '/login') {
    query.redirect = currentRoute.fullPath;
  }
  void router.push({ name: 'login', query }).finally(() => {
    redirectingToLogin = false;
  });
}

const PUBLIC_DISPLAY_PATHS = new Set(['/queue/display', '/queue/public-monitor']);

function syncRouteOnSessionSwitch(event: Event) {
  const detail = (event as CustomEvent<{ userChanged?: boolean; roleCode?: string }>).detail;
  const currentRoute = router.currentRoute.value;
  if (PUBLIC_DISPLAY_PATHS.has(currentRoute.path) || currentRoute.query?.tv === '1') return;
  const targetPath = detail?.roleCode === 'PATIENT' ? '/patient/dashboard' : '/management/dashboard';
  if (currentRoute.meta?.guestOnly || detail?.userChanged) {
    void router.replace(targetPath);
  }
}

setUnauthorizedHandler(redirectToLoginOnExpiry);
window.addEventListener('auth:expired', redirectToLoginOnExpiry);
window.addEventListener('auth:session-switched', syncRouteOnSessionSwitch);
router.afterEach(installVietnameseFormValidation(document));

app.use(pinia);
app.use(router);

if (typeof router.isReady === 'function') {
  void router.isReady().finally(() => {
    app.mount('#app');
  });
} else {
  app.mount('#app');
}
