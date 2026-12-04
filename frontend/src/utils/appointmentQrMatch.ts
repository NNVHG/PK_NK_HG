import type { AppointmentResponse } from '@/services/appointments';
import type { ScannedIdentity } from '@/services/qrPatientIntake';

export interface ExistingPatientSnapshot {
  patientId: number;
  fullName: string;
  dateOfBirth: string;
  phone: string;
}

export type PrioritizedQrMatchResult =
  | {
      kind: 'linked-appointment';
      appointment: AppointmentResponse;
      existingPatient: ExistingPatientSnapshot;
      exactMatch: true;
    }
  | {
      kind: 'existing-patient-unlinked-appointment';
      appointment: AppointmentResponse;
      existingPatient: ExistingPatientSnapshot;
      exactMatch: boolean;
    }
  | {
      kind: 'phone-mismatch-unlinked';
      appointments: AppointmentResponse[];
      existingPatient: ExistingPatientSnapshot;
    }
  | {
      kind: 'existing-patient-walkin';
      existingPatient: ExistingPatientSnapshot;
    }
  | {
      kind: 'guest-appointment';
      appointment: AppointmentResponse;
      exactMatch: boolean;
    }
  | {
      kind: 'ambiguous-appointments';
      appointments: AppointmentResponse[];
    }
  | {
      kind: 'no-appointment';
    };

/** Chuẩn hóa chuỗi tiếng Việt bỏ dấu để tìm kiếm/đối chiếu không phân biệt hoa thường hay dấu. */
export function normalizeVietnameseSearch(value?: string | null): string {
  return String(value ?? '')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/[đĐ]/g, 'd')
    .toLowerCase()
    .trim()
    .replace(/\s+/g, ' ');
}

/** Chuẩn hóa chuỗi tiếng Việt giữ dấu để so khớp chính xác tên đầy đủ. */
export function normalizeVietnameseExact(value?: string | null): string {
  return String(value ?? '').trim().replace(/\s+/g, ' ').toLocaleLowerCase('vi');
}

/** Che CCCD chỉ hiển thị 3 số đầu và 3 số cuối trên giao diện. */
export function maskCitizenId(citizenId?: string | null): string {
  const trimmed = String(citizenId ?? '').trim();
  if (/^[0-9]{12}$/.test(trimmed)) {
    return `${trimmed.slice(0, 3)}******${trimmed.slice(-3)}`;
  }
  return '***';
}

/** Kiểm tra lịch hẹn có khớp từ khóa tìm kiếm (tên không dấu, SĐT, mã BN hoặc mã lịch). */
export function matchesDeskSearch(item: AppointmentResponse, keyword: string): boolean {
  const normalizedQuery = normalizeVietnameseSearch(keyword);
  if (!normalizedQuery) return true;
  const rawQuery = keyword.trim().toLowerCase();
  const candidates = [
    item.patientName,
    item.patientPhone,
    item.patientCode,
    `#${item.appointmentId}`,
    String(item.appointmentId)
  ];
  return candidates.some((field) => {
    if (!field) return false;
    const rawField = String(field).toLowerCase();
    if (rawField.includes(rawQuery)) return true;
    return normalizeVietnameseSearch(String(field)).includes(normalizedQuery);
  });
}

function sortBySlotAndId(items: AppointmentResponse[]): AppointmentResponse[] {
  return [...items].sort((a, b) => {
    const slotCmp = (a.slotTime ?? '').localeCompare(b.slotTime ?? '');
    return slotCmp !== 0 ? slotCmp : a.appointmentId - b.appointmentId;
  });
}

/** Đối chiếu CCCD quét được với danh sách lịch hẹn đang chờ hôm nay theo thứ tự ưu tiên. */
export function findPrioritizedQrMatch(
  identity: ScannedIdentity,
  existingPatient: ExistingPatientSnapshot | null,
  todayScheduled: AppointmentResponse[]
): PrioritizedQrMatchResult {
  const scheduled = sortBySlotAndId(todayScheduled.filter((a) => a.status === 'Scheduled'));

  if (existingPatient) {
    const linked = scheduled.filter((a) => a.patientId === existingPatient.patientId);
    if (linked.length > 0) {
      return {
        kind: 'linked-appointment',
        appointment: linked[0],
        existingPatient,
        exactMatch: true
      };
    }

    const patientDob = existingPatient.dateOfBirth.slice(0, 10);
    const patientExactName = normalizeVietnameseExact(existingPatient.fullName);
    const patientSearchName = normalizeVietnameseSearch(existingPatient.fullName);
    const patientPhone = existingPatient.phone.trim();

    const unlinkedOnline = scheduled.filter((a) => a.patientId === 0 && a.source === 'Online');
    const exactUnlinked = unlinkedOnline.filter(
      (a) =>
        normalizeVietnameseExact(a.patientName) === patientExactName &&
        a.patientDateOfBirth?.slice(0, 10) === patientDob &&
        a.patientPhone?.trim() === patientPhone
    );
    if (exactUnlinked.length === 1) {
      return {
        kind: 'existing-patient-unlinked-appointment',
        appointment: exactUnlinked[0],
        existingPatient,
        exactMatch: true
      };
    }

    if (exactUnlinked.length > 1) return { kind: 'ambiguous-appointments', appointments: exactUnlinked };

    const nameDobUnlinked = unlinkedOnline.filter(
      (a) =>
        a.patientDateOfBirth?.slice(0, 10) === patientDob &&
        (normalizeVietnameseExact(a.patientName) === patientExactName ||
          normalizeVietnameseSearch(a.patientName) === patientSearchName)
    );
    if (nameDobUnlinked.length > 0) {
      return {
        kind: 'phone-mismatch-unlinked',
        appointments: nameDobUnlinked,
        existingPatient
      };
    }

    return {
      kind: 'existing-patient-walkin',
      existingPatient
    };
  }

  const identityDob = identity.dateOfBirth.slice(0, 10);
  const identityExactName = normalizeVietnameseExact(identity.fullName);
  const identitySearchName = normalizeVietnameseSearch(identity.fullName);
  const unlinkedAll = scheduled.filter((a) => a.patientId === 0);

  const exactMatches = unlinkedAll.filter(
    (a) =>
      normalizeVietnameseExact(a.patientName) === identityExactName &&
      a.patientDateOfBirth?.slice(0, 10) === identityDob
  );
  if (exactMatches.length === 1) {
    return {
      kind: 'guest-appointment',
      appointment: exactMatches[0],
      exactMatch: true
    };
  }
  if (exactMatches.length > 1) {
    return {
      kind: 'ambiguous-appointments',
      appointments: exactMatches
    };
  }

  const softMatches = unlinkedAll.filter(
    (a) =>
      normalizeVietnameseSearch(a.patientName) === identitySearchName &&
      a.patientDateOfBirth?.slice(0, 10) === identityDob
  );
  if (softMatches.length === 1) {
    return {
      kind: 'guest-appointment',
      appointment: softMatches[0],
      exactMatch: false
    };
  }
  if (softMatches.length > 1) {
    return {
      kind: 'ambiguous-appointments',
      appointments: softMatches
    };
  }

  return { kind: 'no-appointment' };
}
