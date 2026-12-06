import { apiClient } from '@/services/api';

export type VnpayMode = 'payment' | 'sandbox';

export interface VnpayResult {
  invoiceCode: string;
  amount: number;
  gatewaySucceeded: boolean;
  ipnStatus: 'Pending' | 'Succeeded' | 'Failed' | 'NeedsReview';
}

async function enabled(mode: VnpayMode): Promise<boolean> {
  const { data } = await apiClient.get<{ enabled: boolean }>(`/vnpay/${mode}/availability`);
  return data.enabled;
}

export const vnpay = {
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
