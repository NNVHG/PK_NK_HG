import { apiClient } from './api';
export interface CounterPhoneSuggestion { requestId: string; appointmentId: number; newPhone: string; createdAtUtc: string }
export function isCounterPhoneSuggestion(value: unknown): value is CounterPhoneSuggestion {
  if (!value || typeof value !== 'object') return false;
  const candidate = value as Record<string, unknown>;
  return typeof candidate.requestId === 'string' &&
    /^[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}$/i.test(candidate.requestId) &&
    typeof candidate.appointmentId === 'number' &&
    Number.isInteger(candidate.appointmentId) &&
    candidate.appointmentId > 0 &&
    typeof candidate.newPhone === 'string' &&
    candidate.newPhone.length === 10 &&
    /^0[0-9]{9}$/.test(candidate.newPhone) &&
    typeof candidate.createdAtUtc === 'string' &&
    Number.isFinite(Date.parse(candidate.createdAtUtc));
}
export const counterPatientPhone = {
  async create(appointmentId: number, newPhone: string) {
    return (await apiClient.post(`/appointments/${appointmentId}/patient-phone-change`, { newPhone, confirmedAtCounter: true })).data;
  },
  async own() { return (await apiClient.get('/auth/patient-phone-change/counter-request')).data; }
};
