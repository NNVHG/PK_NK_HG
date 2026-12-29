<template>
  <section class="manual-bank" aria-labelledby="manual-bank-title">
    <h2 id="manual-bank-title">Xác nhận chuyển khoản thủ công</h2>
    <p>Kiểm tra tiền thực vào tài khoản phòng khám và đối chiếu đúng hóa đơn trên ứng dụng ngân hàng trước khi xác nhận.</p>
    <p>Không cần kết nối webhook. Việc khách gửi ảnh chuyển tiền chưa đủ để xác nhận đã nhận tiền.</p>
    <button type="button" :disabled="busy" @click="load">Tải lại số dư</button>
    <p v-if="busy" role="status">Đang xử lý…</p>
    <p v-if="error" role="alert">{{ error }}</p>
    <p v-if="state">Hóa đơn <strong>{{ state.invoiceCode }}</strong> · Cần thanh toán: {{ money(state.remainingAmount) }}</p>
    <p v-if="pending" role="status">Còn yêu cầu cần đối chiếu. Thử lại giữ nguyên số tiền và mã yêu cầu; không nhận thêm tiền khách.</p>
    <p v-if="state && !payable && !pending">Hóa đơn không còn ở trạng thái có thể thu thêm.</p>
    <form v-if="state && (payable || pending)" @submit.prevent="receive">
      <label for="manual-bank-amount">Số tiền thực nhận (VND)</label>
      <input
        id="manual-bank-amount"
        ref="amountInput"
        :value="amountDisplay"
        name="bankAmount"
        type="text"
        inputmode="numeric"
        autocomplete="off"
        autocorrect="off"
        autocapitalize="off"
        spellcheck="false"
        placeholder="VD: 5,000,000"
        required
        :disabled="busy || !!pending"
        @compositionstart="onAmountCompositionStart"
        @compositionend="onAmountCompositionEnd"
        @input="onAmountInput"
        @keydown="onAmountKeydown"
        @blur="onAmountBlur"
      />
      <label for="manual-bank-reference">Mã giao dịch ngân hàng (6–20 ký tự)</label>
      <input id="manual-bank-reference" ref="referenceInput" v-model="reference" name="bankReference" type="text" autocomplete="off"
        minlength="6" maxlength="20" pattern="[A-Za-z0-9_-]{6,20}" required :disabled="busy || !!pending" aria-describedby="manual-bank-reference-help" />
      <p id="manual-bank-reference-help">Nhập đúng mã trên ngân hàng, phân biệt chữ hoa/thường; chỉ chữ, số, dấu gạch ngang hoặc gạch dưới.</p>
      <p v-if="excess > 0" role="status">Chuyển dư {{ money(excess) }}. Hệ thống chỉ ghi nhận đúng số tiền hóa đơn và lưu phần dư để đối soát hoàn trả.</p>
      <label><input v-model="confirmed" type="checkbox" required :disabled="busy" /> Tôi đã kiểm tra tiền thực vào ngân hàng, đúng hóa đơn, số tiền và mã giao dịch.</label>
      <button type="submit" :disabled="busy">{{ pending ? 'Kiểm tra / thử lại cùng giao dịch' : 'Xác nhận đã nhận tiền chuyển khoản' }}</button>
    </form>
  </section>
</template>

<script setup lang="ts">
import { computed, onUnmounted, ref, watch } from 'vue';
import { formatVndAmountInput, useVndAmountInput } from '@/composables/useVndAmountInput';
import { extractApiErrorMessage, getApiErrorCode, getApiErrorResponse, getApiErrorStatus, isAxiosApiError } from '@/utils/apiError';
import { bankTransfersApi, type BankTransferResponse } from '@/services/bankTransfers';
import { useManualBankTransfersStore } from '@/stores/manualBankTransfers';
import { useAuthStore } from '@/stores/auth';
import { formatVnd } from '@/utils/formatters';

const props = defineProps<{ invoiceId: number }>();
const emit = defineEmits<{ paid: [payment: BankTransferResponse] }>();
const auth = useAuthStore(), store = useManualBankTransfersStore();
const key = computed(() => `${auth.user?.userId}:${props.invoiceId}`);
const pending = computed(() => store.pending[key.value]);
const state = ref<Awaited<ReturnType<typeof bankTransfersApi.state>> | null>(null);
const formatAmountInput = formatVndAmountInput;
const {
  amount,
  display: amountDisplay,
  setValue: setAmountValue,
  clear: clearAmount,
  resetComposing: resetAmountComposing,
  onCompositionStart: onAmountCompositionStart,
  onCompositionEnd: onAmountCompositionEnd,
  onInput: onAmountInput,
  onKeydown: onAmountKeydown,
  onBlur: onAmountBlur
} = useVndAmountInput();
const reference = ref(''), confirmed = ref(false), busy = ref(false), error = ref('');
const amountInput = ref<HTMLInputElement | null>(null), referenceInput = ref<HTMLInputElement | null>(null);
const canWrite = computed(() => ['ADMIN', 'RECEPTIONIST'].includes(auth.role));
const payable = computed(() => !!state.value && state.value.status === 1 && state.value.remainingAmount > 0);
const validAmount = computed(() => !!state.value && Number.isSafeInteger(Number(amount.value)) && Number(amount.value) >= state.value.remainingAmount && Number(amount.value) > 0);
const validReference = computed(() => /^[A-Za-z0-9_-]{6,20}$/.test(reference.value));
const excess = computed(() => Math.max(0, Number(amount.value) - (pending.value?.expectedRemainingAmount ?? state.value?.remainingAmount ?? 0)));
const money = formatVnd;
let version = 0;

async function load() {
  const ticket = ++version; state.value = null; confirmed.value = false; error.value = ''; clearAmount(); resetAmountComposing(); reference.value = '';
  if (!canWrite.value) { busy.value = false; return; }
  busy.value = true;
  try {
    const data = await bankTransfersApi.state(props.invoiceId);
    if (ticket !== version) return;
    state.value = data; setAmountValue(pending.value?.amount ?? data.remainingAmount); reference.value = pending.value?.transactionReference ?? '';
  } catch { if (ticket === version) error.value = 'Không tải được số dư. Tải lại và đối chiếu trước khi xác nhận.'; }
  finally { if (ticket === version) busy.value = false; }
}

async function receive() {
  if (busy.value || !canWrite.value || !state.value || (!payable.value && !pending.value)) return;
  if (!pending.value && !validAmount.value) { error.value = 'Số tiền chuyển khoản phải đủ để thanh toán toàn bộ hóa đơn.'; amountInput.value?.focus(); return; }
  if (!pending.value && !validReference.value) { error.value = 'Mã giao dịch cần 6–20 ký tự hợp lệ.'; referenceInput.value?.focus(); return; }
  if (!confirmed.value) { error.value = 'Cần xác nhận đã đối soát tiền thực vào tài khoản phòng khám.'; return; }
  const ticket = version, requestKey = key.value;
  const request = pending.value ?? { requestId: crypto.randomUUID(), amount: Number(amount.value), transactionReference: reference.value,
    expectedRemainingAmount: state.value.remainingAmount, confirmed: true as const };
  store.put(requestKey, request); busy.value = true; error.value = '';
  try {
    const payment = await bankTransfersApi.confirmManual(props.invoiceId, request);
    store.clear(requestKey);
    if (ticket === version) { confirmed.value = false; reference.value = ''; emit('paid', payment); }
  } catch (cause) {
    const response = isAxiosApiError(cause) ? getApiErrorResponse(cause) : undefined;
    const status = getApiErrorStatus(cause) ?? 0;
    const code = getApiErrorCode(cause);
    const definitive = (response && [400, 401, 403, 404].includes(status)) || (response && ['BIL_064', 'BIL_065'].includes(code ?? ''));
    if (definitive) store.clear(requestKey);
    if (ticket !== version) return;
    confirmed.value = false;
    if (response && code === 'BIL_064') {
      await load();
      if (ticket + 1 !== version) return;
      error.value = extractApiErrorMessage(cause, 'Số dư thay đổi. Đối chiếu lại trước khi xác nhận.');
    } else error.value = response ? extractApiErrorMessage(cause, 'Chưa xác định kết quả. Đối chiếu hoặc thử lại cùng yêu cầu; không nhận thêm tiền khách.') : 'Chưa xác định kết quả. Đối chiếu hoặc thử lại cùng yêu cầu; không nhận thêm tiền khách.';
  } finally { if (ticket === version) busy.value = false; }
}
watch(() => `${key.value}:${auth.role}`, load, { immediate: true });
onUnmounted(() => { version++; });
</script>

<style scoped>
.manual-bank {
  border-top: 1px solid #e2e8f0;
  padding-top: 1.25rem;
  margin-top: 1.25rem;
}

h3 {
  color: #0f2d59;
  font-weight: 600;
  margin-top: 0;
  margin-bottom: 0.75rem;
}

label {
  display: block;
  font-weight: 500;
  color: #334155;
  margin: 0.75rem 0 0.35rem;
  font-size: 0.925rem;
}

input[type="number"],
input[type="text"] {
  display: block;
  width: 100%;
  box-sizing: border-box;
  min-height: 44px;
  padding: 0.625rem 0.875rem;
  font-size: 0.95rem;
  color: #1e293b;
  background: #ffffff;
  border: 1px solid #cbd5e1;
  border-radius: 8px;
  transition: border-color 0.15s, box-shadow 0.15s;
}

input:focus-visible {
  outline: 3px solid rgba(2, 132, 199, 0.35);
  outline-offset: 2px;
  border-color: #0284c7;
}

input[type="checkbox"] {
  width: 1.125rem;
  height: 1.125rem;
  accent-color: #0284c7;
  vertical-align: middle;
  margin-right: 0.4rem;
}

button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-height: 44px;
  padding: 0.625rem 1.25rem;
  font-size: 0.95rem;
  font-weight: 600;
  border-radius: 8px;
  border: 1px solid transparent;
  background: #0f2d59;
  color: #ffffff;
  cursor: pointer;
  transition: all 0.15s ease-in-out;
  margin: 0.5rem 0;
}

button:hover:not(:disabled) {
  background: #1e3a8a;
}

button:focus-visible {
  outline: 3px solid rgba(2, 132, 199, 0.35);
  outline-offset: 2px;
}

button:disabled {
  opacity: 0.55;
  cursor: not-allowed;
}

.error,
[role="alert"] {
  color: #b91c1c;
  background: #fef2f2;
  border: 1px solid #fecaca;
  padding: 0.75rem 1rem;
  border-radius: 8px;
  font-weight: 500;
  margin: 0.75rem 0;
}

@media (max-width: 640px) {
  button {
    width: 100%;
  }
}
</style>
