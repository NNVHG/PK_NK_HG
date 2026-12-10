export function resolveApiBaseUrl(rawBaseUrl?: string, suffix = '/api'): string {
  const normalizedSuffix = suffix.startsWith('/') ? suffix : `/${suffix}`;
  const trimmed = rawBaseUrl?.trim().replace(/\/+$/, '') ?? '';
  if (!trimmed) return normalizedSuffix;
  if (trimmed.endsWith(normalizedSuffix)) return trimmed;
  if (normalizedSuffix.startsWith('/api/') && trimmed.endsWith('/api')) {
    return `${trimmed}${normalizedSuffix.slice('/api'.length)}`;
  }
  return `${trimmed}${normalizedSuffix}`;
}
