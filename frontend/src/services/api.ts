import axios from 'axios';
import { resolveApiBaseUrl } from '@/utils/apiUrl';

let accessToken: string | null = null;
let unauthorizedHandler: (() => void) | null = null;

export function setAccessToken(token: string | null) {
  accessToken = token;
}

export function setUnauthorizedHandler(handler: (() => void) | null) {
  unauthorizedHandler = handler;
}

export const apiClient = axios.create({
  baseURL: resolveApiBaseUrl(import.meta.env.VITE_API_BASE_URL),
  headers: {
    'Content-Type': 'application/json'
  }
});

apiClient.interceptors.request.use((config) => {
  const url = String(config.url || '');
  if (accessToken && !config.headers.Authorization && !url.endsWith('/auth/login')) {
    config.headers.Authorization = `Bearer ${accessToken}`;
  }
  return config;
});

apiClient.interceptors.response.use(
  (response) => response,
  (error) => {
    const requestAuthorization = error.config?.headers?.Authorization;
    if (error.response?.status === 401 && accessToken && requestAuthorization === `Bearer ${accessToken}`) {
      setAccessToken(null);
      window.dispatchEvent(new Event('auth:expired'));
      unauthorizedHandler?.();
    }
    return Promise.reject(error);
  }
);

