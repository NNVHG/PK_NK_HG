import { apiClient } from '@/services/api';

export interface PatientPhonePreview { patientId: number; patientName: string; currentPhone: string; newPhone: string; contactWillUpdate: boolean; reviewStamp: string }
const root = '/auth/patient-phone-change';
export function isPatientPhonePreview(value: unknown, newPhone: string, currentPhone?: string): value is PatientPhonePreview {
  if (!value || typeof value !== 'object') return false;
  const candidate = value as Record<string, unknown>;
  return typeof candidate.currentPhone === 'string' &&
    candidate.currentPhone.length === 10 &&
    typeof candidate.reviewStamp === 'string' &&
    candidate.reviewStamp.length === 64 &&
    candidate.newPhone === newPhone &&
    /^0[0-9]{9}$/.test(candidate.currentPhone) &&
    (!currentPhone || candidate.currentPhone === currentPhone) &&
    /^[A-F0-9]{64}$/.test(candidate.reviewStamp) &&
    typeof candidate.patientId === 'number' &&
    Number.isSafeInteger(candidate.patientId) &&
    candidate.patientId > 0 &&
    typeof candidate.patientName === 'string' &&
    !!candidate.patientName.trim() &&
    typeof candidate.contactWillUpdate === 'boolean';
}
export const patientPhoneChange = {
  async preview(newPhone: string) { return (await apiClient.post(root + '/preview', { newPhone })).data; },
  async change(newPhone: string, reviewStamp: string, currentPassword: string) {
    return (await apiClient.post(root + '/change', { newPhone, reviewStamp, confirmed: true, currentPassword })).data;
  }
};
