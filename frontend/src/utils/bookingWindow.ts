export const AFTER_HOURS_BOOKING_NOTICE =
  'Nha khoa đã hết giờ làm việc hôm nay, hãy đặt lịch cho ngày mai để hàm răng chắc khỏe.';
export const BOOKING_DATE_LIMIT_NOTICE = 'Chỉ có thể đặt hoặc đổi lịch trước tối đa 1 tháng.';

export interface VietnamNow {
  date: string;
  time: string;
}

export interface BookingDateWindow {
  today: string;
  minDate: string;
  maxDate: string;
  defaultDate: string;
  isAfterHours: boolean;
}

const ISO_DATE_RE = /^\d{4}-\d{2}-\d{2}$/;

/** Returns current date (YYYY-MM-DD) and time (HH:mm) in Asia/Ho_Chi_Minh. */
export function getVietnamNow(now: Date = new Date()): VietnamNow {
  const date = new Intl.DateTimeFormat('en-CA', {
    timeZone: 'Asia/Ho_Chi_Minh',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit'
  }).format(now);
  const time = new Intl.DateTimeFormat('en-GB', {
    timeZone: 'Asia/Ho_Chi_Minh',
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23'
  }).format(now);
  return { date, time };
}

/** Adds calendar days to a validated YYYY-MM-DD date string using UTC arithmetic. */
export function addIsoDays(iso: string, offset: number): string {
  if (!ISO_DATE_RE.test(iso)) return iso;
  const [year, month, day] = iso.split('-').map(Number);
  const utc = new Date(Date.UTC(year, month - 1, day + offset));
  if (Number.isNaN(utc.getTime())) return iso;
  const y = utc.getUTCFullYear();
  const m = String(utc.getUTCMonth() + 1).padStart(2, '0');
  const d = String(utc.getUTCDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function hasRemainingSlotsToday(slots: readonly string[], nowTime: string): boolean {
  return slots.some(slot => slot > nowTime);
}

/** Returns the same day next month, or the last day if that month is shorter. */
export function latestBookingDate(today: string): string {
  if (!ISO_DATE_RE.test(today)) return '';
  const nextMonth = new Date(`${today}T00:00:00Z`);
  if (Number.isNaN(nextMonth.getTime())) return '';
  const day = nextMonth.getUTCDate();
  nextMonth.setUTCMonth(nextMonth.getUTCMonth() + 2, 0);
  nextMonth.setUTCDate(Math.min(day, nextMonth.getUTCDate()));
  return nextMonth.toISOString().slice(0, 10);
}

/**
 * Returns true when referenceToday equals current Vietnam date and every bookable slot has started/passed.
 * Checking referenceToday === now.date preserves unit tests that supply future mock dates (e.g. 2099-01-01).
 */
function isBookingDayClosed(
  referenceToday: string,
  slots: readonly string[],
  now: VietnamNow = getVietnamNow()
): boolean {
  return (
    Boolean(referenceToday) &&
    ISO_DATE_RE.test(referenceToday) &&
    referenceToday === now.date &&
    slots.length > 0 &&
    !hasRemainingSlotsToday(slots, now.time)
  );
}

export function resolveBookingDateWindow(
  referenceToday: string,
  slots: readonly string[],
  now: VietnamNow = getVietnamNow()
): BookingDateWindow {
  const closed = isBookingDayClosed(referenceToday, slots, now);
  const maxDate = latestBookingDate(referenceToday);
  if (closed) {
    const tomorrow = addIsoDays(referenceToday, 1);
    return {
      today: referenceToday,
      minDate: tomorrow,
      maxDate,
      defaultDate: tomorrow,
      isAfterHours: true
    };
  }
  return {
    today: referenceToday,
    minDate: referenceToday,
    maxDate,
    defaultDate: referenceToday,
    isAfterHours: false
  };
}

export function isValidIsoDay(value: string): boolean {
  if (!ISO_DATE_RE.test(value)) return false;
  const parsed = new Date(`${value}T00:00:00Z`);
  return Number.isFinite(parsed.getTime()) && parsed.toISOString().slice(0, 10) === value;
}

export function validateAppointmentDateChoice(
  appointmentDate: string,
  window: Pick<BookingDateWindow, 'minDate' | 'maxDate' | 'isAfterHours'>
): string | null {
  if (!appointmentDate) return 'Vui lòng chọn ngày khám.';
  if (!isValidIsoDay(appointmentDate)) return 'Ngày khám không hợp lệ.';
  if (window.minDate && appointmentDate < window.minDate) {
    return window.isAfterHours
      ? AFTER_HOURS_BOOKING_NOTICE
      : 'Ngày khám không được ở trong quá khứ hoặc đã hết giờ nhận lịch hôm nay.';
  }
  if (window.maxDate && appointmentDate > window.maxDate) {
    return BOOKING_DATE_LIMIT_NOTICE;
  }
  return null;
}

export function validateAppointmentSlotChoice(slot: string): string | null {
  if (!slot) return 'Vui lòng chọn buổi khám (Buổi sáng hoặc Buổi chiều).';
  if (!/^(?:[01]\d|2[0-3]):[0-5]\d$/.test(slot)) {
    return 'Khung giờ khám không hợp lệ. Vui lòng chọn lại Buổi sáng hoặc Buổi chiều.';
  }
  return null;
}
