<template>
  <button type="button" class="receipt-trigger" :disabled="busy" @click="open">Xem / in biên lai #{{ paymentId }}</button>
  <dialog ref="dialog" class="receipt-dialog" :aria-label="'Biên lai giao dịch ' + paymentId" @close="cleanup" @cancel="cleanup">
    <div class="receipt-controls">
      <div class="receipt-toolbar">
        <div><h2>Xem trước biên lai</h2><p>Khổ K80 · Giao dịch #{{ paymentId }}</p></div>
        <div class="receipt-actions">
          <button type="button" @click="close">Đóng</button>
          <button v-if="receipt" ref="printButton" type="button" class="receipt-print-button" :disabled="busy || printing" @click="print">{{ receipt.printCount ? 'In lại biên lai K80' : 'In biên lai K80' }}</button>
        </div>
      </div>
      <p v-if="busy" role="status">Đang xử lý biên lai…</p>
      <p v-if="error" role="alert">{{ error }}</p>
      <button v-if="!receipt && !busy" @click="load">Tải lại biên lai</button>
      <p v-if="receipt && (!receipt.clinicAddress || !receipt.clinicPhone)" role="alert">Chưa cấu hình đủ địa chỉ/hotline phòng khám.</p>
      <p v-if="receipt?.items.some(item => !item.itemType)" role="alert">Máy chủ chưa trả loại cho một số khoản mục. Các dòng đó nằm trong phần Khoản khác.</p>
      <p>Lượt in là yêu cầu mở hộp thoại in, kể cả khi bạn hủy hoặc máy in lỗi. Tải lại để đối chiếu nếu kết quả chưa rõ.</p>
    </div>
    <Teleport to="body" :disabled="!printing">
    <article v-if="receipt" class="payment-receipt" :class="{ 'payment-receipt--printing': printing }" aria-label="Biên lai K80">
      <header>
        <svg xmlns="http://www.w3.org/2000/svg" width="36" height="36" viewBox="0 0 128 128" class="receipt-logo" role="img" aria-label="Logo Nha khoa Hoàng Gia"><g transform="translate(4 0) scale(1.2)"><path fill="#1857B6" d="M20 34 C27 27 36 27 49 31 C62 27 72 26 80 34 C93 46 82 69 77 81 C71 98 66 104 59 96 C55 91 57 73 50 73 C43 73 45 91 41 96 C34 104 29 96 23 81 C18 67 7 47 20 34 Z"/><path fill="#E5B95E" d="M24 24 L21 9 L39 16 L50 5 L61 16 L79 9 L76 24 Z"/><path d="M30 28 H70" stroke="#E5B95E" stroke-width="4" stroke-linecap="round"/><path d="M37 49 Q50 60 63 49" fill="none" stroke="#FFFFFF" stroke-width="5.6" stroke-linecap="round"/></g></svg>
        <h2>{{ receipt.clinicName }}</h2><p v-if="receipt.clinicAddress">{{ receipt.clinicAddress }}</p><p v-if="receipt.clinicPhone">Hotline: {{ receipt.clinicPhone }}</p>
      </header>
      <h3>BIÊN LAI THU TIỀN</h3>
      <p v-if="receipt.printNumber > 1"><strong>[BẢN IN LẠI - LẦN {{ receipt.printNumber }}]</strong><br />Thời gian in lại: {{ date(receipt.printedAt) }}</p>
      <p v-if="receipt.source === 'Simulation'"><strong>MÔ PHỎNG — KHÔNG CÓ TIỀN NGÂN HÀNG THỰC</strong></p>
      <p>Hóa đơn: {{ receipt.invoiceCode }} · Giao dịch #{{ receipt.paymentId }}</p>
      <p>Ngày thu: {{ date(receipt.paidAt) }}<br />Thu ngân: {{ receipt.cashierName }}</p>
      <p>Bệnh nhân: {{ receipt.patientName }}<br />Mã: {{ receipt.patientCode }} · Năm sinh: {{ receipt.birthYear }}</p>
      <p>Chi tiết và tổng hóa đơn bên dưới là phần còn lại hiện tại sau điều chỉnh; khoản thu kỳ này giữ nguyên.</p>
      <section v-for="group in itemGroups" :key="group.type" class="receipt-item-group">
        <h4 class="receipt-group-title">{{ group.title }}</h4>
        <table><thead><tr><th>Khoản mục</th><th>SL</th><th>Đơn giá</th><th>Thành tiền</th></tr></thead>
        <tbody>
          <tr v-for="(item, index) in group.items" :key="index"><td>{{ item.name }}</td><td>{{ item.quantity }}</td><td>{{ money(item.unitPrice) }}</td><td>{{ money(item.totalAmount) }}</td></tr>
          <tr><th scope="row" colspan="3">Cộng nhóm</th><td>{{ money(group.subtotal) }}</td></tr>
        </tbody>
        </table>
      </section>
      <h4 class="receipt-group-title">Hóa đơn chung</h4>
      <p>Tổng giá niêm yết: {{ money(receipt.subTotalAmount) }}<br />Giảm giá: {{ money(receipt.discountAmount) }}<br />Phải thanh toán: {{ money(receipt.finalAmount) }}<br />Phương thức: {{ receipt.paymentMethod === 'Cash' ? 'Tiền mặt' : receipt.paymentMethod === 'VNPAY' ? 'VNPAY' : 'Chuyển khoản VietQR' }}</p>
      <p><strong>Thu kỳ này: {{ money(receipt.amount) }}</strong><template v-if="receipt.paymentMethod !== 'VNPAY'"><br />{{ receipt.paymentMethod === 'Cash' ? 'Khách đưa' : 'Ngân hàng nhận' }}: {{ money(receipt.amountTendered) }}<br />{{ receipt.paymentMethod === 'Cash' ? 'Tiền thối' : 'Chuyển dư cần đối soát' }}: {{ money(receipt.changeAmount) }}</template></p>
      <p v-if="receipt.paymentMethod === 'VNPAY' && receipt.transactionReference">Mã giao dịch VNPAY: {{ receipt.transactionReference }}</p>
      <p>Tổng đã thu hiện tại: {{ money(receipt.paidAmount) }}<br /><strong>Còn nợ: {{ money(receipt.remainingAmount) }}</strong></p>
      <p v-if="receipt.note">{{ receipt.note }}</p>
      <svg v-if="barcode" :viewBox="`0 0 ${barcode.width} 40`" class="receipt-barcode" role="img" :aria-label="`Mã tra cứu hóa đơn ${receipt.invoiceCode}`" shape-rendering="crispEdges">
        <rect :width="barcode.width" height="40" fill="white" />
        <rect v-for="(bar, index) in barcode.bars" :key="index" :x="bar.x" :width="bar.width" height="40" fill="black" />
      </svg>
      <p>Mã tra cứu: {{ receipt.invoiceCode }}</p>
      <footer>Cảm ơn Quý khách và hẹn gặp lại!</footer>
    </article>
    </Teleport>
  </dialog>
</template>
<script setup lang="ts">
import { groupInvoiceItems } from '@/utils/invoiceItemGroups';
import { computed, nextTick, onUnmounted, ref, watch } from 'vue';
import { paymentReceiptsApi } from '@/services/paymentReceipts';
import type { ReceiptPrintDto } from '@/services/paymentReceipts';
import { MOD_BIL_receiptBarcode } from '@/services/receiptBarcode';
const props = defineProps<{ invoiceId: number; paymentId: number }>();
const dialog = ref<HTMLDialogElement | null>(null); const receipt = ref<ReceiptPrintDto | null>(null);
const printButton = ref<HTMLButtonElement | null>(null);
const busy = ref(false); const printing = ref(false); const error = ref(''); let version = 0;
const barcode = computed(() => receipt.value ? MOD_BIL_receiptBarcode(receipt.value.invoiceCode) : null);
const itemGroups = computed(() => groupInvoiceItems(receipt.value?.items ?? []).filter(group => group.items.length));
const money = (value: number | null) => value === null ? '—' : new Intl.NumberFormat('vi-VN').format(value) + ' VND';
const date = (value: string | null) => value ? new Date(value).toLocaleString('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh' }) : 'Sẽ ghi nhận khi yêu cầu in';
function finishPrint() {
  if (!printing.value) return;
  printing.value = false;
  document.body.classList.remove('receipt-printing');
  window.removeEventListener('afterprint', afterPrint);
}
function afterPrint() {
  finishPrint();
  void nextTick(() => { if (dialog.value?.open) printButton.value?.focus(); });
}
function cleanup() { version++; busy.value = false; finishPrint(); }
function close() { cleanup(); dialog.value?.close(); }
async function open() { dialog.value?.showModal(); await load(); }
async function load() {
  const ticket = ++version; busy.value = true; error.value = ''; receipt.value = null;
  try { const data = await paymentReceiptsApi.preview(props.invoiceId, props.paymentId); if (ticket === version) receipt.value = data; }
  catch { if (ticket === version) error.value = 'Không tải được biên lai. Kiểm tra quyền hoặc tải lại.'; }
  finally { if (ticket === version) busy.value = false; }
}
async function print() {
  if (busy.value || printing.value || !receipt.value || !dialog.value?.open || props.invoiceId <= 0 || props.paymentId <= 0) return;
  const ticket = version; busy.value = true; error.value = '';
  try {
    const data = await paymentReceiptsApi.print(props.invoiceId, props.paymentId);
    if (ticket !== version || !dialog.value?.open) return;
    receipt.value = data; printing.value = true; await nextTick();
    if (ticket !== version || !dialog.value?.open) return;
    document.body.classList.add('receipt-printing'); window.addEventListener('afterprint', afterPrint, { once: true }); window.print();
  } catch {
    finishPrint(); if (ticket === version) { receipt.value = null; error.value = 'Chưa xác định lượt in hoặc máy in lỗi. Tải lại biên lai để đối chiếu trước khi thử lại.'; }
  } finally { if (ticket === version) busy.value = false; }
}
watch(() => [props.invoiceId, props.paymentId], () => { close(); receipt.value = null; });
onUnmounted(cleanup);
</script>
<style>
.receipt-dialog { position: fixed; inset: 0; margin: auto; width: min(calc(100vw - 1.25rem), 35rem); max-height: 90dvh; overflow: auto; padding: 0; border: 0; border-radius: 1rem; background: #edf3f8; color: #173550; }
.receipt-dialog::backdrop { background: rgb(0 0 0 / .4); }
.receipt-controls { position: sticky; top: 0; z-index: 1; padding: .85rem 1rem; background: white; border-bottom: 1px solid #c9d9e7; }
.receipt-toolbar, .receipt-actions { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: .5rem; }
.receipt-toolbar h2 { font-size: 1.08rem; margin: 0; }
.receipt-controls p { margin: .25rem 0 0; font-size: .85rem; }
.receipt-controls button, .receipt-trigger { padding: .55rem .75rem; border: 1px solid #9ab7d0; border-radius: .55rem; background: #fff; color: #174470; font-weight: 650; cursor: pointer; }
.receipt-controls .receipt-print-button { background: #174e83; color: #fff; border-color: #174e83; }
.receipt-controls button:focus-visible, .receipt-trigger:focus-visible { outline: 2px solid #176864; outline-offset: 2px; }
.payment-receipt { background: white; color: black; padding: 12px; font: 12px Arial, sans-serif; }
.receipt-group-title { text-align: left; font-weight: 750; border-bottom: 1px solid #222; break-after: avoid; }
.receipt-item-group { margin-block: .7rem; }
.payment-receipt h4 { margin-block: .65rem .3rem; }
@media screen {
  .payment-receipt { box-sizing: border-box; margin: 1rem auto; width: min(calc(100% - 1rem), 74mm); box-shadow: 0 2px 12px #1e426422; }
  .payment-receipt--printing { display: none; }
}
.receipt-logo { display: block; margin: 0 auto 4px; }
.payment-receipt header, .payment-receipt h3, .payment-receipt footer { text-align: center; }
.payment-receipt table { border-collapse: collapse; width: 100%; font-size: 10px; }
.payment-receipt td, .payment-receipt th { padding: 3px; border-bottom: 1px dotted #555; overflow-wrap: anywhere; }
.payment-receipt tr > :first-child { text-align: left; }
.payment-receipt tr > :nth-child(n + 2) { text-align: right; font-variant-numeric: tabular-nums; }
.receipt-barcode { display: block; width: 100%; height: 15mm; }
@page mod-bil-k80 { size: 80mm 297mm; margin: 3mm; }
@media print {
  body.receipt-printing { margin: 0; padding: 0; min-width: 0; background: white; }
  body.receipt-printing > :not(.payment-receipt--printing) { display: none !important; }
  body.receipt-printing dialog::backdrop { display: none !important; }
  body.receipt-printing > .payment-receipt--printing { page: mod-bil-k80; display: block; margin: 0; padding: 0; width: 100%; overflow-wrap: anywhere; }
  .payment-receipt tr { break-inside: avoid; }
  .payment-receipt thead { display: table-header-group; }
}
</style>
