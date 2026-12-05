import type { PortalInvoiceItem } from './invoicePortal';
import { apiClient } from '@/services/api';
export interface DispensingInvoiceRow {
  invoiceId: number; invoiceCode: string; patientName: string; prescriptionCode: string;
  remainingAmount: number; dispensedAt: string | null; createdAt: string;
  medicines: { id: number; name: string; strength: string | null; quantity: number; unit: string }[];
}
export interface InvoiceLookupResponse {
  invoiceId: number; invoiceCode: string; status: number; totalAmount: number; paidAmount: number;
  remainingAmount: number; patientCode: string; patientName: string; createdAt: string; items?: PortalInvoiceItem[] | null;
  discountAmount?: number;
  prescription?: { id: number; visitId: number; version: number } | null;
}
export const invoiceLookupApi = {
  async listForDispensing(partial: boolean, page: number, invoiceDate: string) {
    const { data } = await apiClient.get<{ items: DispensingInvoiceRow[]; page: number; totalPages: number }>(
      '/invoices/lookup/dispensing', { params: { partial, page, invoiceDate: invoiceDate || undefined } }
    );
    return data;
  },
  async byPrescription(code: string): Promise<InvoiceLookupResponse> {
    return (await apiClient.get<InvoiceLookupResponse>('/invoices/lookup/prescription', { params: { code } })).data;
  },
  async get(code: string): Promise<InvoiceLookupResponse> {
    return (await apiClient.get<InvoiceLookupResponse>('/invoices/lookup', { params: { code: code.trim().toUpperCase() } })).data;
  }
};
