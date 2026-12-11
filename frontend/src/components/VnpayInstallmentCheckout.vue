<template>
  <section class="installment-panel" aria-labelledby="installment-title">
    <header>
      <h4 id="installment-title">Trả góp qua thẻ tín dụng</h4>
      <p v-if="checking" role="status">Đang kiểm tra cấu hình trả góp…</p>
      <p v-else-if="!enabled && !sandboxPanel?.enabled && !error">Phòng khám chưa bật thanh toán trả góp VNPAY.</p>
    </header>
    <VnpayInstallmentSandboxCheckout ref="sandboxPanel" :invoice-id="invoiceId" :amount="amount" :disabled="disabled || busy" />
    <template v-if="enabled">
      <div class="installment-summary">
        <div>
          <span>Còn phải thu</span>
          <strong>{{ formatVnd(amount) }}</strong>
          <small>Hóa đơn {{ invoiceCode }}</small>
        </div>
        <a class="app-btn app-btn--outline" href="https://doitac.vnpay.vn/" target="_blank" rel="noopener noreferrer">
          Mở VNPAY Merchant View ↗
        </a>
      </div>
      <p>Tạo QR trả góp với mã hóa đơn trên Merchant View. Sau khi VNPAY báo thanh toán thành công, đối chiếu giao dịch và trạng thái chuyển đổi tại đó.</p>
      <form @submit.prevent="confirmPayment">
        <div class="installment-fields">
          <label>Mã giao dịch VNPAY
            <input v-model.trim="transactionNo" class="app-input" type="text" inputmode="numeric" maxlength="15"
              autocomplete="off" required :disabled="busy || disabled" />
          </label>
          <label>Số tiền gốc trên giao dịch (VND)
            <input v-model="paidAmountText" class="app-input" type="text" inputmode="numeric" maxlength="10" autocomplete="off"
              required :disabled="busy || disabled" />
          </label>
          <label>Trạng thái chuyển đổi tại ngân hàng
            <select v-model="conversionStatus" class="app-input" required :disabled="busy || disabled">
              <option value="" disabled>Chọn kết quả đã đối chiếu</option>
              <option value="Pending">Chờ kết quả chuyển đổi</option>
              <option value="Approved">Ngân hàng đã duyệt</option>
              <option value="Declined">Chuyển đổi không thành công</option>
            </select>
          </label>
        </div>
        <p class="installment-hint">Mã chuẩn chi dùng trong Merchant View. Số tiền thu cho hóa đơn là số tiền gốc trên giao dịch.</p>
        <p v-if="amountMismatch" class="installment-error" role="status">Số tiền giao dịch cần khớp số còn phải thu.</p>
        <label class="installment-confirm">
          <input v-model="confirmed" type="checkbox" :disabled="busy || disabled" />
          <span>Tôi đã kiểm tra giao dịch thành công trên Merchant View, đúng hóa đơn và đúng số tiền.</span>
        </label>
        <button type="submit" class="app-btn app-btn--primary" :disabled="!valid || busy || disabled">
          {{ busy ? 'Đang ghi nhận…' : 'Ghi nhận khoản thu qua thẻ' }}
        </button>
      </form>
    </template>
    <p v-if="error" class="installment-error" role="alert">{{ error }}</p>
    <button v-if="!enabled && error && !checking" type="button" class="app-btn app-btn--outline" @click="check">
      Kiểm tra lại
    </button>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue';
import { vnpay, type InstallmentConversion } from '@/services/vnpayPayment';
import type { CashPaymentResponse } from '@/services/cashPayments';
import { extractApiErrorMessage } from '@/utils/apiError';
import { formatVnd } from '@/utils/formatters';
import VnpayInstallmentSandboxCheckout from '@/components/VnpayInstallmentSandboxCheckout.vue';

const props = defineProps<{ invoiceId: number; invoiceCode: string; amount: number; disabled: boolean }>();
const emit = defineEmits<{ paid: [payment: CashPaymentResponse] }>();
const checking = ref(true), enabled = ref(false), busy = ref(false), error = ref('');
const transactionNo = ref(''), paidAmountText = ref(''), confirmed = ref(false);
const conversionStatus = ref<InstallmentConversion | ''>('');
const sandboxPanel = ref<InstanceType<typeof VnpayInstallmentSandboxCheckout> | null>(null);
const paidAmount = computed(() => /^[0-9]{1,10}$/.test(paidAmountText.value) ? Number(paidAmountText.value) : 0);
const amountMismatch = computed(() => !!paidAmountText.value && paidAmount.value !== props.amount);
const valid = computed(() => enabled.value && confirmed.value && /^[0-9]{1,15}$/.test(transactionNo.value) &&
  /[1-9]/.test(transactionNo.value) && !!conversionStatus.value && paidAmount.value > 0 && !amountMismatch.value);
const canLeave = computed(() => !busy.value && sandboxPanel.value?.canLeave !== false);
defineExpose({ canLeave });

watch([transactionNo, paidAmountText, conversionStatus, () => props.amount], () => { confirmed.value = false; });

async function check() {
  checking.value = true;
  error.value = '';
  try {
    enabled.value = await vnpay.installmentEnabled();
  } catch {
    error.value = 'Không kiểm tra được cấu hình trả góp.';
  } finally {
    checking.value = false;
  }
}
onMounted(check);

async function confirmPayment() {
  if (!valid.value || props.disabled || busy.value || !conversionStatus.value) return;
  busy.value = true;
  error.value = '';
  try {
    const payment = await vnpay.confirmInstallment(props.invoiceId, {
      transactionNo: transactionNo.value, paidAmount: paidAmount.value,
      conversionStatus: conversionStatus.value, confirmed: true,
    });
    if (payment.invoiceId !== props.invoiceId || payment.source !== 'VNPAY_INSTALLMENT') throw new Error('Receipt mismatch');
    emit('paid', payment);
  } catch (cause) {
    error.value = extractApiErrorMessage(cause, 'Chưa xác nhận được kết quả ghi nhận. Kiểm tra lịch sử thu và đối chiếu lại cùng mã giao dịch.');
  } finally {
    busy.value = false;
  }
}
</script>

<style scoped>
.installment-panel { display: grid; gap: .85rem; padding: 1rem; border: 1px solid #dbe6ef; border-radius: .75rem; background: #f5f9ff; }
h4, p { margin: 0; }
p, small { color: #405568; font-size: .88rem; line-height: 1.5; }
.installment-summary { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: .65rem; padding: .75rem; border-radius: .65rem; background: #e9f2ff; }
.installment-summary div, .installment-fields label { display: grid; gap: .25rem; font-size: .88rem; font-weight: 650; min-inline-size: 0; }
.installment-summary strong { font-size: 1.16rem; color: #173e69; }
.installment-summary small { font-weight: 400; }
form { display: grid; gap: .75rem; justify-items: start; }
.installment-fields { width: 100%; display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 13rem), 1fr)); gap: .65rem; }
.app-input { width: 100%; min-width: 0; }
.installment-confirm { display: flex; gap: .55rem; align-items: flex-start; font-size: .9rem; }
.installment-confirm input { margin-top: .2rem; flex: 0 0 auto; }
.installment-error { color: #9a2525; }
</style>
