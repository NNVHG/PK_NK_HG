<template>
  <section class="invoice-desk" aria-labelledby="invoice-desk-title">
    <header class="desk-heading">
      <h1 id="invoice-desk-title">Tra cứu &amp; thu hóa đơn điều trị</h1>
    </header>

    <InvoiceHistoryPanel
      ref="historyPanel"
      :disabled="busy || paymentOpen || !!invoice"
      @selected="selectFromHistory"
    >
      <template #before-filters>
        <section class="desk-panel quick-lookup-panel" aria-labelledby="lookup-title">
          <h2 id="lookup-title">Tra cứu nhanh theo mã</h2>
          <form @submit.prevent="lookup()">
            <label for="invoice-code-input">Mã hóa đơn</label>
            <div class="lookup-controls">
              <input
                id="invoice-code-input"
                ref="invoiceCodeInput"
                v-model="code"
                class="app-input"
                maxlength="50"
                autocomplete="off"
                autocapitalize="characters"
                spellcheck="false"
                enterkeyhint="search"
                placeholder="Nhập mã trên hóa đơn"
                :disabled="busy || paymentOpen || !!invoice"
              />
              <button
                type="submit"
                class="app-btn app-btn--primary"
                :disabled="busy || paymentOpen || !!invoice || !allowed"
              >
                {{ busy && !invoice && lookupSource === 'manual' ? 'Đang tìm…' : 'Tra cứu' }}
              </button>
            </div>
          </form>
          <p v-if="error && !invoice && lookupSource === 'manual'" class="desk-error" role="alert">{{ error }}</p>
        </section>
      </template>

      <template #results-banner>
        <p v-if="busy && !invoice && lookupSource === 'history'" class="desk-status" role="status">
          Đang tải chi tiết hóa đơn…
        </p>
        <p v-else-if="error && !invoice && lookupSource === 'history'" class="desk-error" role="alert">
          {{ error }}
        </p>
      </template>
    </InvoiceHistoryPanel>

    <dialog
      v-if="invoice"
      :ref="bindDetailDialog"
      class="invoice-detail-dialog"
      aria-labelledby="invoice-reference"
      @cancel="onDetailDialogCancel"
    >
      <div class="detail-modal-shell">
        <header class="detail-modal-header">
          <div class="detail-modal-title-group">
            <p class="desk-muted">Hóa đơn {{ invoice.invoiceCode }}</p>
            <h2 id="invoice-reference">{{ invoice.patientName }}</h2>
            <p class="desk-muted">{{ invoice.patientCode }} · {{ dateTime.format(new Date(invoice.createdAt)) }}</p>
          </div>
          <div class="detail-modal-header-actions">
            <span class="app-badge" :class="statusBadgeClass(invoice.status)">
              {{ statuses[invoice.status] ?? 'Không xác định' }}
            </span>
            <button
              type="button"
              class="detail-close-btn"
              aria-label="Đóng chi tiết hóa đơn"
              :disabled="!canCloseDetail"
              @click="closeDetail"
            >
              ✕
            </button>
          </div>
        </header>

        <div class="detail-modal-body">
          <nav class="invoice-sections" aria-label="Phần hóa đơn">
            <button type="button" :aria-pressed="billSection === 'summary'" @click="billSection = 'summary'">Hóa đơn chung</button>
            <button v-for="group in itemGroups" :key="group.type" type="button"
              :aria-pressed="billSection === group.type" @click="billSection = group.type">{{ group.title }}</button>
          </nav>
          <section v-for="group in visibleGroups" :key="group.type" class="invoice-line-group">
            <h3>{{ group.title }}</h3>
            <div v-if="group.items.length" class="invoice-line-table">
              <table>
                <thead><tr><th scope="col">Khoản mục</th><th scope="col">SL</th><th scope="col">Đơn giá</th><th scope="col">Thành tiền</th></tr></thead>
                <tbody><tr v-for="item in group.items" :key="item.itemId">
                  <th scope="row">{{ item.name }}</th><td>{{ item.quantity }}</td>
                  <td>{{ money(item.unitPrice) }}</td><td>{{ money(item.totalAmount) }}</td>
                </tr></tbody>
              </table>
            </div>
            <p v-else>Chưa có khoản mục tính phí.</p>
            <p>Cộng trước giảm trừ · <strong>{{ money(group.subtotal) }}</strong></p>
          </section>
          <h3 v-if="billSection === 'summary'">Hóa đơn chung</h3>
          <dl v-if="billSection === 'summary'" class="invoice-amounts">
            <div class="outstanding">
              <dt>Phải thu còn lại</dt>
              <dd>{{ reviewRequired ? (busy ? 'Đang đối chiếu' : 'Cần đối chiếu lại') : money(invoice.remainingAmount) }}</dd>
            </div>
            <div>
              <dt>Tổng trước giảm trừ</dt>
              <dd>{{ money(invoice.totalAmount) }}</dd>
            </div>
            <div v-if="invoice.discountAmount">
              <dt>Giảm giá</dt>
              <dd>{{ money(invoice.discountAmount) }}</dd>
            </div>
            <div>
              <dt>Đã thanh toán</dt>
              <dd>{{ money(invoice.paidAmount) }}</dd>
            </div>
            <div v-for="group in itemGroups" :key="group.type">
              <dt>{{ group.title }} · trước giảm trừ</dt>
              <dd>{{ money(group.subtotal) }}</dd>
            </div>
          </dl>

          <template v-if="!paymentOpen">
            <div v-if="eligible" class="payment-confirmation">
              <label>
                <input v-model="confirmed" type="checkbox" />
                <span>Tôi đã đối chiếu mã hóa đơn, tên bệnh nhân và số tiền còn phải thu.</span>
              </label>
              <div class="detail-footer-actions">
                <button
                  type="button"
                  class="app-btn app-btn--secondary"
                  :disabled="!canCloseDetail"
                  @click="closeDetail"
                >
                  Đóng
                </button>
                <button
                  type="button"
                  class="app-btn app-btn--primary"
                  :disabled="!confirmed || busy"
                  @click="openPayment"
                >
                  {{ invoice.remainingAmount > 0 ? 'Thanh toán' : 'Xem giao dịch và biên lai' }}
                </button>
              </div>
            </div>
            <div v-else class="detail-ineligible">
              <p class="desk-muted">Hóa đơn này chưa thể mở phần thu tiền.</p>
              <div class="detail-footer-actions">
                <button
                  type="button"
                  class="app-btn app-btn--secondary"
                  :disabled="!canCloseDetail"
                  @click="closeDetail"
                >
                  Đóng
                </button>
              </div>
            </div>
          </template>

          <section v-else class="payment-panel" aria-labelledby="payment-title">
            <header class="payment-heading">
              <div>
                <h3 id="payment-title" ref="paymentHeading" tabindex="-1">Thu tiền và biên lai</h3>
                <p class="desk-muted">Còn phải thu <strong>{{ reviewRequired ? 'Đang đối chiếu' : money(invoice.remainingAmount) }}</strong></p>
              </div>
              <div class="payment-actions">
                <button type="button" class="app-btn app-btn--secondary" :disabled="busy || vnpayOpening" @click="refresh">
                  Đối chiếu lại công nợ
                </button>
                <button
                  type="button"
                  class="app-btn app-btn--secondary"
                  :disabled="!canCloseDetail"
                  @click="startNewLookup"
                >
                  Đóng &amp; tra hóa đơn khác
                </button>
              </div>
            </header>

            <p v-if="!canCloseDetail" class="desk-notice">
              Đang xử lý hoặc cần đối chiếu lại công nợ trước khi đóng hộp thoại.
            </p>
            <p v-if="error" class="desk-error" role="alert">{{ error }}</p>
            <div v-if="lastPayment" class="receipt-summary" aria-label="Biên lai lần thu vừa ghi nhận">
              <strong>Đã ghi nhận giao dịch #{{ lastPayment.id }}</strong>
              <span>Thực thu {{ money(lastPayment.amount) }}</span>
              <span v-if="lastPayment.changeAmount && lastPayment.changeAmount > 0">
                Tiền thối {{ money(lastPayment.changeAmount) }}
              </span>
              <PaymentReceiptModal :invoice-id="invoice.invoiceId" :payment-id="lastPayment.id" />
            </div>
            <div v-if="canCollect" class="payment-methods" role="group" aria-label="Phương thức thanh toán">
              <button
                v-for="method in visiblePaymentMethods"
                :key="method.id"
                type="button"
                class="payment-method-button"
                :aria-pressed="method.id === 'vnpay' ? undefined : paymentMethod === method.id"
                :aria-controls="method.id === 'vnpay' ? undefined : method.id + '-payment-details'"
                :disabled="!canChangeMethod"
                @click="choosePaymentMethod(method.id)"
              >
                {{ method.id === 'vnpay' && vnpayOpening ? 'Đang mở VNPAY…' : method.label }}
              </button>
            </div>

            <div id="cash-payment-details" v-show="!canCollect || paymentMethod === 'cash'">
              <InvoiceCashPayment
                ref="paymentPanel"
                :invoice-id="invoice.invoiceId"
                :remaining-amount="reviewRequired ? 0 : invoice.remainingAmount"
                :status="reviewRequired ? 0 : invoice.status"
                @paid="onPaid"
              />
            </div>
            <div id="installment-payment-details" v-show="canCollect && installmentAvailable && paymentMethod === 'installment'">
              <VnpayInstallmentCheckout
                v-if="canCollect && installmentAvailable && paymentMethod === 'installment'"
                ref="installmentPanel"
                :key="invoice.invoiceId"
                :invoice-id="invoice.invoiceId"
                :invoice-code="invoice.invoiceCode"
                :amount="invoice.remainingAmount"
                :disabled="busy || reviewRequired || !paymentPanel?.canLeave"
                @paid="onPaid"
              />
            </div>
          </section>
        </div>
      </div>
    </dialog>
  </section>
</template>
<script setup lang="ts">
import { groupInvoiceItems } from '@/utils/invoiceItemGroups';
import { computed, nextTick, onUnmounted, ref, watch } from 'vue';
import axios from 'axios';
import { useAuthStore } from '@/stores/auth';
import { invoiceLookupApi, type InvoiceLookupResponse } from '@/services/invoiceLookup';
import InvoiceCashPayment from '@/components/InvoiceCashPayment.vue';
import { vnpay } from '@/services/vnpayPayment';
import VnpayInstallmentCheckout from '@/components/VnpayInstallmentCheckout.vue';
import PaymentReceiptModal from '@/components/PaymentReceiptModal.vue';
import type { CashPaymentResponse } from '@/services/cashPayments';
import InvoiceHistoryPanel from '@/components/InvoiceHistoryPanel.vue';
import { formatVnd } from '@/utils/formatters';
const lastPayment = ref<CashPaymentResponse | null>(null);
const auth = useAuthStore();
const allowed = computed(() => ['ADMIN', 'RECEPTIONIST'].includes(auth.role));
const code = ref('');
const invoice = ref<InvoiceLookupResponse | null>(null);
const confirmed = ref(false);
const paymentOpen = ref(false);
const paymentMethods = [
  { id: 'cash', label: 'Tiền mặt' },
  { id: 'vnpay', label: 'Thanh toán QR VNPAY' },
  { id: 'installment', label: 'Trả góp qua thẻ' },
] as const;
type PaymentMethod = typeof paymentMethods[number]['id'];
const installmentAvailable = ref(false);
let active = true;
let installmentChecked = false;
let installmentCheckPromise: Promise<void> | null = null;
const visiblePaymentMethods = computed(() =>
  paymentMethods.filter(method => method.id !== 'installment' || installmentAvailable.value)
);
const paymentMethod = ref<Exclude<PaymentMethod, 'vnpay'> | null>(null);
const reviewRequired = ref(false);
const busy = ref(false);
const vnpayOpening = ref(false);
const error = ref('');
const lookupSource = ref<'manual' | 'history'>('manual');
const statuses = ['Nháp', 'Chờ thanh toán', 'Thanh toán một phần', 'Đã thanh toán', 'Đã hủy', 'Đã hoàn một phần', 'Đã hoàn toàn bộ'];
const invoiceCodeInput = ref<HTMLInputElement | null>(null);
const paymentPanel = ref<InstanceType<typeof InvoiceCashPayment> | null>(null);
const installmentPanel = ref<InstanceType<typeof VnpayInstallmentCheckout> | null>(null);
const paymentHeading = ref<HTMLHeadingElement | null>(null);
const historyPanel = ref<{ refresh: () => Promise<void> } | null>(null);
let detailDialogEl: HTMLDialogElement | null = null;
let paymentRecorded = false;
const dateTime = new Intl.DateTimeFormat('vi-VN', {
  dateStyle: 'short', timeStyle: 'short', timeZone: 'Asia/Ho_Chi_Minh'
});
const eligible = computed(() => allowed.value && !!invoice.value && [1, 2, 3, 5, 6].includes(invoice.value.status));
const canCollect = computed(() => !!invoice.value && invoice.value.remainingAmount > 0 &&
  [1, 2, 5].includes(invoice.value.status));
const canChangeMethod = computed(() => !busy.value && !vnpayOpening.value && !reviewRequired.value &&
  !!paymentPanel.value?.canLeave && installmentPanel.value?.canLeave !== false);
const canCloseDetail = computed(() => !busy.value && (!paymentOpen.value || canChangeMethod.value));
watch(() => paymentPanel.value?.hasPending, pending => {
  if (pending) paymentMethod.value = 'cash';
});
const billSection = ref('summary');
const itemGroups = computed(() => groupInvoiceItems(invoice.value?.items ?? [])
  .filter(group => group.type !== 'Other' || group.items.length));
const visibleGroups = computed(() => itemGroups.value.filter(group => group.type === billSection.value));
watch(() => invoice.value?.invoiceId, () => { billSection.value = 'summary'; });
const money = formatVnd;
let version = 0;
function statusBadgeClass(value: number) {
  if (value === 3) return 'app-badge--success';
  if (value === 2 || value === 5) return 'app-badge--warning';
  if (value === 4) return 'app-badge--danger';
  return 'app-badge--info';
}
function bindDetailDialog(element: unknown) {
  if (typeof HTMLDialogElement !== 'undefined' && element instanceof HTMLDialogElement) {
    detailDialogEl = element;
    if (!element.open) element.showModal();
  } else if (element === null) {
    detailDialogEl = null;
  }
}
async function selectFromHistory(selectedCode: string) {
  if (!allowed.value || busy.value || paymentOpen.value) return;
  code.value = selectedCode;
  await lookup('history');
}
async function lookup(source: 'manual' | 'history' = 'manual') {
  if (!allowed.value || busy.value || paymentOpen.value) return;
  const activeSource = source === 'history' ? 'history' : 'manual';
  lookupSource.value = activeSource;
  invoice.value = null; confirmed.value = false; error.value = '';
  const normalized = code.value.trim().toUpperCase();
  if (!/^[A-Z0-9-]{1,50}$/.test(normalized)) { error.value = 'Nhập đúng mã hóa đơn, tối đa 50 chữ/số hoặc dấu gạch nối.'; return; }
  code.value = normalized;
  const ticket = ++version; busy.value = true;
  try { const row = await invoiceLookupApi.get(normalized); if (ticket === version) invoice.value = row; }
  catch (cause) {
    if (ticket === version) error.value = axios.isAxiosError(cause) && cause.response?.status === 404
      ? 'Không tìm thấy đúng mã hóa đơn này.' : 'Không thể tra cứu hóa đơn. Thử lại để đối chiếu.';
  } finally { if (ticket === version) busy.value = false; }
}
async function ensureInstallmentAvailability() {
  if (!active || !allowed.value || installmentChecked) return;
  if (installmentCheckPromise) return installmentCheckPromise;
  installmentCheckPromise = (async () => {
    try {
      const [prod, sandbox] = await Promise.all([
        typeof vnpay.installmentEnabled === 'function' ? vnpay.installmentEnabled().catch(() => false) : Promise.resolve(false),
        typeof vnpay.installmentSandboxEnabled === 'function' ? vnpay.installmentSandboxEnabled().catch(() => false) : Promise.resolve(false),
      ]);
      if (active && allowed.value) {
        installmentAvailable.value = Boolean(prod || sandbox);
        installmentChecked = true;
      }
    } finally {
      installmentCheckPromise = null;
    }
  })();
  return installmentCheckPromise;
}
function openPayment() {
  if (!eligible.value || !confirmed.value || busy.value) return;
  paymentMethod.value = null;
  paymentOpen.value = true;
  void ensureInstallmentAvailability();
  void nextTick(() => paymentHeading.value?.focus());
}
async function choosePaymentMethod(method: PaymentMethod) {
  if (!allowed.value || !paymentOpen.value || !canCollect.value || !canChangeMethod.value || !invoice.value) return;
  if (method === 'installment' && !installmentAvailable.value) return;
  error.value = '';
  if (method !== 'vnpay') {
    paymentMethod.value = method;
    return;
  }

  const invoiceId = invoice.value.invoiceId;
  const ticket = ++version;
  paymentMethod.value = null;
  vnpayOpening.value = true;
  try {
    const mode = await vnpay.mode();
    if (ticket !== version) return;
    if (!mode) {
      error.value = 'Thanh toán QR VNPAY chưa được kích hoạt.';
      return;
    }
    const url = await vnpay.checkout(invoiceId, mode);
    if (ticket === version) window.location.assign(url);
  } catch (cause) {
    if (ticket === version) error.value = (axios.isAxiosError(cause) && cause.response?.data?.message) ||
      'Không mở được cổng VNPAY. Vui lòng kiểm tra lại và thử lại.';
  } finally {
    if (ticket === version) vnpayOpening.value = false;
  }
}

function refreshHistoryIfNeeded() {
  if (!paymentRecorded) return;
  paymentRecorded = false;
  void nextTick(() => {
    void historyPanel.value?.refresh();
  });
}
function closeDetail() {
  if (!canCloseDetail.value) return;
  if (paymentOpen.value) {
    startNewLookup();
    return;
  }
  if (busy.value) return;
  detailDialogEl?.close();
  confirmed.value = false;
  invoice.value = null;
  lastPayment.value = null;
  code.value = '';
  error.value = '';
  refreshHistoryIfNeeded();
  if (lookupSource.value === 'manual') {
    void nextTick(() => invoiceCodeInput.value?.focus());
  }
}
function startNewLookup() {
  if (!canCloseDetail.value || !paymentOpen.value) return;
  detailDialogEl?.close();
  paymentOpen.value = false;
  paymentMethod.value = null;
  confirmed.value = false;
  invoice.value = null;
  lastPayment.value = null;
  code.value = '';
  error.value = '';
  refreshHistoryIfNeeded();
  if (lookupSource.value === 'manual') {
    void nextTick(() => invoiceCodeInput.value?.focus());
  }
}
function onDetailDialogCancel(event: Event) {
  if (event.target !== detailDialogEl) return;
  event.preventDefault();
  closeDetail();
}
async function onPaid(payment: CashPaymentResponse) {
  if (!allowed.value || !invoice.value || payment.invoiceId !== invoice.value.invoiceId) return;
  lastPayment.value = payment;
  paymentRecorded = true;
  version++; busy.value = false;
  await refresh();
}
async function refresh() {
  if (!allowed.value || !paymentOpen.value || !invoice.value || busy.value || vnpayOpening.value) return;
  const original = invoice.value; const ticket = ++version; busy.value = true; reviewRequired.value = true; error.value = '';
  try {
    const row = await invoiceLookupApi.get(original.invoiceCode);
    if (ticket !== version) return;
    if (row.invoiceId !== original.invoiceId) throw new Error('Invoice identity changed');
    invoice.value = row; reviewRequired.value = false;
  } catch { if (ticket === version) error.value = 'Chưa đối chiếu được công nợ mới. Không nhận thêm tiền; đối chiếu lại hóa đơn.'; }
  finally { if (ticket === version) busy.value = false; }
}
onUnmounted(() => {
  active = false;
  installmentAvailable.value = false;
  installmentChecked = false;
  installmentCheckPromise = null;
  version++;
  detailDialogEl?.close();
  detailDialogEl = null;
  paymentRecorded = false;
  lastPayment.value = null;
  invoice.value = null;
  code.value = '';
  confirmed.value = false;
  paymentOpen.value = false;
  reviewRequired.value = false;
  error.value = '';
});
</script>
<style scoped>
.invoice-desk {
  width: 100%;
  max-width: none;
  container-type: inline-size;
  color: #172b42;
}

.desk-heading {
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  align-items: baseline;
  gap: 0.45rem 1.5rem;
  margin-bottom: 1.15rem;
  padding: 1rem 1.25rem;
  background: linear-gradient(135deg, #f0f7ff 0%, #ffffff 100%);
  border: 1px solid #dbe5ed;
  border-radius: 14px;
}

.desk-heading h1 { margin: 0; font-size: clamp(1.35rem, 2.4vw, 1.85rem); line-height: 1.2; color: #0f2d59; }
.desk-heading p { margin: 0; color: #51647a; font-size: 0.92rem; }

.desk-panel {
  display: grid;
  gap: 0.85rem;
  min-width: 0;
  padding: clamp(0.9rem, 2.2cqw, 1.25rem);
  border: 1px solid #dbe5ed;
  border-radius: 14px;
  background: #fff;
}

.desk-panel h2,
.desk-panel p { margin: 0; }
.desk-panel h2 { font-size: 1.12rem; line-height: 1.3; color: #102e56; }
.desk-muted { color: #51647a; font-size: 0.88rem; }
.quick-lookup-panel form { display: grid; gap: 0.45rem; }
.quick-lookup-panel label { font-size: 0.86rem; font-weight: 650; color: #243b53; }
.lookup-controls { display: flex; flex-wrap: wrap; gap: 0.45rem; }
.lookup-controls input { flex: 1 1 9rem; min-width: 0; max-width: 100%; min-height: 44px; }
.desk-panel .app-btn { min-height: 44px; white-space: normal; text-align: center; }

.desk-status {
  padding: 0.7rem 0.9rem;
  border: 1px solid #bfdbfe;
  border-radius: 9px;
  background: #f0f7ff;
  color: #075985;
  font-size: 0.9rem;
}

.desk-notice {
  margin: 0;
  padding: 0.65rem 0.85rem;
  border: 1px solid #fed7aa;
  border-radius: 9px;
  background: #fff7ed;
  color: #9a3412;
  font-size: 0.86rem;
}

.desk-error,
.receipt-summary { border-radius: 9px; padding: 0.7rem 0.9rem; }
.desk-error { background: #fff0ed; border: 1px solid #fecaca; color: #8d2624; }
.receipt-summary { display: flex; flex-wrap: wrap; align-items: center; gap: 0.65rem; background: #edf8ef; color: #1d5733; }
.invoice-line-group { margin-block: 0 1rem; padding: .85rem 1rem; border: 1px solid #dbe4ed; border-radius: .65rem; }
.invoice-line-group ul { padding-inline-start: 1.2rem; margin-block: .4rem; }
.invoice-sections { display: flex; flex-wrap: wrap; gap: .45rem; padding: .4rem; background: #edf3f8; border-radius: .75rem; margin-bottom: 1rem; }
.invoice-sections button { padding: .65rem .85rem; background: transparent; border: 1px solid transparent; border-radius: .55rem; color: #29445f; font-weight: 650; cursor: pointer; }
.invoice-sections button[aria-pressed="true"] { background: white; border-color: #b6cce1; color: #14477d; }
.invoice-line-table { overflow: auto; margin-block: .65rem; }
.invoice-line-table table { width: 100%; border-collapse: collapse; }
.invoice-line-table th, .invoice-line-table td { padding: .55rem; text-align: left; border-bottom: 1px solid #dbe4ed; }
.invoice-line-table td { white-space: nowrap; text-align: right; }
.payment-panel .payment-heading { padding: .9rem; border-radius: .75rem; background: #eaf4fc; }
.payment-panel .payment-heading p { margin: .3rem 0 0; }
.payment-methods { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: .55rem; }
.payment-method-button {
  min-height: 44px;
  padding: .55rem;
  border: 1px solid #c8d9e8;
  border-radius: .6rem;
  background: #fff;
  color: #183750;
  font: inherit;
  font-weight: 700;
  cursor: pointer;
}
.payment-method-button:hover:not(:disabled) { border-color: #1857b6; }
.payment-method-button[aria-pressed="true"] { border-color: #1857b6; background: #eaf4ff; color: #124583; }
.payment-method-button:disabled { opacity: .6; cursor: not-allowed; }

.invoice-detail-dialog {
  box-sizing: border-box;
  width: min(940px, calc(100% - 1.5rem));
  max-width: 100%;
  max-height: calc(100dvh - 1.5rem);
  margin: auto;
  padding: 0;
  border: 1px solid #dbe5ed;
  border-radius: 16px;
  background: #fff;
  color: #172b42;
  box-shadow: 0 24px 70px rgba(15, 28, 45, 0.28);
  overflow: hidden;
}

.invoice-detail-dialog:modal {
  overscroll-behavior: contain;
}

.invoice-detail-dialog::backdrop {
  background: rgba(15, 28, 45, 0.52);
  backdrop-filter: blur(3px);
  overflow: hidden;
  overscroll-behavior: contain;
}

.detail-modal-shell {
  display: flex;
  flex-direction: column;
  max-height: calc(100dvh - 1.5rem);
  min-width: 0;
}

.detail-modal-header {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  flex-wrap: wrap;
  gap: 0.75rem;
  padding: clamp(0.9rem, 2.5vw, 1.25rem);
  border-bottom: 1px solid #e4ecf2;
  background: #f8fafc;
}

.detail-modal-title-group {
  display: grid;
  gap: 0.2rem;
  min-width: 0;
  flex: 1 1 14rem;
  overflow-wrap: anywhere;
}

.detail-modal-title-group h2,
.detail-modal-title-group p { margin: 0; }
.detail-modal-title-group h2 { font-size: clamp(1.15rem, 2.5vw, 1.4rem); line-height: 1.25; color: #102e56; }

.detail-modal-header-actions {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 0.6rem;
}

.detail-close-btn {
  flex: 0 0 44px;
  min-width: 44px;
  min-height: 44px;
  border: 1px solid #cbd5e1;
  border-radius: 9px;
  background: #fff;
  color: #172b42;
  font-size: 1.05rem;
  font-weight: 700;
  cursor: pointer;
}

.detail-close-btn:hover:not(:disabled) { background: #f1f5f9; }
.detail-close-btn:focus-visible { outline: 3px solid rgba(2, 132, 199, 0.35); outline-offset: 2px; }
.detail-close-btn:disabled { opacity: 0.5; cursor: not-allowed; }

.detail-modal-body {
  display: grid;
  gap: 1rem;
  min-width: 0;
  padding: clamp(0.9rem, 2.5vw, 1.25rem);
  overflow-y: auto;
  overscroll-behavior: contain;
  container-type: inline-size;
}

.detail-modal-body .app-btn {
  min-height: 44px;
  white-space: normal;
  text-align: center;
}

.invoice-amounts { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 0.55rem; margin: 0; }
.invoice-amounts > div { padding: 0.8rem; background: #f1f5f9; border-radius: 9px; min-width: 0; }
.invoice-amounts dt { font-size: 0.82rem; color: #3f546b; }
.invoice-amounts dd { margin: 0.28rem 0 0; font-weight: 750; font-variant-numeric: tabular-nums; overflow-wrap: anywhere; }
.invoice-amounts .outstanding { grid-column: 1 / -1; color: #064e52; background: #e3f3f1; }
.outstanding dd { font-size: clamp(1.2rem, 4cqw, 1.75rem); }

.payment-confirmation,
.detail-ineligible {
  display: grid;
  gap: 0.9rem;
  padding-top: 0.25rem;
}

.payment-confirmation label { display: flex; align-items: flex-start; gap: 0.6rem; cursor: pointer; }
.payment-confirmation input { margin-top: 0.2rem; width: 1.1rem; height: 1.1rem; flex: none; }

.detail-footer-actions {
  display: flex;
  justify-content: flex-end;
  flex-wrap: wrap;
  gap: 0.6rem;
}

.payment-panel {
  display: grid;
  gap: 0.9rem;
  padding-top: 0.9rem;
  border-top: 1px solid #e4ecf2;
  min-width: 0;
}

.payment-heading {
  display: flex;
  justify-content: space-between;
  align-items: center;
  flex-wrap: wrap;
  gap: 0.65rem;
}

.payment-heading h3 { margin: 0; font-size: 1.12rem; color: #102e56; }
.payment-actions { display: flex; flex-wrap: wrap; gap: 0.45rem; }

@container (min-width: 540px) {
  .invoice-amounts { grid-template-columns: minmax(0, 1.35fr) repeat(2, minmax(0, 1fr)); }
  .invoice-amounts .outstanding { grid-column: auto; }
}

@container (max-width: 360px) {
  .invoice-amounts { grid-template-columns: 1fr; }
  .detail-footer-actions,
  .payment-actions { flex-direction: column; align-items: stretch; }
}

</style>
