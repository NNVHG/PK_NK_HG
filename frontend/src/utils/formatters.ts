export const VIETNAM_TIME_ZONE = 'Asia/Ho_Chi_Minh';

const vndCurrencyFormatter = new Intl.NumberFormat('vi-VN', {
  style: 'currency',
  currency: 'VND'
});

const viNumberFormatter = new Intl.NumberFormat('vi-VN');
const viDateFormatter = new Intl.DateTimeFormat('vi-VN');

const vietnamDateTimeShortFormatter = new Intl.DateTimeFormat('vi-VN', {
  timeZone: VIETNAM_TIME_ZONE,
  dateStyle: 'short',
  timeStyle: 'short'
});

const vietnamDateTimeMediumFormatter = new Intl.DateTimeFormat('vi-VN', {
  timeZone: VIETNAM_TIME_ZONE,
  dateStyle: 'short',
  timeStyle: 'medium'
});

export function formatVnd(value: number): string {
  return vndCurrencyFormatter.format(value);
}

export function formatVndText(value: number | null, fallback = '—'): string {
  return value === null ? fallback : `${viNumberFormatter.format(value)} VND`;
}

export function formatVndRounded(value: number): string {
  return `${viNumberFormatter.format(Math.round(value || 0))} ₫`;
}

export function formatVndBigInt(
  value: string,
  fallback = '—',
  options?: { strictUnsigned18?: boolean }
): string {
  if (options?.strictUnsigned18 && !/^(0|[1-9][0-9]{0,17})$/.test(value)) {
    return fallback;
  }
  try {
    return `${viNumberFormatter.format(BigInt(value))} ₫`;
  } catch {
    return fallback;
  }
}

export function formatVietnamDateTime(
  value: string | null | undefined,
  fallback = '—'
): string {
  if (!value) return fallback;
  const parsed = new Date(value);
  if (!Number.isFinite(parsed.getTime())) return fallback;
  return parsed.toLocaleString('vi-VN', { timeZone: VIETNAM_TIME_ZONE });
}

export function formatVietnamDateTimeShort(
  value: string | null | undefined,
  fallback = '—'
): string {
  if (!value) return fallback;
  const parsed = new Date(value);
  if (!Number.isFinite(parsed.getTime())) return fallback;
  return vietnamDateTimeShortFormatter.format(parsed);
}

export function formatVietnamDateTimeMedium(
  value: string | null | undefined,
  fallback = '—'
): string {
  if (!value) return fallback;
  const parsed = new Date(value);
  if (!Number.isFinite(parsed.getTime())) return fallback;
  return vietnamDateTimeMediumFormatter.format(parsed);
}

export function formatIsoDateDdMmYyyy(
  value: string | null | undefined,
  fallback = '—',
  options?: { preserveUnparsed?: boolean; strictDateOnly?: boolean }
): string {
  if (!value) return fallback;
  if (options?.strictDateOnly) {
    return /^\d{4}-\d{2}-\d{2}$/.test(value)
      ? `${value.slice(8, 10)}/${value.slice(5, 7)}/${value.slice(0, 4)}`
      : fallback;
  }
  const parts = value.slice(0, 10).split('-');
  if (parts.length === 3 && parts[0] && parts[1] && parts[2]) {
    return `${parts[2]}/${parts[1]}/${parts[0]}`;
  }
  return options?.preserveUnparsed ? value : fallback;
}

export function formatViDateFromIso(
  value: string | null | undefined,
  fallback = '',
  options?: { preserveInvalid?: boolean }
): string {
  if (!value) return fallback;
  const parsed = new Date(`${value.slice(0, 10)}T00:00:00`);
  if (Number.isNaN(parsed.getTime())) {
    return options?.preserveInvalid ? value : fallback;
  }
  return viDateFormatter.format(parsed);
}
