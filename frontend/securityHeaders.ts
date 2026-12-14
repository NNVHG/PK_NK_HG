export const DEFAULT_DEPLOYED_API_ORIGIN = 'https://pk-nk-hg.onrender.com';

export const VNPAY_INSTALLMENT_SANDBOX_FORM_ACTIONS = [
  'https://sandbox.vnpayment.vn/isp-svc/payment/pay',
  'https://sandbox.vnpaytest.vn/isp-svc/payment/pay'
] as const;

export interface FrontendCspOptions {
  apiBaseUrl?: string | null;
  isDev?: boolean;
  forMeta?: boolean;
  includeDefaultDeployedOrigin?: boolean;
}

export function normalizeApiOrigin(rawUrl?: string | null): string | null {
  const trimmed = rawUrl?.trim();
  if (!trimmed) return null;

  try {
    const parsed = new URL(trimmed);
    if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') {
      return null;
    }
    return parsed.origin;
  } catch {
    return null;
  }
}

export function buildFrontendCsp(options: FrontendCspOptions = {}): string {
  const {
    apiBaseUrl,
    isDev = false,
    forMeta = false,
    includeDefaultDeployedOrigin = !isDev && !normalizeApiOrigin(apiBaseUrl)
  } = options;

  const connectSources = new Set<string>(["'self'"]);

  if (isDev) {
    connectSources.add('ws:');
    connectSources.add('wss:');
    connectSources.add('http://localhost:5000');
    connectSources.add('http://127.0.0.1:5000');
  }

  const normalizedOrigin = normalizeApiOrigin(apiBaseUrl);
  if (normalizedOrigin) {
    connectSources.add(normalizedOrigin);
  }

  if (includeDefaultDeployedOrigin) {
    connectSources.add(DEFAULT_DEPLOYED_API_ORIGIN);
  }

  const directives = [
    "default-src 'self'",
    "script-src 'self'",
    "style-src 'self' 'unsafe-inline'",
    "img-src 'self' data: blob: https://img.vietqr.io",
    "font-src 'self' data:",
    "media-src 'self' blob:",
    `connect-src ${Array.from(connectSources).join(' ')}`,
    "object-src 'none'",
    "base-uri 'self'",
    `form-action 'self' ${VNPAY_INSTALLMENT_SANDBOX_FORM_ACTIONS.join(' ')}`
  ];

  if (!forMeta) {
    directives.push("frame-ancestors 'none'");
  }

  return directives.join('; ');
}

export function buildFrontendSecurityHeaders(
  options: Omit<FrontendCspOptions, 'forMeta'> = {}
): Record<string, string> {
  return {
    'Content-Security-Policy': buildFrontendCsp({ ...options, forMeta: false }),
    'X-Content-Type-Options': 'nosniff',
    'X-Frame-Options': 'DENY',
    'Referrer-Policy': 'strict-origin-when-cross-origin',
    'Permissions-Policy': 'camera=(self), microphone=(), geolocation=()'
  };
}
