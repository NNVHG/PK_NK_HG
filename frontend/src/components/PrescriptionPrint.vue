<template>
 <section class="mod-rx-print-panel" aria-label="In đơn thuốc A5">
  <div class="mod-rx-print-actions">
   <button
    v-if="!inlinePreview || (error && !printDoc)"
    ref="trigger"
    type="button"
    class="mod-rx-btn mod-rx-btn-outline"
    :disabled="busy || printing || blocked || !mayRead"
    @click="prepare(false)"
   >
    <svg class="mod-rx-btn-icon" viewBox="0 0 20 20" fill="none" aria-hidden="true">
     <path d="M5 3.5h7.2L15.5 6.8V16.5H5V3.5Z" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round" />
     <path d="M12 3.5V7h3.5M7.5 10h5M7.5 13h3.5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
    </svg>
    <span>{{ inlinePreview ? 'Thử lại bản xem trước' : 'Xem phôi A5' }}</span>
   </button>
   <button
    ref="printTrigger"
    type="button"
    class="mod-rx-btn mod-rx-btn-primary"
    :disabled="busy || printing || blocked || !mayRead"
    @click="prepare(true)"
   >
    <svg class="mod-rx-btn-icon" viewBox="0 0 20 20" fill="none" aria-hidden="true">
     <path d="M6 7V3.5h8V7M6 14H4.5A1.5 1.5 0 0 1 3 12.5v-4A1.5 1.5 0 0 1 4.5 7h11A1.5 1.5 0 0 1 17 8.5v4a1.5 1.5 0 0 1-1.5 1.5H14" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" />
     <path d="M6 11.5h8v5H6v-5Z" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round" />
    </svg>
    <span>In A5</span>
   </button>
   <slot name="actions" />
  </div>
  <p v-if="error" class="mod-rx-print-alert" role="alert">{{ error }}</p>
  <p v-if="busy" class="mod-rx-print-status" role="status">Đang chuẩn bị dữ liệu đơn thuốc…</p>
  <p class="mod-rx-print-hint">Phôi in đơn thuốc A5 chừa sẵn phần ký tay cho Bác sĩ điều trị. Hộp thoại trình duyệt cho phép in hoặc lưu PDF.</p>
 </section>
 <Teleport to="body" :disabled="inlinePreview && !printing"><div
  v-if="printDoc"
  :class="inlinePreview && !printing ? 'mod-rx-print-inline' : 'mod-rx-print-root'"
  :data-print-active="printing || undefined"
  :role="inlinePreview && !printing ? 'region' : 'dialog'"
  :aria-modal="inlinePreview && !printing ? undefined : 'true'"
  :tabindex="inlinePreview && !printing ? 0 : undefined"
  aria-label="Phôi in đơn thuốc A5"
  @keydown.esc="!inlinePreview && close()"
 >
  <div v-if="!inlinePreview" class="mod-rx-print-controls">
   <div class="mod-rx-print-controls-row">
    <button ref="closer" type="button" class="mod-rx-btn mod-rx-btn-neutral" @click="close">Đóng phôi</button>
    <button type="button" class="mod-rx-btn mod-rx-btn-primary" :disabled="busy || printing || blocked" @click="prepare(true)">In A5 — lấy lại dữ liệu hiện tại</button>
   </div>
   <p v-if="error" class="mod-rx-print-alert" role="alert">{{ error }}</p>
  </div>
  <article ref="sheet" class="mod-rx-print-sheet">
   <header><div class="mod-rx-brand-block"><svg xmlns="http://www.w3.org/2000/svg" width="40" height="40" viewBox="0 0 128 128" class="mod-rx-brand-logo" role="img" aria-label="Logo Nha khoa Hoàng Gia"><g transform="translate(4 0) scale(1.2)"><path fill="#1857B6" d="M20 34 C27 27 36 27 49 31 C62 27 72 26 80 34 C93 46 82 69 77 81 C71 98 66 104 59 96 C55 91 57 73 50 73 C43 73 45 91 41 96 C34 104 29 96 23 81 C18 67 7 47 20 34 Z"/><path fill="#E5B95E" d="M24 24 L21 9 L39 16 L50 5 L61 16 L79 9 L76 24 Z"/><path d="M30 28 H70" stroke="#E5B95E" stroke-width="4" stroke-linecap="round"/><path d="M37 49 Q50 60 63 49" fill="none" stroke="#FFFFFF" stroke-width="5.6" stroke-linecap="round"/></g></svg><div><h1>{{ printDoc.clinicName }}</h1><p>Địa chỉ: {{ printDoc.clinicAddress }}</p><p>Hotline: {{ printDoc.clinicPhone }}</p></div></div><figure><img :src="qrImage" alt="QR tra cứu đơn" /><figcaption>{{ printDoc.prescriptionCode }}</figcaption></figure></header>
   <h2>ĐƠN THUỐC</h2>
   <section><p><strong>Họ tên: {{ printDoc.patientName.toLocaleUpperCase('vi-VN') }}</strong></p><p>Năm sinh: {{ printDoc.dateOfBirth.slice(0,4) }} · Giới tính: {{ gender(printDoc.gender) }}</p><p>Địa chỉ: {{ printDoc.patientAddress || 'Chưa ghi nhận' }}</p><p>Số điện thoại: {{ printDoc.patientPhone || 'Chưa ghi nhận' }}</p><p v-if="printDoc.receiverName || printDoc.receiverPhone">Người nhận thuốc thay: {{ printDoc.receiverName || 'Chưa ghi nhận' }} · SĐT: {{ printDoc.receiverPhone || 'Chưa ghi nhận' }}</p><p><strong>Chẩn đoán:</strong> {{ printDoc.diagnosis }}</p></section>
   <table><thead><tr><th>STT</th><th>Thuốc / hàm lượng / cách dùng</th><th>ĐVT</th><th>SL</th></tr></thead><tbody><tr v-for="(line,index) in printDoc.items" :key="index"><td>{{ index + 1 }}</td><td><strong>{{ line.medicineName }} {{ line.strength || '' }}</strong><p>{{ line.usageInstructions }}</p><p v-if="line.treatmentDays">Số ngày dùng: {{ line.treatmentDays }}</p></td><td>{{ line.unit }}</td><td>{{ line.quantity }}</td></tr></tbody></table>
   <section><p><strong>Lời dặn:</strong> {{ printDoc.doctorAdvice || 'Không có lời dặn bổ sung' }}</p><p v-if="printDoc.revisitDate"><strong>Hẹn tái khám:</strong> {{ date(printDoc.revisitDate) }}</p></section>
   <footer><p class="mod-rx-date">Ngày kê đơn: {{ date(printDoc.prescribedDate) }}</p><div class="mod-rx-signatures"><div><strong>Người nhận thuốc</strong><div class="mod-rx-sign-space"></div><p>{{ printDoc.receiverName || '' }}</p></div><div><strong>Bác sĩ điều trị</strong><p class="mod-rx-sign-hint"><em>(Ký và ghi rõ họ tên)</em></p><div class="mod-rx-sign-space"></div><p><strong>{{ printDoc.doctorTitle }} {{ printDoc.doctorName }}</strong></p></div></div><p>Đơn thuốc có giá trị mua trong vòng 5 ngày kể từ ngày kê đơn</p><small>Quét QR và nhập CCCD của chủ đơn để tra cứu.</small></footer>
  </article>
 </div></Teleport>
</template>
<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue';
import { useAuthStore } from '@/stores/auth';
import { prescriptionPrintService, MOD_RX_validPrint, type PrescriptionPrintDocument } from '@/services/prescriptionPrint';
import { MOD_RX_lookupQr } from '@/services/prescriptionQr';
import { formatIsoDateDdMmYyyy } from '@/utils/formatters';
const props = defineProps<{ visitId: number; prescriptionId: number; prescriptionVersion: number; blocked: boolean; inlinePreview?: boolean }>(), auth = useAuthStore();
const printDoc = ref<PrescriptionPrintDocument | null>(null), qrImage = ref(''), busy = ref(false), printing = ref(false), error = ref('');
const sheet = ref<HTMLElement | null>(null), trigger = ref<HTMLButtonElement | null>(null), closer = ref<HTMLButtonElement | null>(null), printTrigger = ref<HTMLButtonElement | null>(null);
let generation = 0, disposed = false;
const identity = () => props.visitId + '/' + props.prescriptionId + '/' + props.prescriptionVersion + '/' + auth.user?.userId + '/' + auth.role;
const mayRead = computed(() => ['ADMIN','DENTIST','RECEPTIONIST','ASSISTANT','PATIENT'].includes(auth.role));
function clear() {
 printDoc.value = null;
 qrImage.value = '';
 if (printing.value) document.body.classList.remove('mod-rx-printing');
 printing.value = false;
}
function close() { generation++; busy.value = false; clear(); trigger.value?.focus(); }
function alive(n: number, id: string) { return !disposed && generation === n && id === identity() && !props.blocked; }
function date(s: string) { return formatIsoDateDdMmYyyy(s, '—', { strictDateOnly: true }); }
function gender(s: string | null) { return s === 'Male' ? 'Nam' : s === 'Female' ? 'Nữ' : s === 'Other' ? 'Khác' : 'Chưa ghi nhận'; }
async function prepare(toPrinter = false) {
 if (disposed || busy.value || printing.value || props.blocked || !mayRead.value || [props.visitId,props.prescriptionId,props.prescriptionVersion].some(n => !Number.isInteger(n) || n < 1 || n > 2147483647)) return;
 const n = ++generation, id = identity(); clear(); error.value = ''; busy.value = true;
 try {
  const data = await prescriptionPrintService.prepare(props.visitId, props.prescriptionId, props.prescriptionVersion); if (!alive(n,id)) return;
  if (!MOD_RX_validPrint(data,props.visitId,props.prescriptionId,props.prescriptionVersion)) throw Error('Invalid print document');
  const qr = await MOD_RX_lookupQr(data.relativeLookupPath,window.location.origin); if (!alive(n,id)) return;
  printDoc.value = data; qrImage.value = qr.image; await nextTick();
  if (!alive(n,id)) return;
  if (!sheet.value) throw Error('Missing print sheet');
  for (const img of Array.from(sheet.value.querySelectorAll('img'))) await img.decode();
  if (!alive(n,id)) return;
  if (toPrinter) {
   printing.value = true;
   await nextTick();
   if (!alive(n,id)) return;
   document.body.classList.add('mod-rx-printing');
   window.print();
  } else if (!props.inlinePreview) closer.value?.focus();
 } catch { if (!disposed && generation === n && id === identity()) { clear(); error.value = 'Không chuẩn bị được bản in: đơn có thể đã đổi/hủy, thiếu quyền hoặc thiếu thông tin địa chỉ, hotline phòng khám. Tải lại đơn và kiểm tra cấu hình trước khi in.'; } }
 finally { if (!disposed && generation === n && id === identity()) busy.value = false; }
}
function afterPrint() {
 if (!printing.value) return;
 if (props.inlinePreview) {
  printing.value = false;
  document.body.classList.remove('mod-rx-printing');
  void nextTick(() => printTrigger.value?.focus());
 } else { clear(); trigger.value?.focus(); }
}
watch(identity, () => {
 generation++; busy.value = false; clear(); error.value = '';
 if (props.inlinePreview) void prepare();
});
watch(() => props.blocked, blocked => {
 if (blocked) { generation++; busy.value = false; clear(); }
 else if (props.inlinePreview && !printDoc.value) void prepare();
});
onMounted(() => {
 window.addEventListener('afterprint',afterPrint);
 if (props.inlinePreview) void prepare();
});
onUnmounted(() => { disposed = true; generation++; clear(); window.removeEventListener('afterprint',afterPrint); });
</script>
<style>
.mod-rx-print-panel { display:flex;flex-direction:column;gap:0.55rem; }
.mod-rx-print-actions { display:flex;flex-wrap:wrap;align-items:center;gap:0.6rem; }
.mod-rx-btn { display:inline-flex;align-items:center;justify-content:center;gap:0.45rem;min-height:40px;padding:0.55rem 1.05rem;border-radius:10px;border:1px solid transparent;font-family:inherit;font-size:0.875rem;font-weight:700;line-height:1.2;cursor:pointer;white-space:nowrap;transition:background-color 0.16s ease,border-color 0.16s ease,color 0.16s ease,box-shadow 0.16s ease,transform 0.12s ease; }
.mod-rx-btn-icon { width:16px;height:16px;flex-shrink:0; }
.mod-rx-btn:focus-visible { outline:2px solid #176864;outline-offset:2px; }
.mod-rx-btn:disabled { opacity:0.55;cursor:not-allowed;transform:none;box-shadow:none; }
.mod-rx-btn-primary { background:linear-gradient(135deg,#102e56 0%,#1857b6 100%);color:#ffffff;border-color:#1857b6;box-shadow:0 4px 12px rgba(24,87,182,0.22); }
.mod-rx-btn-primary:hover:not(:disabled) { background:linear-gradient(135deg,#0c2445 0%,#134898 100%);border-color:#134898;box-shadow:0 6px 16px rgba(24,87,182,0.28);transform:translateY(-1px); }
.mod-rx-btn-outline { background:#f0f7ff;color:#1857b6;border-color:#bfdbfe; }
.mod-rx-btn-outline:hover:not(:disabled) { background:#e0f0fe;border-color:#60a5fa;color:#102e56;transform:translateY(-1px); }
.mod-rx-btn-neutral { background:#ffffff;color:#334155;border-color:#cbd5e1; }
.mod-rx-btn-neutral:hover:not(:disabled) { background:#f1f5f9;border-color:#94a3b8;color:#0f172a; }
.mod-rx-print-hint { margin:0;font-size:0.78rem;line-height:1.45;color:#64748b; }
.mod-rx-print-alert { margin:0;padding:0.55rem 0.75rem;border-radius:8px;background:#fef2f2;border:1px solid #fecaca;color:#b91c1c;font-size:0.82rem;font-weight:600; }
.mod-rx-print-status { margin:0;font-size:0.82rem;font-weight:600;color:#0369a1; }
.mod-rx-print-inline { min-width:0;max-block-size:clamp(18rem,62dvh,36rem);overscroll-behavior:contain;margin-top:0.75rem;border:1px solid #dce7f0;border-radius:8px;overflow:auto;background:#eef2f6; }
.mod-rx-print-inline .mod-rx-print-sheet { min-height:0; padding:clamp(0.65rem,2vw,8mm); }
@media screen and (max-width:640px) {
 .mod-rx-print-inline .mod-rx-brand-logo { display:none; }
 .mod-rx-print-inline .mod-rx-print-sheet figure img { width:18mm;height:18mm; }
}
.mod-rx-print-root { position:fixed;inset:0;z-index:1000;background:#e2e8f0;overflow:auto;padding:1rem; }
.mod-rx-print-controls { max-width:148mm;margin:0 auto 1rem;display:flex;flex-direction:column;gap:0.5rem; }
.mod-rx-print-controls-row { display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:0.65rem; }
@media (max-width:640px) {
 .mod-rx-print-actions { display:grid;grid-template-columns:1fr 1fr;width:100%; }
 .mod-rx-print-actions .mod-rx-btn { width:100%;padding-inline:0.75rem; }
}
@media (prefers-reduced-motion:reduce) {
 .mod-rx-btn { transition:none; }
 .mod-rx-btn:hover:not(:disabled) { transform:none; }
}
.mod-rx-print-sheet { width:148mm;min-height:210mm;box-sizing:border-box;max-width:100%;padding:8mm;margin:auto;background:white;color:black;font:10pt/1.35 Arial,sans-serif;overflow-wrap:anywhere; }
.mod-rx-print-sheet header { display:flex;justify-content:space-between;gap:3mm; }
.mod-rx-brand-block { display:flex;gap:3mm;align-items:flex-start; }
.mod-rx-brand-logo { flex-shrink:0;margin-top:1mm; }
.mod-rx-print-sheet h1 { font-size:13pt;margin:0; }.mod-rx-print-sheet h2 { text-align:center;font-size:15pt; }
.mod-rx-print-sheet p { margin:2mm 0;white-space:pre-wrap; }.mod-rx-print-sheet figure { margin:0;text-align:center;font-size:7pt;flex-shrink:0; }.mod-rx-print-sheet figure img { width:26mm;height:26mm;image-rendering:pixelated; }
.mod-rx-print-sheet table { width:100%;border-collapse:collapse; }.mod-rx-print-sheet th,.mod-rx-print-sheet td { border:1px solid #666;padding:2mm;text-align:left;vertical-align:top; }.mod-rx-print-sheet thead { display:table-header-group; }
.mod-rx-print-sheet tr,.mod-rx-print-sheet footer { break-inside:avoid; }.mod-rx-print-sheet footer { margin-top:4mm; }.mod-rx-date { text-align:right; }.mod-rx-signatures { display:grid;grid-template-columns:1fr 1fr;gap:4mm;text-align:center; }.mod-rx-sign-hint { margin:0.5mm 0 1mm;font-size:8.5pt;color:#475569; }.mod-rx-sign-space { height:60px; }
@page mod-rx-a5 { size:A5 portrait;margin:8mm; }
@media print {
 .mod-rx-print-root { display:none!important; }
 body.mod-rx-printing > :not(.mod-rx-print-root[data-print-active]) { display:none!important; }
 body.mod-rx-printing > .mod-rx-print-root[data-print-active] { page:mod-rx-a5;display:block!important;position:static;inset:auto;padding:0;overflow:visible;background:white; }
 body.mod-rx-printing dialog::backdrop { display:none!important; }
 body.mod-rx-printing .mod-rx-print-controls { display:none!important; }
 body.mod-rx-printing .mod-rx-print-sheet { width:100%;min-height:0;max-width:none;padding:0;margin:0; }
 body.mod-rx-printing { margin:0;padding:0;min-width:0;background:white; }
}
</style>
