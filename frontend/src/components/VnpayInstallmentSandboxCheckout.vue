<template>
  <section v-if="enabled" class="direct-installment" aria-labelledby="direct-installment-title">
    <h4 id="direct-installment-title">VNPAY Installment Sandbox</h4>
    <p>Thử thanh toán trả góp trên cổng VNPAY với hồ sơ thử. Giao dịch này không cập nhật trạng thái hóa đơn hoặc doanh thu.</p>
    <button v-if="!plans.length" class="app-btn app-btn--outline" type="button" :disabled="disabled || busy" @click="loadPlans">
      {{ busy ? 'Đang tải…' : 'Xem ngân hàng và kỳ hạn' }}
    </button>
    <form v-else @submit.prevent="checkout">
      <label for="installment-sandbox-plan">Ngân hàng, loại thẻ và kỳ hạn</label>
      <select id="installment-sandbox-plan" v-model="selectedIndex" class="app-input" :disabled="disabled || busy" required>
        <option :value="-1" disabled>Chọn phương án</option>
        <option v-for="(plan, index) in plans" :key="index" :value="index">
          {{ plan.issuerName }} · {{ plan.scheme }} · {{ plan.months }} tháng
        </option>
      </select>
      <dl v-if="selected">
        <div><dt>Số tiền gốc</dt><dd>{{ formatVnd(amount) }}</dd></div>
        <div><dt>Khoản trả mỗi kỳ</dt><dd>{{ formatVnd(selected.perPeriod / 100) }}</dd></div>
        <div><dt>Tổng trả góp</dt><dd>{{ formatVnd(selected.total / 100) }}</dd></div>
      </dl>
      <div class="direct-installment-actions">
        <button class="app-btn app-btn--outline" type="button" :disabled="disabled || busy" @click="loadPlans">Tải lại phương án</button>
        <button class="app-btn app-btn--primary" type="submit" :disabled="disabled || busy || !selected">
          {{ busy ? 'Đang kết nối…' : 'Mở cổng trả góp thử' }}
        </button>
      </div>
    </form>
    <p v-if="message" role="status">{{ message }}</p>
    <p v-if="error" class="direct-installment-error" role="alert">{{ error }}</p>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue';
import { vnpay, type InstallmentPlan } from '@/services/vnpayPayment';
import { extractApiErrorMessage } from '@/utils/apiError';
import { formatVnd } from '@/utils/formatters';

const props = defineProps<{ invoiceId: number; amount: number; disabled: boolean }>();
const enabled = ref(false), busy = ref(false), error = ref(''), message = ref('');
const selectedIndex = ref(-1);
const plans = ref<InstallmentPlan[]>([]);
const selected = computed(() => plans.value[selectedIndex.value]);
const canLeave = computed(() => !busy.value);
defineExpose({ canLeave, enabled });

onMounted(async () => {
  enabled.value = await vnpay.installmentSandboxEnabled().catch(() => false);
});
watch(() => props.amount, () => { plans.value = []; selectedIndex.value = -1; });

async function loadPlans() {
  if (busy.value || props.disabled) return;
  const amount = props.amount;
  busy.value = true; error.value = ''; message.value = ''; selectedIndex.value = -1; plans.value = [];
  try {
    const result = await vnpay.installmentPlans(props.invoiceId);
    if (props.amount !== amount) return;
    plans.value = result;
    if (result.length === 0) message.value = 'VNPAY chưa trả phương án cho số tiền này.';
  } catch (cause) {
    error.value = extractApiErrorMessage(cause, 'Không tải được phương án trả góp Sandbox.');
  } finally {
    busy.value = false;
  }
}

async function checkout() {
  if (!selected.value || busy.value || props.disabled) return;
  busy.value = true; error.value = ''; message.value = '';
  try {
    await vnpay.openInstallmentSandbox(props.invoiceId, selected.value);
  } catch (cause) {
    error.value = extractApiErrorMessage(cause, 'Không mở được cổng VNPAY Installment.');
  } finally {
    busy.value = false;
  }
}
</script>

<style scoped>
.direct-installment { display: grid; gap: .65rem; padding: .85rem; border: 1px solid #bdd8ef; border-radius: .65rem; background: #edf6ff; }
h4, p, dl, dd { margin: 0; }
form { display: grid; gap: .5rem; }
dl { display: flex; gap: .5rem 1.25rem; flex-wrap: wrap; }
dt { color: #475d70; font-size: .8rem; }
dd { font-weight: 700; }
.direct-installment-actions { display: flex; gap: .5rem; flex-wrap: wrap; }
.direct-installment-error { color: #9a2525; }
</style>
