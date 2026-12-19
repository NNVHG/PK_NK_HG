<template>
  <main class="dispensing-page" aria-labelledby="dispensing-title">
    <h1 id="dispensing-title">Phát thuốc</h1>
    <form class="filters-card" aria-label="Tra cứu và lọc hóa đơn" @submit.prevent="lookup(code)">
      <div class="filters-search">
        <label for="dispensing-invoice">Mã hóa đơn</label>
        <div class="filters-search-controls">
          <div class="filters-input-wrap">
            <input id="dispensing-invoice" v-model.trim="code" class="app-input" type="search"
              maxlength="50" autocomplete="off" autocapitalize="characters" placeholder="Nhập mã trên biên lai"
              :disabled="busy || handover?.isSaving" required />
          </div>
          <button type="submit" class="app-btn app-btn--primary" :disabled="!allowed || busy || handover?.isSaving">
            {{ busy ? 'Đang tra cứu…' : 'Tra đơn thuốc' }}
          </button>
          <button type="button" class="app-btn app-btn--secondary" :disabled="!allowed || busy"
            @click="scannerOpen = true">Quét QR đơn thuốc</button>
        </div>
      </div>

      <div class="filters-date">
        <label for="dispensing-date">Ngày lập hóa đơn</label>
        <DateFilterPicker v-model="invoiceDate" input-id="dispensing-date" label="Ngày lập hóa đơn" :disabled="!allowed" />
      </div>
      <p v-if="error" class="filters-error" role="alert">{{ error }}</p>
    </form>
    <PageTransitionLoader :visible="busy || groups.some(group => group.busy)" label="Đang tải hóa đơn" />
    <div class="invoice-columns">
      <section v-for="(group, index) in groups" :key="group.title" class="dispensing-card" :aria-label="group.title">
        <h2>{{ group.title }}</h2>
        <p v-if="group.busy" role="status">Đang tải hóa đơn…</p>
        <p v-else-if="group.error" role="alert">{{ group.error }}</p>
        <p v-else-if="!group.rows.length">{{ invoiceDate ? 'Không có hóa đơn trong ngày đã chọn.' : 'Chưa có hóa đơn trong nhóm này.' }}</p>
        <ul v-else class="dispensing-list">
          <li v-for="row in group.rows" :key="row.invoiceId" class="dispensing-entry">
            <div class="entry-info">
              <div class="entry-summary">
                <strong>{{ row.patientName }}</strong>
                <p v-if="index === 1" class="entry-due">Còn phải thu <strong>{{ money(row.remainingAmount) }}</strong></p>
              </div>
              <p class="entry-meta">
                <span>{{ row.invoiceCode }}</span><span>{{ row.prescriptionCode }}</span>
                <time v-if="row.createdAt" :datetime="row.createdAt">{{ dateTime.format(new Date(row.createdAt)) }}</time>
              </p>
            </div>
            <div class="entry-actions">
              <span class="dispense-badge" :class="{ 'dispense-badge--done': row.dispensedAt }">
                {{ row.dispensedAt ? 'Đã phát thuốc' : 'Chưa phát thuốc' }}
              </span>
              <button type="button" class="app-btn app-btn--secondary entry-open" :disabled="busy" @click="lookup(row.invoiceCode)">Mở đơn</button>
            </div>
            <ul v-if="row.medicines?.length" class="entry-medicines" aria-label="Thuốc trong đơn">
              <li v-for="medicine in row.medicines" :key="medicine.id">
                <span>{{ medicine.name }} {{ medicine.strength }}</span>
                <strong>{{ medicine.quantity }} {{ medicine.unit }}</strong>
              </li>
            </ul>
            <p v-else class="entry-medicines-empty">Chưa có thông tin thuốc.</p>
          </li>
        </ul>
        <div v-if="group.error || group.totalPages > 1" class="dispensing-search">
          <button v-if="group.error" type="button" class="app-btn app-btn--secondary" @click="loadGroup(index, group.page)">Tải lại</button>
          <template v-else>
            <button type="button" class="app-btn app-btn--secondary" :disabled="group.busy || group.page <= 1" @click="loadGroup(index, group.page - 1)">Trang trước</button>
            <button type="button" class="app-btn app-btn--secondary" :disabled="group.busy || group.page >= group.totalPages" @click="loadGroup(index, group.page + 1)">Trang sau</button>
            <span>Trang {{ group.page }}/{{ group.totalPages }}</span>
          </template>
        </div>
      </section>
    </div>
    <CameraCccdScanner :is-open="scannerOpen" :parse-code="parsePrescriptionQr"
      @close="scannerOpen = false" @decoded-code="openScanned" />
    <dialog ref="dialog" class="dispensing-dialog" aria-labelledby="dispensing-detail-title" @cancel.prevent="closeDetail()">
      <template v-if="invoice">
        <header class="detail-header">
          <div class="detail-patient">
            <h2 id="dispensing-detail-title">{{ invoice.patientName }}</h2>
            <p>{{ invoice.patientCode }} · {{ invoice.invoiceCode }}</p>
          </div>
          <span class="payment-badge" :class="{ 'payment-badge--paid': medicineReady }">
            {{ medicineReady ? 'Đã thanh toán đủ' : invoice.paidAmount > 0 && invoice.remainingAmount > 0
              ? 'Còn phải thu ' + money(invoice.remainingAmount) : 'Chưa đủ điều kiện thanh toán' }}
          </span>
          <button type="button" class="app-btn app-btn--secondary close-detail" autofocus
            :disabled="handover?.isSaving" @click="closeDetail()">Đóng</button>
        </header>

        <div class="detail-content" :class="{ 'detail-content--split': medicineReady && !!prescription }">
          <section class="rx-sheet" aria-labelledby="dispensing-rx-title" :aria-busy="prescriptionBusy">
            <header class="rx-header">
              <h3 id="dispensing-rx-title">Đơn thuốc điện tử</h3>
              <span v-if="prescription" class="rx-code">{{ prescription.prescriptionCode }}</span>
            </header>
            <div v-if="prescriptionBusy" class="rx-state">
              <PageTransitionLoader visible embedded label="Đang tải đơn thuốc" />
            </div>
            <div v-else-if="prescriptionError" class="rx-state">
              <p role="alert">{{ prescriptionError }}</p>
              <button type="button" class="app-btn app-btn--secondary" @click="loadPrescription">Thử lại</button>
            </div>
            <template v-else-if="prescription">
              <dl class="rx-meta">
                <div><dt>Ngày kê</dt><dd>{{ dateTime.format(new Date(prescription.createdAt)) }}</dd></div>
                <div v-if="prescription.revisitDate">
                  <dt>Hẹn tái khám</dt><dd>{{ prescription.revisitDate.split('-').reverse().join('/') }}</dd>
                </div>
                <div v-if="prescription.diagnosis" class="rx-diagnosis">
                  <dt>Chẩn đoán</dt><dd>{{ prescription.diagnosis }}</dd>
                </div>
              </dl>
              <ol class="rx-items">
                <li v-for="drug in prescription.items" :key="drug.id">
                  <div class="rx-item-title">
                    <strong>{{ drug.medicineName }} {{ drug.strength }}</strong>
                    <span>{{ drug.quantity }} {{ drug.unit }}</span>
                  </div>
                  <p>{{ drug.usageInstructions }}<template v-if="drug.treatmentDays"> · {{ drug.treatmentDays }} ngày</template></p>
                </li>
              </ol>
              <div v-if="prescription.doctorAdvice" class="rx-advice">
                <h4>Lời dặn của nha sĩ</h4>
                <p>{{ prescription.doctorAdvice }}</p>
              </div>
              <p v-if="!medicineReady" class="payment-notice">Hóa đơn cần đủ điều kiện thanh toán để cấp phát thuốc.</p>
            </template>
            <p v-else class="rx-state">Hóa đơn này không có đơn thuốc còn hiệu lực.</p>
          </section>
          <PrescriptionHandover v-if="medicineReady && prescription" ref="handover"
            :visit-id="prescription.visitId" :prescription-id="prescription.id"
            :prescription-version="prescription.version" :blocked="false" auto-refresh @changed="refreshLists" />
        </div>
      </template>
    </dialog>
  </main>
</template>

<script setup lang="ts">
import DateFilterPicker from '@/components/DateFilterPicker.vue';
import { computed, nextTick, onUnmounted, reactive, ref, watch } from 'vue';
import { onBeforeRouteLeave } from 'vue-router';
import axios from 'axios';
import PrescriptionHandover from '@/components/PrescriptionHandover.vue';
import PageTransitionLoader from '@/components/PageTransitionLoader.vue';
import CameraCccdScanner from '@/components/CameraCccdScanner.vue';
import { invoiceLookupApi, type DispensingInvoiceRow, type InvoiceLookupResponse } from '@/services/invoiceLookup';
import { prescriptionsService, type Prescription } from '@/services/prescriptions';
import { useAuthStore } from '@/stores/auth';
import { formatVnd } from '@/utils/formatters';

const auth = useAuthStore();
const allowed = computed(() => ['ADMIN', 'RECEPTIONIST'].includes(auth.role));
const code = ref('');
const invoiceDate = ref('');
const invoice = ref<InvoiceLookupResponse | null>(null);
const prescription = ref<Prescription | null>(null);
const prescriptionBusy = ref(false);
const prescriptionError = ref('');
const dateTime = new Intl.DateTimeFormat('vi-VN', { dateStyle: 'short', timeZone: 'Asia/Ho_Chi_Minh' });
const handover = ref<InstanceType<typeof PrescriptionHandover> | null>(null);
const dialog = ref<HTMLDialogElement | null>(null);
const scannerOpen = ref(false);
const busy = ref(false);
const error = ref('');
let version = 0;
let listVersion = 0;
const groups = reactive(['Đã thanh toán đủ', 'Thanh toán một phần'].map(title => ({
  title, rows: [] as DispensingInvoiceRow[], busy: false, error: '', page: 1, totalPages: 0
})));
const money = formatVnd;
const medicineReady = computed(() => allowed.value && invoice.value?.remainingAmount === 0 &&
  [3, 5].includes(invoice.value.status));

async function loadGroup(index: number, page: number) {
  const group = groups[index];
  if (!group || !allowed.value || group.busy) return;
  const ticket = listVersion;
  group.busy = true;
  group.error = '';
  try {
    const data = await invoiceLookupApi.listForDispensing(index === 1, page, invoiceDate.value);
    if (ticket !== listVersion) return;
    group.rows = data.items;
    group.totalPages = data.totalPages;
    group.page = data.page;
  } catch {
    if (ticket === listVersion) group.error = 'Không tải được danh sách hóa đơn.';
  } finally {
    if (ticket === listVersion) group.busy = false;
  }
}

function refreshLists() {
  for (const [index, group] of groups.entries()) void loadGroup(index, group.page);
}

function reloadFromFirstPage() {
  listVersion++;
  for (const group of groups) Object.assign(group, { rows: [], busy: false, page: 1, totalPages: 0, error: '' });
  refreshLists();
}

function parsePrescriptionQr(raw: string) {
  try {
    const url = new URL(raw.trim(), window.location.origin);
    if (!['http:', 'https:'].includes(url.protocol) || url.username || url.password || url.search || url.hash) return null;
    return /^\/portal\/prescriptions\/(RX-[0-9]{8}-[0-9]{4,9})$/.exec(url.pathname)?.[1] ?? null;
  } catch { return null; }
}

function openScanned(prescriptionCode: string) {
  scannerOpen.value = false;
  void lookup(prescriptionCode, true);
}

function closeDetail(force = false) {
  if (!force && handover.value?.isSaving) return;
  version++;
  dialog.value?.close();
  invoice.value = null;
  prescription.value = null;
  prescriptionBusy.value = false;
  prescriptionError.value = '';
}

async function loadPrescription() {
  const currentInvoice = invoice.value;
  const reference = currentInvoice?.prescription;
  if (!allowed.value || !currentInvoice || !reference || prescriptionBusy.value) return;

  const request = version;
  prescriptionBusy.value = true;
  prescriptionError.value = '';
  try {
    const { prescription: saved } = await prescriptionsService.context(reference.visitId);
    if (request !== version) return;
    if (!saved || saved.isCancelled || saved.id !== reference.id || saved.visitId !== reference.visitId ||
      saved.invoiceId !== currentInvoice.invoiceId || !saved.items?.length) {
      prescriptionError.value = 'Không tìm thấy đơn thuốc còn hiệu lực khớp với hóa đơn này.';
      return;
    }
    prescription.value = saved;
  } catch {
    if (request === version) prescriptionError.value = 'Không tải được đơn thuốc điện tử.';
  } finally {
    if (request === version) prescriptionBusy.value = false;
  }
}

async function lookup(value: string, prescription = false) {
  if (!allowed.value || busy.value || handover.value?.isSaving || !value) return;
  const request = ++version;
  invoice.value = null;
  error.value = '';
  busy.value = true;
  try {
    const result = await (prescription ? invoiceLookupApi.byPrescription(value) : invoiceLookupApi.get(value));
    if (request !== version) return;
    invoice.value = result;
    void loadPrescription();
    await nextTick();
    if (request === version && dialog.value && !dialog.value.open) dialog.value.showModal();
  } catch (cause) {
    if (request === version) error.value = axios.isAxiosError(cause) && cause.response?.status === 404
      ? (prescription ? 'Không tìm thấy hóa đơn gắn với đơn thuốc này.' : 'Không tìm thấy hóa đơn theo mã này.')
      : 'Không thể tra hóa đơn. Vui lòng thử lại.';
  } finally {
    if (request === version) busy.value = false;
  }
}

watch(() => `${auth.user?.userId ?? ''}:${auth.role ?? ''}`, () => {
  closeDetail(true);
  scannerOpen.value = false;
  code.value = error.value = '';
  busy.value = false;
  if (invoiceDate.value) {
    invoiceDate.value = '';
  } else {
    reloadFromFirstPage();
  }
}, { immediate: true });
watch(invoiceDate, reloadFromFirstPage);
onBeforeRouteLeave(() => !handover.value?.isSaving);
onUnmounted(() => { version++; listVersion++; });
</script>

<style scoped src="../assets/desk-filters.css"></style>

<style scoped>
.dispensing-page {
  container-type: inline-size;
  display: grid;
  gap: 1.25rem;
  width: 100%;
  max-width: 92rem;
  margin-inline: auto;
  color: #183750;
}

.dispensing-page h1 { margin: 0; }

.dispensing-card {
  display: grid;
  gap: .75rem;
  min-width: 0;
  padding: clamp(.85rem, 2vw, 1.25rem);
  background: #fff;
  border: 1px solid #dbe6ef;
  border-radius: .9rem;
}

.dispensing-card h2, .dispensing-card p { margin: 0; }
.dispensing-card h2 { font-size: 1.15rem; }
.dispensing-card [role="alert"], .rx-state [role="alert"] { color: #9a2525; }
.dispensing-search { display: flex; flex-wrap: wrap; align-items: center; gap: .6rem; }

.invoice-columns {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 1.25rem;
  align-items: stretch;
}

.invoice-columns > section { align-content: start; border-top: 4px solid #23816a; }
.invoice-columns > section + section { border-top-color: #c58a29; }
.dispensing-list { list-style: none; display: grid; padding: 0; margin: 0; }

.dispensing-entry {
  display: grid;
  grid-template-columns: minmax(0, 1fr) auto;
  gap: .3rem .65rem;
  padding: .55rem 0;
  border-top: 1px solid #e2eaf2;
  overflow-wrap: anywhere;
}
.entry-summary, .entry-meta, .entry-actions {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: .1rem .55rem;
}
.entry-summary > strong { font-size: .93rem; }
.entry-meta, .entry-due, .entry-medicines-empty { font-size: .79rem; color: #475d70; }
.entry-meta > * + *::before { content: '·'; margin-inline-end: .45rem; color: #638199; }
.entry-actions { justify-content: flex-end; align-self: start; gap: .35rem; }
.entry-open { min-height: 36px; padding: .3rem .55rem; font-size: .82rem; white-space: nowrap; }

.dispense-badge {
  display: inline-flex;
  align-items: center;
  gap: .3rem;
  padding: .2rem .5rem;
  border: 1px solid #ecd39d;
  border-radius: 1rem;
  background: #fff1d5;
  color: #70450c;
  font-weight: 700;
  font-size: .78rem;
  white-space: nowrap;
}
.dispense-badge::before { content: ''; width: .35rem; height: .35rem; border-radius: 50%; background: currentColor; }
.dispense-badge--done { background: #e2f4ec; color: #166345; border-color: #b5dfc9; }

.entry-medicines {
  grid-column: 1 / -1;
  display: flex;
  flex-wrap: wrap;
  gap: .25rem .4rem;
  list-style: none;
  margin: 0;
  padding: 0;
  font-size: .82rem;
}
.entry-medicines li {
  min-width: 0;
  max-width: 100%;
  padding: .13rem .45rem;
  border-radius: .35rem;
  background: #f2f6fa;
}
.entry-medicines li strong { margin-inline-start: .3rem; color: #174e68; white-space: nowrap; }
.entry-medicines-empty { grid-column: 1 / -1; }

@container (max-width: 960px) {
  .entry-actions { flex-direction: column; align-items: flex-end; }
}

@container (max-width: 760px) {
  .invoice-columns { grid-template-columns: 1fr; }
}

@media (max-width: 1100px) {
  .entry-actions { flex-direction: column; align-items: flex-end; }
}

.dispensing-dialog {
  position: fixed;
  inset: 0;
  margin: auto;
  width: min(calc(100% - 2rem), 74rem);
  max-height: calc(100dvh - 2rem);
  padding: 0;
  overflow: auto;
  overscroll-behavior: contain;
  background: #f3f7fb;
  border: 1px solid #d3e1ed;
  border-radius: 1rem;
  box-shadow: 0 24px 72px #10294055;
  color: #183750;
}
.dispensing-dialog::backdrop { background: #142b4299; }

.detail-header {
  position: sticky;
  top: 0;
  z-index: 1;
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: .6rem 1rem;
  padding: clamp(1rem, 2.2vw, 1.5rem);
  background: #fff;
  border-bottom: 1px solid #dbe6ef;
}
.detail-patient { flex: 1 1 14rem; min-width: 0; overflow-wrap: anywhere; }
.detail-patient h2 { margin: 0; font-size: clamp(1.15rem, 2.6vw, 1.5rem); }
.detail-patient p { margin: .25rem 0 0; font-size: .9rem; color: #475d70; }
.payment-badge {
  display: inline-flex;
  padding: .35rem .65rem;
  border-radius: .5rem;
  background: #fff1d5;
  color: #70450c;
  font-weight: 650;
  font-size: .85rem;
}
.payment-badge--paid { background: #e2f4ec; color: #166345; }

.detail-content { display: grid; gap: 1rem; padding: clamp(.8rem, 2.2vw, 1.5rem); }
.detail-content--split { grid-template-columns: minmax(0, 1.25fr) minmax(0, 1fr); align-items: start; }
.detail-content > * { min-width: 0; overflow-wrap: anywhere; }

.rx-sheet { overflow: hidden; background: white; border: 1px solid #dbe6ef; border-radius: .9rem; }
.rx-header, .rx-item-title { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: .45rem .8rem; }
.rx-header { padding: .95rem 1.15rem; background: #eaf3fb; }
.rx-header h3, .rx-advice h4 { margin: 0; }
.rx-code { font-size: .85rem; font-weight: 650; }
.rx-state { padding: 1rem 1.15rem; }
.rx-state p { margin: 0 0 .7rem; }

.rx-meta {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 9rem), 1fr));
  gap: .65rem 1rem;
  margin: 0;
  padding: 1rem 1.15rem;
}
.rx-meta dt { font-size: .8rem; color: #475d70; }
.rx-meta dd { margin: .12rem 0 0; font-weight: 580; }
.rx-diagnosis { grid-column: 1 / -1; }
.rx-items { margin: 0; padding: 0 1.15rem 0 2.55rem; }
.rx-items li { padding: .75rem 0; border-top: 1px solid #e0e8ef; }
.rx-items li::marker { color: #53728b; font-weight: 650; }
.rx-item-title span { font-weight: 650; color: #1f6175; }
.rx-items p, .rx-advice p { margin: .25rem 0 0; white-space: pre-line; color: #415d70; }
.rx-advice, .payment-notice { margin: .75rem 1.15rem 1.15rem; padding: .7rem .85rem; border-radius: .55rem; background: #f1f6fa; }

@media (max-width: 820px) {
  .detail-content--split { grid-template-columns: 1fr; }
}

@media (max-width: 760px) {
  .invoice-columns { grid-template-columns: 1fr; }
  .dispensing-dialog { width: calc(100% - 1rem); max-height: calc(100dvh - 1rem); }
  .detail-patient { flex-basis: calc(100% - 6rem); }
  .detail-header .payment-badge { order: 1; }
}
</style>
