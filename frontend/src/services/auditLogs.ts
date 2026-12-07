import { apiClient } from '@/services/api';

export interface AuditLog {
  logId: number;
  userId: number | null;
  userName: string | null;
  roleCode?: string | null;
  roleName?: string | null;
  action: string;
  entityType: string;
  entityId: number | null;
  detail: string | null;
  ipAddress: string | null;
  createdAt: string;
}

export interface AuditLogQuery {
  page?: number;
  pageSize?: number;
  performedBy?: string;
  roleCode?: string;
  action?: string;
  entityType?: string;
  fromDate?: string;
  toDate?: string;
}

export interface AuditLogPage {
  items: AuditLog[];
  totalCount: number;
  totalPages: number;
}

export const auditLogsService = {
  async list(params: AuditLogQuery): Promise<AuditLogPage> {
    const response = await apiClient.get<AuditLogPage>('/audit-logs', { params });
    return response.data;
  }
};
