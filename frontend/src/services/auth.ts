import { apiClient } from '@/services/api';

export interface ChangePasswordPayload {
  oldPassword: string;
  newPassword: string;
}

export interface ChangePasswordResponse {
  message?: string;
  sessionPolicy?: string;
}

export interface StaffPhoneChangePending {
  challengeId: string;
  newPhone: string;
  expiresAtUtc: string;
}

export interface StaffPhoneChangePendingResponse {
  pending?: StaffPhoneChangePending | null;
}

export interface ConfirmStaffPhoneChangePayload {
  challengeId: string;
  code: string;
  confirmed: true;
}

export interface ConfirmStaffPhoneChangeResponse {
  completed?: boolean;
}

export const authService = {
  async changePassword(payload: ChangePasswordPayload): Promise<ChangePasswordResponse> {
    const response = await apiClient.post<ChangePasswordResponse>('/auth/change-password', payload);
    return response.data;
  },

  async getStaffPhoneChange(): Promise<StaffPhoneChangePendingResponse> {
    const response = await apiClient.get<StaffPhoneChangePendingResponse>('/auth/staff-phone-change');
    return response.data;
  },

  async confirmStaffPhoneChange(payload: ConfirmStaffPhoneChangePayload): Promise<ConfirmStaffPhoneChangeResponse> {
    const response = await apiClient.post<ConfirmStaffPhoneChangeResponse>('/auth/staff-phone-change/confirm', payload);
    return response.data;
  }
};
