import { apiClient } from '@/services/api';
import type { CashPaymentResponse } from '@/services/cashPayments';

export type VnpayMode = 'payment' | 'sandbox';

export interface VnpayResult {
  invoiceCode: string;
  amount: number;
  gatewaySucceeded: boolean;
  ipnStatus: 'Pending' | 'Succeeded' | 'Failed' | 'NeedsReview';
}

export type InstallmentConversion = 'Pending' | 'Approved' | 'Declined';

export interface InstallmentConfirmation {
  transactionNo: string;
  paidAmount: number;
  conversionStatus: InstallmentConversion;
  confirmed: boolean;
}

export interface InstallmentPlan {
  issuerCode: string;
  issuerName: string;
  scheme: string;
  months: number;
  perPeriod: number;
  total: number;
}
const installmentSandbox = '/vnpay/installment/sandbox';

async function enabled(mode: VnpayMode): Promise<boolean> {
  const { data } = await apiClient.get<{ enabled: boolean }>(`/vnpay/${mode}/availability`);
  return data.enabled;
}

export const vnpay = {
  async installmentSandboxEnabled(): Promise<boolean> {
    return (await apiClient.get<{ enabled: boolean }>(`${installmentSandbox}/availability`)).data.enabled;
  },
  async installmentPlans(invoiceId: number): Promise<InstallmentPlan[]> {
    return (await apiClient.get<InstallmentPlan[]>(`${installmentSandbox}/plans/${invoiceId}`)).data;
  },
  async openInstallmentSandbox(invoiceId: number, plan: InstallmentPlan): Promise<void> {
    const { data } = await apiClient.post<{ action: string; ispTxnId: string; dataKey: string; tmnCode: string }>(
      `${installmentSandbox}/checkout/${invoiceId}`, {
        issuerCode: plan.issuerCode, scheme: plan.scheme, months: plan.months,
        expectedPerPeriod: plan.perPeriod, expectedTotal: plan.total,
      });
    const url = new URL(data.action);
    if (url.protocol !== 'https:' || !['sandbox.vnpayment.vn', 'sandbox.vnpaytest.vn'].includes(url.hostname) ||
        url.pathname !== '/isp-svc/payment/pay' || url.port || url.username || url.password || url.search || url.hash ||
        !/^[0-9]{18}$/.test(data.ispTxnId) || !/^[A-Za-z0-9_.-]{1,1000}$/.test(data.dataKey) ||
        !/^[A-Za-z0-9]{8}$/.test(data.tmnCode)) throw new Error('Invalid VNPAY Installment form');
    const form = document.createElement('form');
    form.method = 'POST';
    form.action = url.href;
    form.hidden = true;
    for (const [name, value] of Object.entries({ ispTxnId: data.ispTxnId, dataKey: data.dataKey, tmnCode: data.tmnCode })) {
      const field = document.createElement('input');
      field.type = 'hidden';
      field.name = name;
      field.value = value;
      form.append(field);
    }
    document.body.append(form);
    try { form.submit(); } finally { form.remove(); }
  },
  async installmentSandboxResult(query: string): Promise<VnpayResult> {
    return (await apiClient.get<VnpayResult>(`${installmentSandbox}/return`, { params: new URLSearchParams(query) })).data;
  },
  async installmentEnabled(): Promise<boolean> {
    const { data } = await apiClient.get<{ enabled: boolean }>('/vnpay/installment/availability');
    return data.enabled;
  },
  async confirmInstallment(invoiceId: number, request: InstallmentConfirmation): Promise<CashPaymentResponse> {
    const { data } = await apiClient.post<CashPaymentResponse>(`/vnpay/installment/confirm/${invoiceId}`, request);
    return data;
  },
  async mode(): Promise<VnpayMode | null> {
    if (await enabled('payment')) return 'payment';
    return await enabled('sandbox') ? 'sandbox' : null;
  },
  async checkout(invoiceId: number, mode: VnpayMode): Promise<string> {
    const { data } = await apiClient.post<{ paymentUrl: string }>(`/vnpay/${mode}/checkout/${invoiceId}`);
    const url = new URL(data.paymentUrl);
    const allowed = mode === 'payment'
      ? url.hostname === 'pay.vnpay.vn' && url.pathname === '/vpcpay.html'
      : ['sandbox.vnpaytest.vn', 'sandbox.vnpayment.vn'].includes(url.hostname) && url.pathname === '/paymentv2/vpcpay.html';
    if (!allowed || url.protocol !== 'https:' || url.port || url.username || url.password || url.hash) {
      throw new Error('Invalid VNPAY URL');
    }
    return url.href;
  },
  async result(query: string, mode: VnpayMode): Promise<VnpayResult> {
    const { data } = await apiClient.get<VnpayResult>(`/vnpay/${mode}/return`, {
      params: new URLSearchParams(query)
    });
    return data;
  }
};
