import { apiClient } from '@/services/api';

export interface StaffAccount {
  userId: number;
  phone: string;
  academicTitle?: string | null;
  fullName: string;
  email: string | null;
  dateOfBirth: string | null;
  gender: string | null;
  roleCode: string;
  roleName: string;
  isActive: boolean;
  requiresPhoneActivation?: boolean;
}

export interface StaffQuery {
  page: number;
  pageSize: number;
  search?: string;
  roleCode?: string;
  isActive?: boolean;
}

export interface StaffPage {
  items: StaffAccount[];
  totalCount: number;
  totalPages: number;
}

export interface StaffSavePayload {
  academicTitle: string | null;
  fullName: string;
  phone: string;
  email: string | null;
  dateOfBirth: string | null;
  gender: string | null;
  roleCode: string;
}

export type StaffStatusAction = 'lock' | 'unlock';

export interface StaffPhoneChangeRequestPayload {
  newPhone: string;
  confirmed: true;
}

export interface StaffPhoneChangeChallengeResponse {
  challengeId?: string;
  expiresAtUtc?: string;
}

export const staffService = {
  async list(params: StaffQuery): Promise<StaffPage> {
    const response = await apiClient.get<StaffPage>('/staff', { params });
    return response.data;
  },

  async create(payload: StaffSavePayload): Promise<unknown> {
    const response = await apiClient.post('/staff', payload);
    return response.data;
  },

  async update(staffId: number, payload: StaffSavePayload): Promise<unknown> {
    const response = await apiClient.put(`/staff/${staffId}`, payload);
    return response.data;
  },

  async updateStatus(staffId: number, action: StaffStatusAction): Promise<unknown> {
    const response = await apiClient.post(`/staff/${staffId}/${action}`);
    return response.data;
  },

  async requestPhoneChange(userId: number, payload: StaffPhoneChangeRequestPayload): Promise<StaffPhoneChangeChallengeResponse> {
    const response = await apiClient.post<StaffPhoneChangeChallengeResponse>(`/staff/${userId}/phone-change`, payload);
    return response.data;
  }
};
