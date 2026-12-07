<template>
 <section class="handover" aria-label="Bàn giao thuốc">
  <h2 ref="heading" tabindex="-1">Bàn giao thuốc</h2>
  <button v-if="!autoRefresh" type="button" :disabled="busy || blocked" @click="load">Tải lại thông tin bàn giao</button>
  <p v-if="busy || message" role="status">{{ busy ? 'Đang xử lý…' : message }}</p>
  <p v-if="error" role="alert">{{ error }}</p>
  <p v-if="needsReview && !busy">
   {{ autoRefresh ? 'Đóng rồi mở lại đơn để thử lại.' : 'Kết quả chưa được xác minh. Tải lại thông tin bàn giao để đối chiếu trước khi gửi tiếp.' }}
  </p>
  <template v-if="status">
   <p v-if="!autoRefresh"><strong>{{ status.prescriptionCode }} · {{ status.patientName }}</strong></p>
   <p v-if="status.dispensedAt">Đã giao thuốc · {{ date(status.dispensedAt) }} · {{ status.dispensedByName || 'Chưa ghi nhận người giao' }}</p>
   <p v-else>Chưa giao thuốc · Hạn cấp phát: {{ date(status.expiresAt) }}</p>
   <p v-if="status.receivedByProxy">Người nhận thay: {{ status.receiverName || 'Chưa ghi nhận' }} · {{ status.receiverPhone || 'Chưa ghi nhận SĐT' }}</p>
   <p v-if="status.blockReason">{{ status.blockReason }}</p>
   <section v-if="status.stock" aria-label="Tồn thuốc trước bàn giao">
    <h3>Tồn thuốc trước bàn giao</h3>
    <p v-if="status.stock.legacyHandover">Đơn đã có lịch sử bàn giao trước khi theo dõi tồn. Không trừ hồi tố hoặc tạo số dư từ lịch sử cũ.</p>
    <p v-else-if="!status.stock.needsDeduction">Đơn đã ghi trừ kho. Ghi lại thông tin bàn giao sau hoàn tác không xuất thuốc thêm.</p>
    <p v-else>Xác nhận giao sẽ kiểm lại và trừ tồn cùng giao dịch. Thiếu bất kỳ thuốc nào thì không ghi nhận giao.</p>
    <ul><li v-for="line in status.stock.lines" :key="line.medicineId">{{ line.code }} · {{ line.name }}: cần {{ line.quantity }} {{ line.unit }}, còn {{ line.onHand }}.
      <strong v-if="!line.unitMatches">Đơn vị trong đơn khác danh mục; cần đối chiếu, không tự quy đổi.</strong>
      <strong v-else-if="status.stock.needsDeduction && line.onHand < line.quantity">Không đủ tồn để giao.</strong>
    </li></ul>
   </section>
   <form v-if="mayWrite && (status.canDispense || status.canOverrideExpired)" @submit.prevent="save(false)">
    <p>Hóa đơn cần thanh toán đủ số tiền sau chiết khấu. Đối chiếu bệnh nhân, đơn đã lưu và số thuốc thực giao. Xác nhận giao đồng thời kiểm và trừ tồn thuốc theo đơn.</p>
    <label><input v-model="proxy" type="checkbox" :disabled="busy || blocked || needsReview || status.receiverRequired" /> Người nhà / Người giám hộ nhận thay</label>
    <p v-if="status.receiverRequired">Bệnh nhân dưới 15 tuổi: bắt buộc họ tên và SĐT người nhận thay.</p>
    <template v-if="proxy">
     <label>Họ tên người nhận<input v-model="receiverName" name="receiver-name" autocomplete="off" maxlength="100" :required="status.receiverRequired" :disabled="busy || blocked || needsReview" /></label>
     <label>SĐT người nhận<input v-model="receiverPhone" name="receiver-phone" type="tel" inputmode="tel" autocomplete="off" maxlength="10" pattern="0[0-9]{9}" :required="status.receiverRequired" :disabled="busy || blocked || needsReview" /></label>
    </template>
    <template v-if="status.canOverrideExpired && auth.role === 'ADMIN'">
     <label><input v-model="overrideExpired" type="checkbox" :disabled="busy || blocked || needsReview" /> Admin xác nhận ngoại lệ cấp phát quá hạn</label>
     <label>Lý do ngoại lệ (5–500 ký tự)<input v-model="overrideReason" minlength="5" maxlength="500" required :disabled="busy || blocked || needsReview" /></label>
    </template>
    <label><input v-model="confirmed" type="checkbox" required :disabled="busy || blocked || needsReview" /> Tôi đã kiểm tra đúng người nhận và xác nhận đã giao thuốc</label>
    <button :disabled="busy || blocked || needsReview">Xác nhận đã cấp phát thuốc</button>
   </form>
   <form v-if="mayWrite && status.canUndo" @submit.prevent="save(true)">
    <h3>Hoàn tác bàn giao</h3>
    <p>Chỉ Admin hoặc chính người giao trong 30 phút. Giữ nguyên nội dung đơn và tiền đã thu; không tự hoàn tiền hoặc nhập lại kho.</p>
    <label>Lý do hoàn tác (5–500 ký tự)<input v-model="reason" required minlength="5" maxlength="500" :disabled="busy || blocked || needsReview" /></label>
    <label><input v-model="confirmed" type="checkbox" required :disabled="busy || blocked || needsReview" /> Tôi xác nhận hoàn tác đúng lần bàn giao này</label>
    <button :disabled="busy || blocked || needsReview">Hoàn tác bàn giao thuốc</button>
   </form>
  </template>
 </section>
</template>
<script setup lang="ts">
import { computed, nextTick, onUnmounted, ref, watch } from 'vue';
import { useAuthStore } from '@/stores/auth';
import { prescriptionHandoverService, MOD_RX_validHandover, type HandoverStatus } from '@/services/prescriptionHandover';
import { formatVietnamDateTime } from '@/utils/formatters';
const props = defineProps<{ prescriptionId: number; visitId: number; prescriptionVersion: number; blocked: boolean; autoRefresh?: boolean }>();
const emit = defineEmits<{ changed: [] }>(), auth = useAuthStore();
const heading = ref<HTMLElement | null>(null);
const status = ref<HandoverStatus | null>(null), busy = ref(false), needsReview = ref(false), error = ref(''), message = ref('');
const isSaving = ref(false);
defineExpose({ isSaving });
const proxy = ref(false), receiverName = ref(''), receiverPhone = ref(''), confirmed = ref(false), reason = ref(''), overrideExpired = ref(false), overrideReason = ref('');
let generation = 0, disposed = false;
const mayWrite = computed(() => ['ADMIN','RECEPTIONIST','ASSISTANT'].includes(auth.role));
const identity = () => [props.prescriptionId,props.visitId,props.prescriptionVersion,auth.user?.userId,auth.role].join('/');
const alive = (n: number, actor: string) => !disposed && n === generation && actor === identity();
function clear() { status.value = null; proxy.value = false; receiverName.value = ''; receiverPhone.value = ''; confirmed.value = false; reason.value = ''; overrideExpired.value = false; overrideReason.value = ''; message.value = ''; error.value = ''; }
function date(s: string) { return formatVietnamDateTime(s); }
async function load() {
 if (disposed || busy.value || props.blocked || !['ADMIN','RECEPTIONIST','ASSISTANT','DENTIST','PATIENT'].includes(auth.role) || [props.prescriptionId,props.visitId].some(x => !Number.isInteger(x) || x < 1)) return;
 const n = ++generation, actor = identity(); clear(); busy.value = true;
 try {
  const data = await prescriptionHandoverService.read(props.prescriptionId); if (!alive(n,actor)) return;
  if (!MOD_RX_validHandover(data,props.prescriptionId,props.visitId)) throw Error('Invalid handover');
  status.value = data; proxy.value = data.receiverRequired; needsReview.value = false;
 } catch { if (alive(n,actor)) { error.value = 'Không tải được thông tin bàn giao hoặc bạn không có quyền xem.'; needsReview.value = true; } }
 finally { if (alive(n,actor)) busy.value = false; }
}
async function save(undo: boolean) {
 const s = status.value;
 if (disposed || busy.value || props.blocked || needsReview.value || !s || !mayWrite.value) return;
 error.value = ''; message.value = '';
 if (!confirmed.value || undo && (!s.canUndo || reason.value.trim().length < 5 || reason.value.length > 500 || /[\x00-\x1f\x7f]/.test(reason.value)) ||
  !undo && (!(s.canDispense || s.canOverrideExpired && auth.role === 'ADMIN' && overrideExpired.value) ||
   s.receiverRequired && (!proxy.value || !receiverName.value.trim() || !receiverPhone.value.trim()) ||
   proxy.value && (receiverName.value.length > 100 || /[\x00-\x1f\x7f]/.test(receiverName.value) || !!receiverPhone.value.trim() && !/^0[0-9]{9}$/.test(receiverPhone.value.trim())) ||
   overrideExpired.value && (overrideReason.value.trim().length < 5 || overrideReason.value.length > 500 || /[\x00-\x1f\x7f]/.test(overrideReason.value)))) {
  error.value = 'Kiểm tra quyền, thời hạn, thông tin người nhận, lý do và ô xác nhận trước khi gửi.'; return;
 }
 const n = ++generation, actor = identity(); busy.value = true; isSaving.value = true;
 let reconcile = false;
 try {
  const data = undo ? await prescriptionHandoverService.undo(props.prescriptionId,s.version,reason.value.trim()) : await prescriptionHandoverService.dispense(props.prescriptionId, {
   expectedVersion:s.version,confirmed:true,receivedByProxy:proxy.value,receiverName:proxy.value ? receiverName.value.trim() || null : null,
   receiverPhone:proxy.value ? receiverPhone.value.trim() || null : null,overrideExpired:overrideExpired.value,overrideReason:overrideExpired.value ? overrideReason.value.trim() : null });
  if (!alive(n,actor)) return;
  if (!MOD_RX_validHandover(data,props.prescriptionId,props.visitId) || data.version !== s.version + 1 || (undo ? data.dispensedAt !== null : data.dispensedAt === null)) throw Error('Unexpected handover result');
  clear(); status.value = data; proxy.value = data.receiverRequired; message.value = undo ? 'Đã hoàn tác bàn giao; tiền đã thu giữ nguyên.' : 'Đã ghi nhận bàn giao thuốc.'; await nextTick(); if (alive(n,actor)) { heading.value?.focus(); emit('changed'); }
 } catch {
  if (alive(n,actor)) {
   clear();
   needsReview.value = true;
   reconcile = !!props.autoRefresh;
   error.value = 'Chưa xác minh được kết quả, đơn có thể đã đổi hoặc hết thời hạn.';
  }
 } finally {
  if (alive(n,actor)) { busy.value = false; isSaving.value = false; }
 }
 if (reconcile && alive(n,actor)) {
  await load();
  if (!disposed && actor === identity() && status.value) {
   message.value = 'Đã kiểm tra lại thông tin bàn giao. Vui lòng đối chiếu trạng thái bên dưới.';
   emit('changed');
  }
 }
}
watch(identity, () => { generation++; busy.value = false; isSaving.value = false; needsReview.value = false; clear(); void load(); }, { immediate:true });
watch(() => props.blocked, blocked => { if (!blocked && !status.value) void load(); });
onUnmounted(() => { disposed = true; generation++; clear(); });
</script>
<style scoped>
.handover {
  margin: 0;
  padding: 1.25rem;
  background: #ffffff;
  border: 1px solid #dce7f0;
  border-radius: 14px;
  box-shadow: 0 2px 10px rgba(15, 45, 89, 0.04);
  display: flex;
  flex-direction: column;
  gap: 0.55rem;
}

.handover h2 {
  color: #0f2d59;
  font-size: 1.05rem;
  font-weight: 800;
  margin: 0;
}

.handover h3 {
  color: #0f2d59;
  font-size: 0.95rem;
  font-weight: 700;
  margin: 0.5rem 0 0.35rem;
}

.handover p {
  margin: 0;
  font-size: 0.87rem;
  line-height: 1.5;
  color: #334155;
}

.handover ul {
  margin: 0.25rem 0 0;
  padding-left: 1.15rem;
  font-size: 0.85rem;
  color: #334155;
}

.handover > button {
  align-self: flex-start;
  min-height: 36px;
  padding: 0.42rem 0.85rem;
  font-size: 0.84rem;
  border-radius: 9px;
  border: 1px solid #cbd5e1;
  background: #f8fafc;
  color: #334155;
  margin: 0;
}

.handover > button:hover:not(:disabled) {
  background: #eef5fd;
  border-color: #93c5fd;
  color: #102e56;
}

.handover label {
  display: block;
  font-weight: 500;
  color: #334155;
  margin: 0.75rem 0 0.35rem;
  font-size: 0.925rem;
}

.handover input:not([type="checkbox"]) {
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

.handover input:focus-visible {
  outline: 3px solid rgba(2, 132, 199, 0.35);
  outline-offset: 2px;
  border-color: #0284c7;
}

.handover input[type="checkbox"] {
  width: 1.125rem;
  height: 1.125rem;
  accent-color: #0284c7;
  vertical-align: middle;
  margin-right: 0.4rem;
}

.handover button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-height: 44px;
  padding: 0.5rem 1rem;
  font-size: 0.95rem;
  font-weight: 600;
  border-radius: 8px;
  border: 1px solid transparent;
  background: #0f2d59;
  color: #ffffff;
  cursor: pointer;
  transition: all 0.15s ease-in-out;
  margin: 0.4rem 0.4rem 0.4rem 0;
}

.handover button:hover:not(:disabled) {
  background: #1e3a8a;
}

.handover button:focus-visible {
  outline: 3px solid rgba(2, 132, 199, 0.35);
  outline-offset: 2px;
}

.handover button:disabled {
  opacity: 0.55;
  cursor: not-allowed;
}

@media (max-width: 640px) {
  .handover button {
    width: 100%;
    margin-right: 0;
  }
}
</style>
