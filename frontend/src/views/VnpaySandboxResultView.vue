<template>
  <main class="vnpay-result" aria-labelledby="vnpay-result-title">
    <h1 id="vnpay-result-title">Kết quả {{ installment ? 'VNPAY Installment Sandbox' : mode === 'sandbox' ? 'VNPAY Sandbox' : 'VNPAY' }}</h1>
    <p v-if="cancelled" role="status">Đã rời cổng trả góp thử. Hóa đơn không thay đổi.</p>
    <p v-else-if="loading" role="status">Đang xác minh kết quả từ VNPAY…</p>
    <p v-else-if="error" role="alert">{{ error }}</p>
    <template v-else-if="result">
      <p class="result-status" :class="{ 'result-success': paymentConfirmed }" role="status">
        {{ paymentMessage }}
      </p>
      <dl>
        <div><dt>Mã hóa đơn</dt><dd>{{ result.invoiceCode }}</dd></div>
        <div><dt>{{ mode === 'sandbox' ? 'Số tiền thử' : 'Số tiền giao dịch' }}</dt><dd>{{ formatVnd(result.amount) }}</dd></div>
        <div><dt>Thông báo máy chủ VNPAY (IPN)</dt><dd>{{ ipnText[result.ipnStatus] }}</dd></div>
      </dl>
      <p v-if="mode === 'sandbox'">Giao dịch thử không thay đổi công nợ hoặc doanh thu.</p>
      <p v-else-if="result.ipnStatus === 'Pending' || result.ipnStatus === 'NeedsReview'">
        Hãy kiểm tra trạng thái trước khi thu thêm hoặc giao thuốc.
      </p>
    </template>
    <div class="result-actions">
      <RouterLink class="app-btn app-btn--primary" to="/management/invoices">Về tra cứu hóa đơn</RouterLink>
      <button v-if="query && !cancelled" type="button" class="app-btn app-btn--outline" :disabled="loading" @click="load">
        Kiểm tra lại
      </button>
    </div>
  </main>
</template>

<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue';
import { vnpay, type VnpayMode, type VnpayResult } from '@/services/vnpayPayment';
import { formatVnd } from '@/utils/formatters';
import axios from 'axios';

const query = window.location.search;
const cancelled = window.location.pathname === '/management/invoices/vnpay-installment-cancel';
const installment = cancelled || window.location.pathname === '/management/invoices/vnpay-installment-result';
const loading = ref(true);
const error = ref('');
const result = ref<VnpayResult | null>(null);
const mode = ref<VnpayMode | null>(null);
const paymentConfirmed = computed(() => mode.value === 'sandbox' && !installment
  ? result.value?.gatewaySucceeded === true
  : result.value?.ipnStatus === 'Succeeded');
const paymentMessage = computed(() => {
  const payment = result.value;
  if (!payment) return '';
  if (mode.value === 'sandbox' && !installment) return payment.gatewaySucceeded ? 'Thanh toán thử thành công' : 'Thanh toán thử không thành công';
  if (installment && payment.ipnStatus !== 'Succeeded' && !payment.gatewaySucceeded) return 'VNPAY báo thanh toán thử không thành công.';
  switch (payment.ipnStatus) {
    case 'Succeeded': return installment ? 'Đã nhận xác nhận giao dịch thử' : 'Đã ghi nhận thanh toán';
    case 'Failed': return 'Giao dịch không thành công';
    case 'NeedsReview': return 'Giao dịch cần đối soát với VNPAY';
    default: return payment.gatewaySucceeded
      ? 'VNPAY báo thành công. Đang chờ xác nhận từ máy chủ.'
      : 'Đang chờ xác nhận trạng thái từ VNPAY.';
  }
});
const ipnText = { Pending: 'Chưa nhận xác nhận', Succeeded: 'Đã xác nhận thành công', Failed: 'Đã xác nhận thất bại', NeedsReview: 'Cần đối soát' };
let disposed = false;

async function load() {
  if (cancelled) return;
  loading.value = true;
  error.value = '';
  result.value = null;
  try {
    if (!query || query.length > 4096) throw new Error('Invalid query');
    const available = installment ? 'sandbox' : await vnpay.mode();
    if (!available) throw new Error('VNPAY unavailable');
    const data = installment ? await vnpay.installmentSandboxResult(query) : await vnpay.result(query, available);
    if (!disposed) {
      mode.value = available;
      result.value = data;
    }
  } catch (cause) {
    if (!disposed) error.value = axios.isAxiosError(cause) && cause.response?.status === 404
      ? 'Không tìm thấy phiên VNPAY. Hãy quay lại hóa đơn để thử lại.'
      : 'Không xác minh được kết quả VNPAY.';
  } finally {
    if (!disposed) loading.value = false;
  }
}

onMounted(load);
onUnmounted(() => { disposed = true; });
</script>

<style scoped>
.vnpay-result {
  max-width: 44rem;
  margin: 1rem auto;
  padding: clamp(1rem, 3vw, 2rem);
  border: 1px solid #dbe6ef;
  border-radius: .9rem;
  background: #fff;
  color: #183750;
}
.vnpay-result h1 { margin: 0 0 1rem; }
.result-status { padding: .65rem .85rem; border-radius: .5rem; background: #fff1d5; color: #70450c; font-weight: 700; }
.result-success { background: #e2f4ec; color: #166345; }
.vnpay-result [role="alert"] { color: #9a2525; }
.vnpay-result dl > div { display: grid; gap: .15rem; padding: .55rem 0; border-bottom: 1px solid #e0e8ef; }
.vnpay-result dt { font-size: .85rem; color: #475d70; }
.vnpay-result dd { margin: 0; font-weight: 650; }
.result-actions { display: flex; flex-wrap: wrap; gap: .5rem; margin-top: 1rem; }
</style>
