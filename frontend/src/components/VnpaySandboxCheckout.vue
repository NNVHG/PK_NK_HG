<template>
  <section class="vnpay-panel" aria-label="VNPAY">
    <div>
      <h4>{{ mode === 'sandbox' ? 'VNPAY Sandbox' : 'VNPAY' }}</h4>
      <p v-if="checkingAvailability" role="status">Đang kiểm tra kết nối VNPAY…</p>
      <p v-else-if="mode === 'payment'">Số tiền còn phải thu qua VNPAY: <strong>{{ money }}</strong></p>
      <p v-else-if="mode === 'sandbox'">Thanh toán thử {{ money }} bằng cổng VNPAY.</p>
      <p v-else>VNPAY chưa được kích hoạt trên hệ thống.</p>
    </div>
    <button v-if="mode" type="button" class="app-btn app-btn--primary" :disabled="busy || disabled" @click="openCheckout">
      {{ busy ? 'Đang mở VNPAY…' : checkoutLabel }}
    </button>
    <button v-else-if="error && !checkingAvailability" type="button" class="app-btn app-btn--outline"
      :disabled="disabled" @click="checkAvailability">Thử lại</button>
    <p v-if="error" class="vnpay-error" role="alert">{{ error }}</p>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue';
import axios from 'axios';
import { vnpay, type VnpayMode } from '@/services/vnpayPayment';

const props = defineProps<{ invoiceId: number; amount: number; disabled: boolean }>();
const mode = ref<VnpayMode | null>(null);
const checkoutLabel = computed(() => mode.value === 'sandbox' ? 'Thanh toán thử VNPAY' : 'Mở cổng VNPAY');
const checkingAvailability = ref(true);
const busy = ref(false);
const canLeave = computed(() => !busy.value);
defineExpose({ canLeave });
const error = ref('');
let disposed = false;
const money = computed(() => new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' }).format(props.amount));

async function checkAvailability() {
  checkingAvailability.value = true;
  error.value = '';
  try {
    const available = await vnpay.mode();
    if (!disposed) mode.value = available;
  } catch {
    if (!disposed) error.value = 'Không thể kiểm tra kết nối VNPAY.';
  } finally {
    if (!disposed) checkingAvailability.value = false;
  }
}
onMounted(checkAvailability);
onUnmounted(() => { disposed = true; });

async function openCheckout() {
  if (!mode.value || props.disabled || busy.value) return;
  const invoiceId = props.invoiceId;
  error.value = '';
  busy.value = true;
  try {
    const url = await vnpay.checkout(invoiceId, mode.value);
    if (!disposed && props.invoiceId === invoiceId && !props.disabled) window.location.assign(url);
  } catch (cause) {
    if (!disposed) error.value = (axios.isAxiosError(cause) && cause.response?.data?.message) ||
      'Không mở được VNPAY. Vui lòng kiểm tra lại số tiền còn phải thu.';
  } finally {
    if (!disposed) busy.value = false;
  }
}
</script>

<style scoped>
.vnpay-panel {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: .6rem 1rem;
  padding: .85rem 1rem;
  border: 1px solid #dbe6ef;
  border-radius: .7rem;
  background: #f5f9ff;
}
.vnpay-panel h4 { color: #183750; margin: 0 0 .2rem; }
.vnpay-panel p { margin: 0; font-size: .88rem; }
.vnpay-error { flex-basis: 100%; color: #9a2525; }
</style>
