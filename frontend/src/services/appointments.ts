import { apiClient } from '@/services/api';

export interface AppointmentResponse {
  appointmentId: number;
  patientId: number;
  patientCode: string;
  patientName: string;
  appointmentDate: string;
  slotTime: string;
  status: string;
  notes: string | null;
  rescheduleCount: number;
  rescheduleReason: string | null;
  isEmergency?: boolean;
  emergencyReason?: string | null;
  slotDurationMinutes?: number;
  queueNumber?: number | null;
  patientAccountCreated?: boolean;
  patientPhone?: string;
  patientDateOfBirth?: string | null;
  isChildPatient?: boolean;
  missingGuardianAccount?: boolean;
  source?: string;
  hasPatientProfile?: boolean;
  hasPatientAccount?: boolean;
  patientGender?: string | null;
  patientEmail?: string | null;
  patientCitizenIdMasked?: string | null;
}

export interface CreateAppointmentPayload {
  patientId: number;
  appointmentDate: string;
  slotTime: string;
  notes: string | null;
  dentistId?: number | null;
  expectedScheduleRevision?: string;
  citizenId?: string | null;
  contactPhone?: string | null;
  guardianFullName?: string | null;
  guardianRelationship?: string | null;
  guardianVerifiedAtCounter?: boolean;
  documentType?: 1 | 2 | null;
  nationalityCode?: string | null;
}

export interface BookingDentist { dentistId: number; dentistName: string; }

export interface AppointmentPage {
  items: AppointmentResponse[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
  hasNextPage: boolean;
  hasPreviousPage: boolean;
}

export interface SelfCancellationEligibility {
  appointmentId: number;
  canCancel: boolean;
  message: string | null;
  reasonMaxLength: number;
}

export interface SelfReschedulingEligibility {
  appointment: AppointmentResponse;
  canReschedule: boolean;
  message: string | null;
  remainingChanges: number;
}

export const appointmentsService = {
  async bookingSchedule(): Promise<{ slots: string[]; slotDurationMinutes: number; revision: string }> {
    return (await apiClient.get('/appointments/booking-schedule')).data;
  },
  async getBookingDentists(): Promise<BookingDentist[]> {
    return (await apiClient.get<BookingDentist[]>('/appointments/booking-dentists')).data;
  },
  async selfReschedulingEligibility(id: number): Promise<SelfReschedulingEligibility> {
    return (await apiClient.get<SelfReschedulingEligibility>(`/appointments/${id}/rescheduling-eligibility`)).data;
  },
  async getById(id: number): Promise<AppointmentResponse> {
    return (await apiClient.get<AppointmentResponse>(`/appointments/${id}`)).data;
  },
  async reschedule(id: number, appointmentDate: string, slotTime: string, reason: string, expectedScheduleRevision?: string): Promise<AppointmentResponse> {
    return (await apiClient.put<AppointmentResponse>(`/appointments/${id}/reschedule`, { appointmentDate, slotTime, reason, expectedScheduleRevision })).data;
  },
  async selfCancellationEligibility(id: number): Promise<SelfCancellationEligibility> {
    return (await apiClient.get<SelfCancellationEligibility>(`/appointments/${id}/cancellation-eligibility`)).data;
  },
  async getMine(page = 1, status?: string): Promise<AppointmentPage> {
    return (await apiClient.get<AppointmentPage>('/appointments', { params: { page, pageSize: 20, status } })).data;
  },
  async getForDesk(
    date: string | undefined,
    page = 1,
    status?: string,
    pageSize = 20,
    fromDate?: string,
    toDate?: string
  ): Promise<AppointmentPage> {
    return (await apiClient.get<AppointmentPage>('/appointments/desk', {
      params: { date, page, pageSize, status, fromDate, toDate }
    })).data;
  },
  async cancel(id: number, reason: string | null): Promise<AppointmentResponse> {
    return (await apiClient.put<AppointmentResponse>(`/appointments/${id}/cancel`, { reason })).data;
  },
  async create(payload: CreateAppointmentPayload): Promise<AppointmentResponse> {
    const response = await apiClient.post<AppointmentResponse>('/appointments', payload);
    return response.data;
  },

  async getScheduledForPatientOnDate(patientId: number, date: string): Promise<AppointmentPage> {
    const response = await apiClient.get<AppointmentPage>('/appointments', {
      params: { patientId, date, status: 'Scheduled', page: 1, pageSize: 100 }
    });
    return response.data;
  }
};
