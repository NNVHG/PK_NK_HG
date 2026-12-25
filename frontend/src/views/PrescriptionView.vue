<template>
 <main class="rx-page">
  <div class="page-header">
   <div class="header-nav">
    <RouterLink :to="clinicalBackLocation" class="nav-link primary-back">{{ clinicalBackLabel }}</RouterLink>
    <template v-if="!busy && visitId > 0">
     <RouterLink
      :to="{ path: `${portalPrefix}/clinical/visits/${visitId}/fdi`, query: visitNavQuery }"
      class="nav-link"
     >
      🦷 Sơ đồ răng FDI &amp; Dịch vụ
     </RouterLink>
     <RouterLink
      v-if="['ADMIN', 'DENTIST', 'RECEPTIONIST', 'PATIENT'].includes(auth.role)"
      :to="{ path: `${portalPrefix}/clinical/visits/${visitId}/images`, query: visitNavQuery }"
      class="nav-link"
     >
      🖼️ Ảnh khám
     </RouterLink>
     <RouterLink
      v-if="['ADMIN', 'DENTIST', 'RECEPTIONIST', 'PATIENT'].includes(auth.role)"
      :to="{ path: `${portalPrefix}/clinical/visits/${visitId}/invoice-draft`, query: visitNavQuery }"
      class="nav-link alt"
     >
      💳 Đối chiếu hóa đơn viện phí
     </RouterLink>
    </template>
    <RouterLink
     v-if="auth.role !== 'DENTIST' && context?.prescription && !context.prescription.isCancelled"
     :to="'/portal/prescriptions/' + context.prescription.prescriptionCode"
     class="nav-link alt"
    >
     🔍 Mở trang tra cứu đơn bằng CCCD
    </RouterLink>
   </div>
   <div class="header-main">
    <div class="header-titles">
     <span class="eyebrow">DƯỢC LÂM SÀNG &amp; ĐƠN THUỐC</span>
     <h1>Đơn thuốc ca khám · Lần khám #{{ visitId }}</h1>
     <div v-if="context" class="visit-meta-tag">
      <span class="meta-pill">
       Trạng thái ca:
       <strong :class="['meta-status-text', visitStatusClass(context.visitStatus)]">{{ formatVisitStatus(context.visitStatus) }}</strong>
      </span>
      <span class="meta-pill">
       Hóa đơn:
       <strong>{{ context.invoiceCode || 'Chưa có' }}</strong>
       <span class="meta-sub-status">({{ formatInvoiceStatus(context.invoiceStatus) }})</span>
      </span>
     </div>
    </div>
    <div class="header-actions">
     <button type="button" class="btn btn-secondary" :disabled="busy" @click="load">
      {{ draft.length ? '🔄 Bỏ thay đổi & Tải lại' : '🔄 Tải lại hồ sơ' }}
     </button>
    </div>
   </div>
  </div>

  <div v-if="busy" class="alert alert-info" role="status">Đang xử lý…</div>
  <div v-if="error" class="alert alert-error" role="alert">{{ error }}</div>
  <div v-if="message" class="alert alert-success" role="status">{{ message }}</div>

  <template v-if="context">
   <section v-if="!editable && context.prescription" class="card prescription-view-card" aria-label="Đơn thuốc đã lưu">
    <div class="card-header">
     <div class="code-wrap">
      <span class="badge badge-info">ĐÃ LƯU</span>
      <h2>{{ context.prescription.prescriptionCode }}</h2>
     </div>
     <div class="card-header-badges">
      <span v-if="context.prescription.isCancelled" class="badge badge-danger">ĐÃ HỦY</span>
      <span v-else class="badge badge-success">{{ context.prescription.items.length }} loại thuốc</span>
     </div>
    </div>
    <p v-if="context.prescription.isCancelled" class="alert alert-error">Đơn đã hủy; không dùng để cấp phát hoặc tra cứu QR.</p>
    <div class="diagnosis-box">
     <strong>Chẩn đoán kê đơn:</strong> {{ context.prescription.diagnosis }}
    </div>
    <div class="table-wrap">
     <table class="prescription-table">
      <thead>
       <tr>
        <th class="col-stt">#</th>
        <th>Thuốc / Hàm lượng</th>
        <th class="text-center">Số lượng</th>
        <th class="text-right">Đơn giá</th>
        <th>Cách dùng &amp; Liều lượng</th>
       </tr>
      </thead>
      <tbody>
       <tr v-for="(line, idx) in context.prescription.items" :key="line.id">
        <td class="col-stt">{{ idx + 1 }}</td>
        <td>
         <div class="drug-name">{{ line.medicineName }}</div>
         <div v-if="line.strength" class="drug-strength">{{ line.strength }}</div>
        </td>
        <td class="text-center">
         <span class="qty-chip">{{ line.quantity }} {{ line.unit }}</span>
        </td>
        <td class="text-right price-cell">{{ money(line.unitPrice) }}</td>
        <td>
         <div class="usage-text">{{ line.usageInstructions }}</div>
         <small v-if="line.treatmentDays" class="days-tag">Thời gian: {{ line.treatmentDays }} ngày</small>
        </td>
       </tr>
      </tbody>
     </table>
    </div>
    <div class="advice-block" v-if="context.prescription.doctorAdvice || context.prescription.revisitDate">
     <p v-if="context.prescription.doctorAdvice"><strong>Lời dặn của nha sĩ:</strong> {{ context.prescription.doctorAdvice }}</p>
     <p v-if="context.prescription.revisitDate"><strong>Hẹn tái khám:</strong> {{ context.prescription.revisitDate }}</p>
    </div>
   </section>

   <div v-if="!editable" class="info-banner">
    {{ context.prescription ? 'Đơn chỉ đọc với quyền hoặc trạng thái hiện tại.' : 'Chưa có đơn thuốc. Chỉ nha sĩ phụ trách kê đơn khi ca khám cho phép.' }}
   </div>

   <details v-if="auth.role !== 'PATIENT' && context.prescription && !context.prescription.isCancelled" class="rx-saved-tools" :open="auth.role !== 'DENTIST'" @toggle="updateSavedTools">
    <summary>Thao tác với đơn đã lưu</summary>
    <div class="prescription-management-strip" :class="{ 'prescription-management-strip--dentist': auth.role === 'DENTIST' }">
     <section :class="auth.role === 'DENTIST' ? 'rx-preview-column' : 'rx-tool-card'" aria-label="Xem và in đơn thuốc">
      <h2 class="rx-tool-heading">{{ auth.role === 'DENTIST' ? 'Xem trước đơn thuốc' : 'In và lưu PDF đơn thuốc A5' }}</h2>
      <PrescriptionPrint
       v-if="auth.role !== 'DENTIST' || savedToolsOpen"
       :visit-id="visitId"
       :prescription-id="context.prescription.id"
       :prescription-version="context.prescription.version"
       :blocked="busy || needsReview"
       :inline-preview="auth.role === 'DENTIST'"
      >
       <template v-if="auth.role === 'DENTIST'" #actions>
        <div ref="cancelPrescriptionTarget" class="rx-cancel-target" />
       </template>
      </PrescriptionPrint>
     </section>
     <div :class="{ 'rx-saved-side': auth.role === 'DENTIST', 'rx-saved-side--flat': auth.role !== 'DENTIST' }">
      <PrescriptionHandover :visit-id="visitId" :prescription-id="context.prescription.id" :prescription-version="context.prescription.version" :blocked="busy || needsReview" @changed="load" />
      <PrescriptionQr v-if="auth.role !== 'DENTIST'" :visit-id="visitId" :prescription-version="context.prescription.version" />
      <PrescriptionLifecycle
       :visit-id="visitId"
       :prescription="context.prescription"
       :can-cancel="context.canCancel === true"
       :blocked="busy || needsReview"
       :cancel-target="cancelPrescriptionTarget"
       @changed="load"
      />
     </div>
    </div>
   </details>
   <PrescriptionStockAvailability
    v-if="editable"
    :visit-id="visitId"
    :medicine-ids="stockMedicineIds"
    v-slot="{ stockById, loading: stockLoading, error: stockError, reload: reloadStock }"
   >
    <div class="prescription-meta-notice">
     <strong>{{ context.prescription?.prescriptionCode || 'Đơn thuốc mới' }}</strong> · Chỉ lưu sau khi kiểm tra xem trước và xác nhận hợp lệ.
    </div>
    
    <details v-if="context.allergies.length" open class="alert alert-warning allergy-box">
     <summary class="allergy-box-heading">
      Tiền sử dị ứng <span>{{ context.allergies.length }} mục ghi nhận</span>
     </summary>
     <ul
      class="allergy-list"
      :class="{ 'allergy-list--multiple': context.allergies.length >= 2 }"
      :tabindex="context.allergies.length >= 2 ? 0 : undefined"
      aria-label="Danh sách dị ứng"
     >
      <li v-for="a in context.allergies" :key="a.id">
       <strong>{{ a.name }}</strong>
       <span v-if="a.detail" class="allergy-detail">{{ a.detail }}</span>
      </li>
     </ul>
    </details>
    <div v-else class="alert alert-neutral">
     ℹ️ Chưa ghi nhận tiền sử dị ứng trong hồ sơ bệnh nhân.
    </div>

    <div class="rx-workspace">
    <section class="card drug-search-card" aria-label="Tra cứu và thêm thuốc">
     <div class="card-header">
      <h3>Thêm thuốc vào đơn</h3>
      <button class="btn btn-secondary btn-sm" :disabled="busy || needsReview || draft.length > 0" @click="repeat">
       📋 Nạp từ đơn gần nhất
      </button>
     </div>
     <form @submit.prevent="search(1)" class="search-bar">
      <div class="search-input-wrap">
       <label for="drug-search-input">Tìm thuốc hoạt động (tên thuốc hoặc hoạt chất)</label>
       <input id="drug-search-input" v-model="keyword" maxlength="200" placeholder="Nhập tên thuốc..." :disabled="busy || needsReview" />
      </div>
      <button type="submit" class="btn btn-primary" :disabled="busy || needsReview">Tìm kiếm</button>
      <button v-if="keyword || appliedKeyword" type="button" class="btn btn-secondary" :disabled="busy || needsReview" @click="clearMedicineSearch">Xóa lọc</button>
     </form>

     <div v-if="stockMedicineIds.length" class="stock-toolbar">
      <small>Tồn tham khảo. Hệ thống kiểm lại tồn khi giao thuốc.</small>
      <button type="button" class="btn btn-secondary btn-sm" :disabled="stockLoading" @click="reloadStock">Làm mới tồn</button>
     </div>
     <small v-if="stockError" class="warning-text" role="status">{{ stockError }}</small>
     <p v-if="medicines.length && stockLoading" class="rx-empty" role="status">Đang đối chiếu tồn thuốc…</p>
     <ul v-else-if="medicines.some(m => showCatalogMedicine(stockById(m.id)))" class="choices-list" tabindex="0" aria-label="Kết quả tìm thuốc">
      <li v-for="m in medicines.filter(item => showCatalogMedicine(stockById(item.id)))" :key="m.id" class="choice-item">
       <div class="choice-info">
        <strong class="choice-name">{{ m.name }} {{ m.strength || '' }}</strong>
        <span class="choice-meta">{{ m.code }} · {{ m.activeIngredient || 'Chưa ghi hoạt chất' }} · {{ money(m.unitPrice) }}/{{ m.unit }}</span>
        <span class="medicine-stock">Tồn thuốc: {{ stockLabel(stockById(m.id), stockLoading) }}</span>
        <span v-if="matchedAllergies(m.name, m.activeIngredient).length" class="allergy-choice-warning">
         ⚠️ Cảnh báo dị ứng: {{ matchedAllergies(m.name, m.activeIngredient).join(', ') }}
        </span>
       </div>
       <button class="btn btn-outline-primary btn-sm" :disabled="busy || needsReview || draft.length >= 10 || draft.some(d => d.medicineId === m.id)" @click="add(m)">
        + Chọn thuốc
       </button>
      </li>
     </ul>
     <p v-else-if="medicines.length" class="rx-empty">Thuốc trên trang này đã hết tồn.</p>
     <p v-else-if="!busy && !error" class="rx-empty">
      {{ appliedKeyword ? 'Không tìm thấy thuốc phù hợp.' : 'Chưa có thuốc đang hoạt động trong danh mục.' }}
     </p>
     <div v-if="medicines.length" class="pagination-bar">
      <button class="btn btn-secondary btn-sm" :disabled="busy || needsReview || medicinePage <= 1" @click="search(medicinePage - 1, appliedKeyword)">Trang trước</button>
      <span class="page-indicator">Trang {{ medicinePage }}</span>
      <button class="btn btn-secondary btn-sm" :disabled="busy || needsReview || !hasNext" @click="search(medicinePage + 1, appliedKeyword)">Trang sau</button>
     </div>
     <a v-if="draft.length && !hasCurrentPreview" href="#rx-editor" class="rx-editor-link">Đến đơn đang soạn ({{ draft.length }}) ↓</a>
    </section>

    <div class="rx-order">
    <form v-show="!hasCurrentPreview" id="rx-editor" @submit.prevent="previewOrder" class="card editor-card">
     <div class="card-header">
      <h3>Đơn đang soạn <small>{{ draft.length }}/10 loại thuốc</small></h3>
      <button type="submit" class="btn btn-primary" :disabled="busy || needsReview">Kiểm tra và xem trước</button>
     </div>
     <div class="form-group">
      <label for="form-diag">Chẩn đoán trên đơn thuốc (bắt buộc)</label>
      <textarea id="form-diag" v-model="form.diagnosis" required maxlength="500" placeholder="Nhập chẩn đoán lâm sàng..." :disabled="busy || needsReview" @input="invalidate" />
     </div>

     <p v-if="!draft.length" class="rx-empty">Chưa chọn thuốc. Tìm theo tên hoặc hoạt chất để thêm vào đơn.</p>
     <div v-else class="draft-items-list" :class="{ 'draft-items-list--scroll': draft.length >= 2 }" :tabindex="draft.length >= 2 ? 0 : undefined" role="region" aria-label="Thuốc trong đơn đang soạn">
      <article v-for="(line, index) in draft" :key="line.medicineId" class="draft-line-card">
       <div class="line-header">
        <div>
         <h4 class="line-title">{{ line.name }} {{ line.strength || '' }}</h4>
         <div class="line-meta">{{ line.code }} · {{ line.activeIngredient || 'Chưa ghi hoạt chất' }} · {{ money(line.unitPrice) }}/{{ line.unit }}</div>
         <div class="medicine-stock">Tồn thuốc: {{ stockLabel(stockById(line.medicineId), stockLoading) }}</div>
         <p v-if="draftStockWarning(line, stockById(line.medicineId))" class="warning-text stock-line-warning">
          {{ draftStockWarning(line, stockById(line.medicineId)) }}
         </p>
         <p v-if="matchedAllergies(line.name, line.activeIngredient).length" class="warning-text allergy-line-warning">
          ⚠️ Trùng tiền sử dị ứng ({{ matchedAllergies(line.name, line.activeIngredient).join(', ') }}) — cần xác nhận lý do chuyên môn khi xem trước.
         </p>
        </div>
        <button type="button" class="btn btn-outline-danger btn-sm" :disabled="busy || needsReview" @click="remove(index)">
         🗑️ Bỏ thuốc
        </button>
       </div>
       <div v-if="!line.active" class="alert alert-error line-alert">
        Thuốc này đã ngừng dùng/chưa có giá; bỏ dòng và chọn thuốc hoạt động.
       </div>
       <div class="line-grid">
        <div class="form-group">
         <label>Số lượng ({{ line.unit }})</label>
         <input v-model="line.quantity" type="number" required min="1" max="100" step="1" :disabled="busy || needsReview" @input="invalidate" />
         <small v-if="Number(line.quantity) > 30" class="warning-text">⚠️ Số lượng trên 30; vui lòng kiểm tra lại.</small>
        </div>
        <div class="form-group">
         <label>Số ngày dùng (1–30)</label>
         <input v-model="line.treatmentDays" type="number" min="1" max="30" step="1" placeholder="VD: 5" :disabled="busy || needsReview" @input="invalidate" />
        </div>
        <div class="form-group col-full">
         <label>Cách dùng & Liều lượng</label>
         <textarea v-model="line.usageInstructions" required maxlength="500" placeholder="VD: Uống ngày 2 lần, mỗi lần 1 viên sau ăn..." :disabled="busy || needsReview" @input="invalidate" />
        </div>
       </div>
       <div class="line-footer">
        <span>Thành tiền: <strong class="line-sum">{{ lineTotal(line) }}</strong></span>
       </div>
      </article>
     </div>

     <details class="rx-extra-fields" :open="Boolean(context.prescription?.doctorAdvice || context.prescription?.revisitDate)">
      <summary>Lời dặn và ngày tái khám</summary>
     <div class="form-group">
      <label for="form-advice">Lời dặn chung cho bệnh nhân</label>
      <textarea id="form-advice" v-model="form.doctorAdvice" maxlength="1000" placeholder="Lời dặn về chế độ ăn uống, kiêng cữ..." :disabled="busy || needsReview" @input="invalidate" />
     </div>
     <div class="form-group">
      <label for="form-revisit">Ngày hẹn tái khám (tùy chọn)</label>
      <input id="form-revisit" v-model="form.revisitDate" type="date" :disabled="busy || needsReview" @input="invalidate" />
      <small class="helper-text">Ngày hẹn này ghi trên đơn; không tự tạo lịch hẹn.</small>
     </div>

     </details>
    </form>

    <section v-if="hasCurrentPreview && preview" ref="previewPanel" tabindex="-1" class="card preview-card" aria-label="Xác nhận kê đơn">
     <div class="card-header">
      <h3>Kiểm tra viện phí & Cảnh báo an toàn</h3>
      <button type="button" class="btn btn-secondary btn-sm" :disabled="busy" @click="invalidate">Quay lại chỉnh đơn</button>
     </div>
     <dl class="fee-summary-grid">
      <dt>Tiền dịch vụ:</dt>
      <dd>{{ money(preview.servicesTotal) }}</dd>
      <dt>Tiền thuốc:</dt>
      <dd>{{ money(preview.medicineTotal) }}</dd>
      <dt>Chiết khấu hiện tại:</dt>
      <dd class="discount-val">-{{ money(preview.discountAmount) }}</dd>
      <dt class="final-lbl">Tổng phải trả:</dt>
      <dd class="final-val">{{ money(preview.finalAmount) }}</dd>
     </dl>

     <div v-for="warning in preview.allergyWarnings" :key="warning.medicineId" class="alert alert-warning allergy-alert-box">
      <p class="warning-title">⚠️ Thuốc {{ drugName(warning.medicineId) }} trùng mục dị ứng: {{ warning.allergyNames.join(', ') }}</p>
      <label class="checkbox-label">
       <input v-model="approvals[warning.medicineId]!.confirmed" type="checkbox" :disabled="busy || needsReview" />
       <span>Tôi xác nhận quyết định chuyên môn vẫn kê thuốc này</span>
      </label>
      <div class="form-group mt-2">
       <label>Lý do chuyên môn (5–500 ký tự)</label>
       <textarea v-model="approvals[warning.medicineId]!.reason" minlength="5" maxlength="500" placeholder="Giải thích lý do y khoa..." :disabled="busy || needsReview" />
      </div>
     </div>

     <div v-if="preview.duplicateIngredients.length" class="alert alert-warning">
      <label class="checkbox-label">
       <input v-model="duplicateConfirmed" type="checkbox" :disabled="busy || needsReview" />
       <span>Tôi đã kiểm tra các thuốc trùng hoạt chất: {{ preview.duplicateIngredients.join(', ') }}</span>
      </label>
     </div>

     <div class="confirm-box">
      <label class="checkbox-label">
       <input v-model="confirmed" type="checkbox" :disabled="busy || needsReview" />
       <span>Tôi đã kiểm tra đơn, cảnh báo lâm sàng và viện phí trước khi lưu</span>
      </label>
     </div>
     <button class="btn btn-success" :disabled="busy || needsReview || !confirmed" @click="save">
      💾 Lưu đơn thuốc và đồng bộ hóa đơn
     </button>
    </section>

    </div>
    </div>
    <div v-if="needsReview" class="alert alert-error" role="alert">
     Tải lại hồ sơ và đối chiếu kết quả trước khi gửi tiếp.
    </div>
   </PrescriptionStockAvailability>
  </template>
 </main>
</template>
<script setup lang="ts">
import { computed, onMounted, onUnmounted, reactive, ref, watch } from 'vue';
import { useRoute } from 'vue-router';
import PrescriptionQr from '@/components/PrescriptionQr.vue';
import PrescriptionHandover from '@/components/PrescriptionHandover.vue';
import PrescriptionPrint from '@/components/PrescriptionPrint.vue';
import PrescriptionLifecycle from '@/components/PrescriptionLifecycle.vue';
import PrescriptionStockAvailability from '@/components/PrescriptionStockAvailability.vue';
import type { MedicineAvailability } from '@/services/medicineStock';
import { useAuthStore } from '@/stores/auth';
import { prescriptionsService, type RxContext, type RxMedicine, type RxPreview, type RxRequest } from '@/services/prescriptions';
import { formatVndBigInt } from '@/utils/formatters';
import { formatVisitStatus as formatVisitStatusLabel } from '@/utils/statusLabels';
interface DraftLine { medicineId: number; medicineVersion: number; code: string; name: string; activeIngredient: string | null; strength: string | null; unit: string; unitPrice: string; quantity: string | number; usageInstructions: string; treatmentDays: string | number; active: boolean }
const route = useRoute(), auth = useAuthStore();
const portalPrefix = computed(() => auth.role === 'PATIENT' ? '/patient' : '/management');
const visitId = computed(() => { const text = String(route.params.visitId ?? ''); const id = Number(text); return /^\d+$/.test(text) && Number.isSafeInteger(id) && id > 0 && id <= 2147483647 ? id : 0; });
const queueEntryIdParam = computed(() => {
  const raw = route.query?.queueEntryId;
  return typeof raw === 'string' && /^\d+$/.test(raw) ? raw : null;
});
const returnTimelinePatientId = computed(() => {
  if (route.query?.returnTo !== 'timeline') return null;
  const raw = route.query?.patientId;
  if (typeof raw !== 'string' || !/^\d+$/.test(raw)) return null;
  const parsed = Number(raw);
  return Number.isSafeInteger(parsed) && parsed > 0 && parsed <= 2147483647 ? String(parsed) : null;
});
const preExamOrigin = computed(() => {
  if (route.query?.from !== 'pre-exam' || !['ADMIN', 'ASSISTANT'].includes(auth.role)) return null;
  const pq = typeof route.query?.preQueueEntryId === 'string' && /^\d+$/.test(route.query.preQueueEntryId) ? route.query.preQueueEntryId : null;
  const pv = typeof route.query?.preVisitId === 'string' && /^\d+$/.test(route.query.preVisitId) ? route.query.preVisitId : null;
  return { preQueueEntryId: pq, preVisitId: pv };
});
const visitNavQuery = computed(() => {
  const query: Record<string, string> = {};
  if (queueEntryIdParam.value) query.queueEntryId = queueEntryIdParam.value;
  if (returnTimelinePatientId.value) {
    query.returnTo = 'timeline';
    query.patientId = returnTimelinePatientId.value;
    if (preExamOrigin.value) {
      query.from = 'pre-exam';
      if (preExamOrigin.value.preQueueEntryId && preExamOrigin.value.preVisitId) {
        query.preQueueEntryId = preExamOrigin.value.preQueueEntryId;
        query.preVisitId = preExamOrigin.value.preVisitId;
      }
    }
  }
  return Object.keys(query).length ? query : undefined;
});
const clinicalBackLocation = computed(() => {
  if (returnTimelinePatientId.value) {
    const query: Record<string, string> = { tab: 'timeline' };
    if (preExamOrigin.value) {
      query.returnTo = 'pre-exam';
      if (preExamOrigin.value.preQueueEntryId && preExamOrigin.value.preVisitId) {
        query.queueEntryId = preExamOrigin.value.preQueueEntryId;
        query.visitId = preExamOrigin.value.preVisitId;
      }
    }
    return { path: `${portalPrefix.value}/patients/${returnTimelinePatientId.value}`, query };
  }
  if (['ADMIN', 'DENTIST'].includes(auth.role)) {
    return queueEntryIdParam.value && visitId.value > 0
      ? { path: '/management/clinical/diagnosis', query: { queueEntryId: queueEntryIdParam.value, visitId: String(visitId.value) } }
      : '/management/clinical/diagnosis';
  }
  if (auth.role === 'PATIENT') return '/patient/my-record';
  return '/management/queue/today';
});
const clinicalBackLabel = computed(() => {
  if (returnTimelinePatientId.value) return '← Quay lại Lịch sử khám';
  if (['ADMIN', 'DENTIST'].includes(auth.role)) return '← Quay lại khám bệnh';
  if (auth.role === 'PATIENT') return '← Hồ sơ của tôi';
  return '← Hàng đợi hôm nay';
});
const context = ref<RxContext | null>(null), draft = ref<DraftLine[]>([]), medicines = ref<RxMedicine[]>([]), keyword = ref(''), medicinePage = ref(1), hasNext = ref(false);
const stockMedicineIds = computed(() => [...new Set([...medicines.value.map(m => m.id), ...draft.value.map(line => line.medicineId)])]);
function showCatalogMedicine(stock: MedicineAvailability | undefined) {
 return stock?.onHand !== 0;
}
function stockLabel(stock: MedicineAvailability | undefined, loading: boolean) {
 return stock ? `${stock.onHand} ${stock.unit}` : loading ? 'Đang tải…' : 'Chưa xác minh';
}
function draftStockWarning(line: DraftLine, stock: MedicineAvailability | undefined) {
 if (!stock) return '';
 if (line.unit !== stock.unit) return 'Đơn vị tồn đã thay đổi. Vui lòng đối chiếu lại thuốc.';
 const quantity = Number(line.quantity);
 return Number.isInteger(quantity) && quantity > stock.onHand ? `Thiếu tồn so với ${quantity} cần kê. Vẫn có thể lưu đơn.` : '';
}
const appliedKeyword = ref('');
const busy = ref(false), error = ref(''), message = ref(''), needsReview = ref(false), preview = ref<RxPreview | null>(null), previewKey = ref(''), confirmed = ref(false), duplicateConfirmed = ref(false);
const previewPanel = ref<HTMLElement | null>(null);
const savedToolsOpen = ref(false);
const cancelPrescriptionTarget = ref<HTMLElement | null>(null);
function updateSavedTools(event: Event) {
 savedToolsOpen.value = (event.currentTarget as HTMLDetailsElement).open;
}
const hasCurrentPreview = computed(() => Boolean(preview.value && previewKey.value === contentKey()));
const approvals = reactive<Record<number, { confirmed: boolean; reason: string }>>({});
const form = reactive({ diagnosis: '', doctorAdvice: '', revisitDate: '' });
let generation = 0, searchVersion = 0, disposed = false;
const identity = () => `${visitId.value}/${auth.user?.userId}/${auth.role}`;
const loadedIdentity = ref('');
const editable = computed(() => context.value?.canEdit === true && loadedIdentity.value === identity() && auth.role === 'DENTIST' && context.value.dentistId === auth.user?.userId);
function contentKey() { return JSON.stringify({ ...form, items: draft.value.map(d => ({ ...d })) }); }
function invalidate() { preview.value = null; previewKey.value = ''; confirmed.value = false; duplicateConfirmed.value = false; Object.keys(approvals).forEach(k => { delete approvals[Number(k)]; }); }
function clear() { savedToolsOpen.value = false; context.value = null; draft.value = []; medicines.value = []; keyword.value = ''; appliedKeyword.value = ''; medicinePage.value = 1; Object.assign(form, { diagnosis: '', doctorAdvice: '', revisitDate: '' }); invalidate(); hasNext.value = false; loadedIdentity.value = ''; }
function alive(ticket: number, actor: string) { return !disposed && ticket === generation && actor === identity(); }
function prescriptionConflict(cause: unknown, fallback: string) {
 const response = (cause as { response?: { data?: { code?: unknown; message?: unknown } } } | null)?.response?.data;
 return response?.code === 'RX_003' && typeof response.message === 'string' && response.message.length <= 300
  ? response.message
  : fallback;
}
async function load() {
 if (disposed || busy.value || !visitId.value || !['ADMIN', 'DENTIST', 'RECEPTIONIST', 'ASSISTANT', 'PATIENT'].includes(auth.role)) return false;
 const ticket = ++generation, actor = identity(); searchVersion++; busy.value = true; error.value = ''; message.value = ''; clear();
 try {
  const data = await prescriptionsService.context(visitId.value);
  if (!alive(ticket, actor)) return false;
  if (data.visitId !== visitId.value || !Array.isArray(data.allergies)) throw Error('Invalid context');
  context.value = data; loadedIdentity.value = actor; needsReview.value = false;
  form.diagnosis = data.prescription?.diagnosis ?? data.visitDiagnosis; form.doctorAdvice = data.prescription?.doctorAdvice ?? ''; form.revisitDate = data.prescription?.revisitDate ?? '';
  draft.value = (data.prescription?.items ?? []).map(l => ({ medicineId: l.medicineId, medicineVersion: l.medicineVersion, code: l.medicineCode, name: l.medicineName, activeIngredient: l.activeIngredient, strength: l.strength, unit: l.unit, unitPrice: l.unitPrice, quantity: String(l.quantity), usageInstructions: l.usageInstructions, treatmentDays: l.treatmentDays === null ? '' : String(l.treatmentDays), active: l.medicineActive }));
 } catch { if (alive(ticket, actor)) { error.value = 'Không tải được đơn hoặc không có quyền xem ca khám. Tải lại để đối chiếu.'; needsReview.value = true; } return false; }
 finally { if (alive(ticket, actor)) busy.value = false; }
 if (editable.value) await search();
 return alive(ticket, actor);
}
async function search(page = 1, term = keyword.value.trim()) {
 if (disposed || !editable.value || busy.value || needsReview.value || term.length > 200 || !Number.isInteger(page) || page < 1 || page > 1000000) return;
 const ticket = generation, searchTicket = ++searchVersion, actor = identity(); busy.value = true; error.value = ''; medicines.value = [];
 try {
  const data = await prescriptionsService.medicines(visitId.value, term, page);
  if (!alive(ticket, actor) || searchTicket !== searchVersion) return;
  medicines.value = data.items; medicinePage.value = data.page; hasNext.value = data.hasNextPage; appliedKeyword.value = term;
 } catch { if (alive(ticket, actor)) error.value = 'Không tìm được thuốc. Tải lại nếu ca khám hoặc danh mục vừa thay đổi.'; }
 finally { if (alive(ticket, actor)) busy.value = false; }
}
function clearMedicineSearch() {
 keyword.value = '';
 return search();
}
function add(medicine: RxMedicine) {
 if (disposed || !editable.value || busy.value || needsReview.value || draft.value.length >= 10 || draft.value.some(d => d.medicineId === medicine.id)) return;
 const m = medicines.value.find(x => x.id === medicine.id); if (!m) return;
 draft.value.push({ medicineId: m.id, medicineVersion: m.version, code: m.code, name: m.name, activeIngredient: m.activeIngredient, strength: m.strength, unit: m.unit, unitPrice: m.unitPrice, quantity: '', usageInstructions: m.defaultUsageInstruction ?? '', treatmentDays: '', active: true }); invalidate();
}
function remove(index: number) { if (!disposed && editable.value && !busy.value && !needsReview.value && index >= 0 && index < draft.value.length) { draft.value.splice(index, 1); invalidate(); } }
async function repeat() {
 if (disposed || !editable.value || busy.value || needsReview.value || draft.value.length || !context.value) return;
 const ticket = generation, actor = identity(); busy.value = true; error.value = '';
 try {
  const result = await prescriptionsService.latest(context.value.patientId, visitId.value);
  if (!alive(ticket, actor)) return;
  if (!Array.isArray(result.items) || result.items.length < 1 || result.items.length > 10) throw Error('Invalid repeat');
  draft.value = result.items.map(l => ({ medicineId: l.medicineId, medicineVersion: l.currentMedicine?.version ?? 0, code: l.currentMedicine?.code ?? '', name: l.currentMedicine?.name ?? `Thuốc #${l.medicineId} không còn được chọn`, activeIngredient: l.currentMedicine?.activeIngredient ?? null, strength: l.currentMedicine?.strength ?? null, unit: l.currentMedicine?.unit ?? '', unitPrice: l.currentMedicine?.unitPrice ?? '0', quantity: String(l.quantity), usageInstructions: l.usageInstructions, treatmentDays: l.treatmentDays === null ? '' : String(l.treatmentDays), active: !!l.currentMedicine }));
  invalidate(); message.value = `Đã nạp ${result.sourceCode} để kiểm tra; chưa lưu đơn mới.`;
 } catch { if (alive(ticket, actor)) error.value = 'Chưa có đơn trước phù hợp để nạp hoặc ca khám không còn cho phép. Có thể kê thủ công.'; }
 finally { if (alive(ticket, actor)) busy.value = false; }
}
function valid() {
 const date = form.revisitDate ? Date.parse(form.revisitDate) : null;
 if (!form.diagnosis.trim() || form.diagnosis.length > 500 || form.doctorAdvice.length > 1000 || draft.value.length < 1 || draft.value.length > 10 || new Set(draft.value.map(d => d.medicineId)).size !== draft.value.length ||
  form.revisitDate && (date === null || !Number.isFinite(date) || new Date(date).toISOString().slice(0, 10) !== form.revisitDate) || draft.value.some(d => !d.active || d.medicineVersion <= 0 || !/^[0-9]+$/.test(String(d.quantity)) || Number(d.quantity) < 1 || Number(d.quantity) > 100 || !d.usageInstructions.trim() || d.usageInstructions.length > 500 || d.treatmentDays !== '' && (!/^[0-9]+$/.test(String(d.treatmentDays)) || Number(d.treatmentDays) < 1 || Number(d.treatmentDays) > 30) || !/^[0-9]{1,18}$/.test(d.unitPrice))) {
  error.value = 'Kiểm tra chẩn đoán, 1–10 thuốc hoạt động, số lượng 1–100, cách dùng và số ngày tùy chọn 1–30.'; return false;
 }
 const total = draft.value.reduce((n, d) => n + BigInt(d.unitPrice) * BigInt(d.quantity), 0n);
 if (total > 999999999999999999n) { error.value = 'Tổng tiền thuốc vượt giới hạn lưu trữ.'; return false; }
 return true;
}
function request(): RxRequest { return { expectedVersion: context.value?.prescription?.version ?? 0, diagnosis: form.diagnosis.trim(), doctorAdvice: form.doctorAdvice.trim() || null, revisitDate: form.revisitDate || null, duplicateIngredientConfirmed: duplicateConfirmed.value,
 items: draft.value.map(d => ({ medicineId: d.medicineId, medicineVersion: d.medicineVersion, quantity: Number(d.quantity), usageInstructions: d.usageInstructions.trim(), treatmentDays: d.treatmentDays === '' ? null : Number(d.treatmentDays), allergyConfirmed: approvals[d.medicineId]?.confirmed ?? false, allergyOverrideReason: approvals[d.medicineId]?.reason.trim() || null })) }; }
async function previewOrder() {
 if (disposed || !editable.value || busy.value || needsReview.value || !valid()) return;
 const ticket = generation, actor = identity(), key = contentKey(), body = request(); busy.value = true; error.value = ''; invalidate();
 try {
  const data = await prescriptionsService.preview(visitId.value, body);
  if (!alive(ticket, actor) || key !== contentKey()) return;
  if (!/^[A-Fa-f0-9]{64}$/.test(data.token) || !Array.isArray(data.allergyWarnings) || !Array.isArray(data.duplicateIngredients)) throw Error('Invalid preview');
  preview.value = data; previewKey.value = key; for (const warning of data.allergyWarnings) approvals[warning.medicineId] = { confirmed: false, reason: '' };
 } catch (cause) { if (alive(ticket, actor)) { error.value = prescriptionConflict(cause, 'Không xem trước được. Tải lại để đối chiếu thông tin ca và đơn thuốc.'); needsReview.value = true; } }
 finally { if (alive(ticket, actor)) busy.value = false; }
}
async function save() {
 if (disposed || !editable.value || busy.value || needsReview.value || !confirmed.value || !preview.value || previewKey.value !== contentKey() || !valid()) return;
 if (preview.value.allergyWarnings.some(w => !approvals[w.medicineId]?.confirmed || (approvals[w.medicineId]?.reason.trim().length ?? 0) < 5 || (approvals[w.medicineId]?.reason.trim().length ?? 0) > 500) || preview.value.duplicateIngredients.length && !duplicateConfirmed.value) { error.value = 'Xác nhận từng cảnh báo; lý do ghi đè dị ứng cần từ 5 đến 500 ký tự.'; return; }
 const ticket = generation, actor = identity(), creating = !context.value!.prescription, expectedId = context.value!.prescription?.id, expectedVersion = (context.value!.prescription?.version ?? 0) + 1;
 const body = { ...request(), previewToken: preview.value.token }; busy.value = true; error.value = '';
 try {
  const data = await prescriptionsService.save(visitId.value, creating, body);
  if (!alive(ticket, actor)) return;
  if (data.visitId !== visitId.value || data.doctorId !== auth.user?.userId || data.version !== expectedVersion || !Number.isInteger(data.id) || data.id <= 0 || expectedId && data.id !== expectedId) throw Error('Invalid saved order');
  busy.value = false; const loaded = await load();
  if (!disposed && actor === identity()) message.value = loaded ? 'Đã lưu đơn và đồng bộ tiền thuốc vào hóa đơn chung.' : 'Đã lưu đơn nhưng chưa tải được bản đối chiếu. Vui lòng tải lại.';
 } catch (cause) { if (alive(ticket, actor)) { needsReview.value = true; confirmed.value = false; error.value = prescriptionConflict(cause, 'Chưa xác minh kết quả lưu. Tải lại hồ sơ để đối chiếu trước khi gửi tiếp.'); } }
 finally { if (alive(ticket, actor)) busy.value = false; }
}
function money(value: string) { return formatVndBigInt(value, '—'); }
const invoiceStatuses: Record<string, string> = { Draft: 'Nháp', Pending: 'Chờ thanh toán', Unpaid: 'Chờ thanh toán', PendingPayment: 'Chờ thanh toán', PartiallyPaid: 'Thanh toán một phần', Partial: 'Thanh toán một phần', Paid: 'Đã thanh toán', Cancelled: 'Đã hủy', Canceled: 'Đã hủy', PartiallyRefunded: 'Đã hoàn một phần', Refunded: 'Đã hoàn toàn bộ' };
function formatVisitStatus(status: string | null | undefined) { return formatVisitStatusLabel(status, 'Chưa rõ'); }
function formatInvoiceStatus(status: string | null | undefined) { return status ? (invoiceStatuses[status] ?? status) : 'Chưa lập'; }
function visitStatusClass(status: string | null | undefined) {
  if (status === 'Completed') return 'status-completed';
  if (status === 'Cancelled') return 'status-cancelled';
  if (status === 'Correcting') return 'status-correcting';
  return 'status-active';
}
function lineTotal(line: DraftLine) { return /^[0-9]+$/.test(String(line.quantity)) ? money(String(BigInt(line.unitPrice) * BigInt(line.quantity))) : '—'; }
function drugName(id: number) { return draft.value.find(d => d.medicineId === id)?.name ?? `#${id}`; }
const CROSS_ALLERGY_FAMILIES: Array<{ triggers: string[]; drugs: string[] }> = [
 { triggers: ['penicillin', 'penicilin'], drugs: ['penicillin', 'penicilin', 'amoxicillin', 'amoxicilin', 'ampicillin', 'ampicilin', 'augmentin', 'piperacillin', 'oxacillin', 'cloxacillin'] },
 { triggers: ['beta lactam', 'betalactam'], drugs: ['penicillin', 'penicilin', 'amoxicillin', 'amoxicilin', 'ampicillin', 'ampicilin', 'augmentin', 'piperacillin', 'oxacillin', 'cloxacillin', 'cefalexin', 'cephalexin', 'cefuroxime', 'cefuroxim', 'cefixime', 'cefixim'] },
 { triggers: ['cephalosporin', 'cefalosporin'], drugs: ['cefalexin', 'cephalexin', 'cefuroxime', 'cefuroxim', 'cefixime', 'cefixim'] },
 { triggers: ['macrolid', 'erythromycin'], drugs: ['azithromycin', 'clarithromycin', 'spiramycin', 'erythromycin'] },
 { triggers: ['nsaid', 'khang viem khong steroid', 'aspirin'], drugs: ['ibuprofen', 'naproxen', 'diclofenac', 'meloxicam', 'celecoxib', 'ketorolac', 'aspirin'] },
 { triggers: ['paracetamol', 'acetaminophen'], drugs: ['paracetamol', 'acetaminophen'] },
 { triggers: ['thuoc te'], drugs: ['lidocaine', 'lidocain', 'articaine', 'articain', 'mepivacaine', 'mepivacain', 'benzocaine', 'benzocain'] },
];
function normalizeAllergyText(text: string): string {
 return text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[đĐ]/g, 'd').toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim();
}
function matchedAllergies(name: string, activeIngredient: string | null): string[] {
 const allergies = context.value?.allergies ?? [];
 if (!allergies.length) return [];
 const keys = [...(activeIngredient ?? '').split(/[\/+,;]/).map(normalizeAllergyText), normalizeAllergyText(name)].filter(Boolean);
 const matched: string[] = [];
 for (const allergy of allergies) {
  const term = normalizeAllergyText(allergy.name ?? '');
  if (!term) continue;
  const direct = keys.some(k => k.includes(term) || term.includes(k));
  const cross = CROSS_ALLERGY_FAMILIES.some(family =>
   family.triggers.some(trigger => term.includes(trigger)) &&
   keys.some(k => family.drugs.some(drug => k.includes(drug))));
  if ((direct || cross) && !matched.includes(allergy.name)) matched.push(allergy.name);
 }
 return matched;
}
watch(identity, () => { generation++; searchVersion++; busy.value = false; error.value = ''; message.value = ''; needsReview.value = true; clear(); if (!disposed) void load(); });
watch(previewPanel, panel => panel?.focus(), { flush: 'post' });
onMounted(() => load()); onUnmounted(() => { disposed = true; generation++; searchVersion++; clear(); error.value = ''; message.value = ''; });
</script>
<style scoped>
.rx-page {
  width: 100%;
  max-width: none;
  margin: 0;
  padding: 1.25rem 1.5rem;
  border-radius: 14px;
  box-sizing: border-box;
  background: #f8fafc;
  color: #1e293b;
  font-family: inherit;
}

.page-header {
  margin-bottom: 1.5rem;
}

.header-nav {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  margin-bottom: 0.75rem;
}

.nav-link {
  display: inline-flex;
  align-items: center;
  font-size: 0.9rem;
  font-weight: 600;
  color: #0284c7;
  text-decoration: none;
  padding: 0.35rem 0.65rem;
  border-radius: 6px;
  background: #e0f2fe;
  transition: all 0.15s ease-in-out;
}

.nav-link.primary-back {
  background: #176864;
  color: #ffffff;
  border: 1px solid #176864;
}

.nav-link.alt {
  background: #f0fdf4;
  color: #166534;
  border: 1px solid #bbf7d0;
}

.nav-link:hover {
  text-decoration: none;
  filter: brightness(0.95);
}

.header-main {
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  align-items: flex-end;
  gap: 1rem;
}

.header-titles {
  border-left: 4px solid #0284c7;
  padding-left: 1rem;
}

.eyebrow {
  display: block;
  font-size: 0.75rem;
  font-weight: 700;
  letter-spacing: 0.05em;
  color: #0284c7;
  text-transform: uppercase;
  margin-bottom: 0.25rem;
}

h1 {
  color: #0f2d59;
  font-size: 1.65rem;
  font-weight: 700;
  margin: 0 0 0.35rem;
  line-height: 1.3;
}

.visit-meta-tag {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  margin: 0.35rem 0 0;
}

.meta-pill {
  display: inline-flex;
  align-items: center;
  gap: 0.35rem;
  padding: 0.28rem 0.72rem;
  border-radius: 99px;
  background: #ffffff;
  border: 1px solid #dbe7f2;
  color: #475569;
  font-size: 0.84rem;
}

.meta-pill strong {
  color: #0f2d59;
}

.meta-status-text.status-completed { color: #166534; }
.meta-status-text.status-cancelled { color: #b91c1c; }
.meta-status-text.status-correcting { color: #b45309; }
.meta-status-text.status-active { color: #0369a1; }

.meta-sub-status {
  color: #64748b;
  font-weight: 600;
}

.card {
  background: #ffffff;
  border: 1px solid #dce7f0;
  border-radius: 14px;
  padding: 1.35rem 1.5rem;
  margin: 1rem 0;
  box-shadow: 0 4px 16px rgba(15, 45, 89, 0.05);
}

.card-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  flex-wrap: wrap;
  padding-bottom: 0.85rem;
  border-bottom: 1px solid #edf2f7;
  margin-bottom: 1rem;
  gap: 0.65rem;
}

.card-header h2,
.card-header h3 {
  color: #0f2d59;
  font-weight: 800;
  margin: 0;
}

.code-wrap {
  display: flex;
  align-items: center;
  gap: 0.6rem;
}

.card-header-badges {
  display: flex;
  align-items: center;
  gap: 0.45rem;
}

.badge {
  padding: 0.25rem 0.65rem;
  border-radius: 99px;
  font-size: 0.75rem;
  font-weight: 700;
}

.badge-info { background: #e0f2fe; color: #0369a1; }
.badge-danger { background: #fee2e2; color: #991b1b; }
.badge-success { background: #dcfce7; color: #166534; }

.prescription-management-strip {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 1rem;
  align-items: stretch;
  margin: 1rem 0;
}

.prescription-management-strip.prescription-management-strip--dentist {
  grid-template-columns: minmax(0, 1fr);
  margin: 0;
  padding: 1rem;
  background: #fff;
  border: 1px solid #dce7f0;
  border-radius: 0 0 12px 12px;
}
.rx-preview-column, .rx-saved-side { display: grid; align-content: start; min-width: 0; gap: 0.75rem; }
.rx-saved-side--flat { display: contents; }
.rx-saved-side > :deep(.handover),
.rx-saved-side > :deep(.lifecycle) {
  min-width: 0;
  padding: 1rem 0 0;
  border: 0;
  border-block-start: 1px solid #edf2f7;
  border-radius: 0;
  box-shadow: none;
}
@container prescription-workspace (min-width: 48rem) {
  .prescription-management-strip.prescription-management-strip--dentist {
    grid-template-columns: minmax(0, 1.5fr) minmax(0, 1fr);
    align-items: start;
  }
}
.rx-saved-tools[open]:has(.prescription-management-strip--dentist) > summary {
  border-radius: 8px 8px 0 0;
  border-block-end: 0;
}

.rx-tool-card {
  background: #ffffff;
  border: 1px solid #dce7f0;
  border-radius: 14px;
  padding: 1.25rem;
  box-shadow: 0 2px 10px rgba(15, 45, 89, 0.04);
  display: flex;
  flex-direction: column;
  gap: 0.85rem;
}

.rx-tool-heading {
  margin: 0;
  color: #0f2d59;
  font-size: 1.05rem;
  font-weight: 800;
}

.diagnosis-box {
  background: #f4f9ff;
  border: 1px solid #dceaf8;
  border-left: 4px solid #1857b6;
  padding: 0.8rem 1rem;
  border-radius: 10px;
  margin-bottom: 1rem;
  font-size: 0.94rem;
  color: #1e293b;
}

.table-wrap {
  overflow-x: auto;
  border: 1px solid #e2e8f0;
  border-radius: 12px;
  margin-bottom: 1rem;
}

.prescription-table {
  width: 100%;
  border-collapse: collapse;
  text-align: left;
}

.prescription-table th,
.prescription-table td {
  padding: 0.8rem 1rem;
  border-bottom: 1px solid #eef2f6;
  font-size: 0.91rem;
  vertical-align: top;
}

.prescription-table tbody tr:last-child td {
  border-bottom: none;
}

.prescription-table tbody tr:hover {
  background: #f8fbff;
}

.prescription-table th {
  background: #f8fafc;
  color: #334155;
  font-size: 0.78rem;
  font-weight: 700;
  text-transform: uppercase;
  letter-spacing: 0.04em;
  white-space: nowrap;
}

.col-stt {
  width: 44px;
  text-align: center;
  color: #64748b;
  font-weight: 600;
}

.drug-name {
  font-weight: 700;
  color: #0f2d59;
}

.drug-strength {
  font-size: 0.82rem;
  color: #64748b;
  margin-top: 0.15rem;
}

.qty-chip {
  display: inline-flex;
  align-items: center;
  padding: 0.2rem 0.62rem;
  border-radius: 99px;
  background: #eff6ff;
  color: #1d4ed8;
  font-weight: 700;
  font-size: 0.84rem;
  white-space: nowrap;
}

.price-cell {
  font-weight: 600;
  color: #1e293b;
  white-space: nowrap;
}

.usage-text {
  color: #1e293b;
  line-height: 1.45;
}

.days-tag {
  display: inline-block;
  margin-top: 0.3rem;
  padding: 0.12rem 0.52rem;
  border-radius: 6px;
  background: #f1f5f9;
  color: #475569;
  font-size: 0.77rem;
  font-weight: 600;
}

.advice-block {
  background: #fffbeb;
  padding: 0.85rem 1.05rem;
  border-radius: 10px;
  border: 1px solid #fde68a;
  border-left: 4px solid #f59e0b;
  font-size: 0.92rem;
  color: #78350f;
}

.advice-block p {
  margin: 0.25rem 0;
}

.info-banner {
  background: #f1f5f9;
  color: #475569;
  padding: 0.65rem 1rem;
  border: 1px solid #e2e8f0;
  border-radius: 10px;
  font-size: 0.86rem;
  margin: 0.75rem 0;
  text-align: center;
}

@media (max-width: 900px) {
  .prescription-management-strip {
    grid-template-columns: 1fr;
  }
}

.rx-page { container: prescription-workspace / inline-size; }
.rx-workspace, .rx-order { display: grid; min-width: 0; gap: 1rem; }
.rx-workspace { grid-template-columns: minmax(0, 1fr); align-items: start; }
.rx-workspace .card { margin: 0; padding: 1rem; min-width: 0; }
.rx-order .card-header small { display: block; margin-block-start: 0.25rem; font-size: 0.82rem; font-weight: 600; color: #475569; }
.rx-saved-tools, .rx-extra-fields { margin-block: 0.75rem; }
.rx-saved-tools > summary, .rx-extra-fields > summary {
  cursor: pointer; font-weight: 700; color: #176864; padding: 0.7rem 0.85rem;
  background: #f0fdfa; border: 1px solid #c6e6e2; border-radius: 8px;
}
.rx-extra-fields > summary { margin-block-end: 0.75rem; }
.rx-empty { color: #475569; margin: 0.75rem 0; }
.rx-editor-link { display: inline-block; margin-block-start: 0.75rem; color: #176864; font-weight: 700; }
.rx-workspace .choices-list { max-block-size: min(35vh, 15rem); overflow: auto; overscroll-behavior-y: contain; }
.rx-workspace .choice-info, .rx-workspace .line-header > div { min-width: 0; overflow-wrap: anywhere; }
.rx-workspace .choice-item, .rx-workspace .pagination-bar { flex-wrap: wrap; }
.rx-workspace .draft-items-list--scroll {
  max-block-size: clamp(13rem, 43dvh, 26rem);
  overflow: auto;
  overscroll-behavior-y: contain;
  scrollbar-gutter: stable;
  padding-inline-end: 0.35rem;
}
.rx-workspace .draft-items-list--scroll:focus-visible,
.rx-workspace .choices-list:focus-visible { outline: 2px solid #176864; outline-offset: 2px; }
.rx-workspace .line-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
.rx-workspace .line-grid .form-group { margin-block-end: 0; }
.rx-workspace textarea { min-height: 3.5rem; }
.rx-workspace .preview-card:focus { outline: 2px solid #176864; outline-offset: 3px; }
@container prescription-workspace (min-width: 51rem) {
  .rx-workspace { grid-template-columns: minmax(16rem, 1fr) minmax(0, 1.65fr); }
}
@container prescription-workspace (max-width: 25rem) {
  .rx-workspace .search-bar { display: grid; }
  .rx-workspace .draft-line-card { padding: 0.7rem; }
  .rx-workspace .card-header > button { width: 100%; }
}

.allergy-box {
  padding: 0.8rem 1rem;
  border-inline-start: 4px solid #dc941c;
}
.allergy-box-heading { cursor: pointer; font-size: 1rem; font-weight: 700; }
.allergy-box-heading span { margin-inline-start: 0.55rem; font-size: 0.8rem; font-weight: 600; }
.allergy-box[open] .allergy-box-heading { margin-block-end: 0.65rem; }
.allergy-list {
  display: grid;
  gap: 0.5rem;
  padding: 0;
  margin: 0;
  list-style: none;
}
.allergy-list--multiple {
  max-block-size: min(23vh, 9rem);
  overflow: auto;
  overscroll-behavior-y: contain;
  scrollbar-gutter: stable;
}
.allergy-list--multiple:focus-visible { outline: 2px solid #9b6814; outline-offset: 2px; }
.allergy-list li {
  display: grid;
  align-content: start;
  gap: 0.3rem;
  padding: 0.55rem 0.7rem;
  min-inline-size: 0;
  border: 1px solid #f0d391;
  border-radius: 8px;
  background: #fffdf7;
  overflow-wrap: anywhere;
}
.allergy-detail { color: #674a18; white-space: pre-wrap; }
@container prescription-workspace (min-width: 34rem) {
  .allergy-list--multiple { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
.prescription-meta-notice {
  font-size: 0.9rem;
  color: #64748b;
  margin: 0.5rem 0;
}

.search-bar {
  display: flex;
  gap: 0.75rem;
  align-items: flex-end;
  margin-bottom: 1rem;
}

.search-bar { flex-wrap: wrap; }
.search-input-wrap { min-width: min(12rem, 100%);
  flex: 1;
}

.choices-list {
  list-style: none;
  padding: 0;
  margin: 0.75rem 0;
  border: 1px solid #e2e8f0;
  border-radius: 8px;
  overflow: hidden;
}

.choice-item {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 1rem;
  padding: 0.75rem 1rem;
  border-bottom: 1px solid #e2e8f0;
  background: #ffffff;
}

.choice-item:last-child {
  border-bottom: none;
}

.choice-info {
  display: flex;
  flex-direction: column;
  gap: 0.2rem;
}

.choice-name {
  color: #0f2d59;
  font-size: 0.95rem;
}

.stock-toolbar { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.4rem; color: #475569; }
.medicine-stock { display: block; margin-block-start: 0.2rem; font-size: 0.82rem; font-weight: 700; color: #176864; }
.stock-line-warning { margin: 0.25rem 0 0; }
.choice-meta {
  font-size: 0.82rem;
  color: #64748b;
}

.pagination-bar {
  display: flex;
  justify-content: center;
  align-items: center;
  gap: 1rem;
  margin-top: 0.75rem;
}

.page-indicator {
  font-size: 0.9rem;
  font-weight: 600;
  color: #475569;
}

.draft-items-list {
  display: flex;
  flex-direction: column;
  gap: 1rem;
  margin-bottom: 1.25rem;
}

.draft-line-card {
  background: #f8fafc;
  border: 1px solid #cbd5e1;
  border-radius: 8px;
  padding: 1rem;
}

.line-header {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  margin-bottom: 0.75rem;
  gap: 0.5rem;
}

.line-title {
  color: #0f2d59;
  font-size: 1.05rem;
  font-weight: 700;
  margin: 0 0 0.2rem;
}

.line-meta {
  font-size: 0.82rem;
  color: #64748b;
}

.line-grid {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  gap: 0.75rem;
}

.col-full {
  grid-column: 1 / -1;
}

.line-footer {
  text-align: right;
  margin-top: 0.5rem;
  padding-top: 0.5rem;
  border-top: 1px solid #e2e8f0;
  font-size: 0.9rem;
}

.line-sum {
  color: #0f2d59;
  font-size: 1rem;
}

.fee-summary-grid {
  display: grid;
  grid-template-columns: 1fr auto;
  gap: 0.5rem;
  background: #f8fafc;
  padding: 1rem;
  border-radius: 8px;
  border: 1px solid #e2e8f0;
  margin-bottom: 1rem;
}

.fee-summary-grid dt {
  color: #475569;
  font-size: 0.95rem;
}

.fee-summary-grid dd {
  margin: 0;
  font-weight: 600;
  color: #0f2d59;
  text-align: right;
}

.discount-val {
  color: #059669 !important;
}

.final-lbl {
  font-weight: 700;
  color: #0f2d59;
  font-size: 1.05rem !important;
  border-top: 1px solid #cbd5e1;
  padding-top: 0.4rem;
}

.final-val {
  font-weight: 700;
  color: #0284c7 !important;
  font-size: 1.15rem !important;
  border-top: 1px solid #cbd5e1;
  padding-top: 0.4rem;
}

.allergy-alert-box {
  margin-bottom: 1rem;
}

.warning-title {
  font-weight: 700;
  margin: 0 0 0.5rem;
}

.confirm-box {
  margin: 1.25rem 0;
  padding: 0.75rem 1rem;
  background: #f1f5f9;
  border-radius: 8px;
}

.form-group {
  margin-bottom: 1rem;
}

.form-group label {
  display: block;
  font-size: 0.9rem;
  font-weight: 600;
  color: #334155;
  margin-bottom: 0.4rem;
}

.helper-text {
  display: block;
  font-size: 0.8rem;
  color: #64748b;
  margin-top: 0.25rem;
}

.warning-text {
  color: #d97706;
  font-size: 0.82rem;
  font-weight: 500;
}

.checkbox-label {
  display: inline-flex;
  align-items: center;
  gap: 0.5rem;
  font-size: 0.92rem;
  font-weight: 500;
  color: #334155;
  cursor: pointer;
}

.checkbox-label input[type="checkbox"] {
  width: 1.15rem;
  height: 1.15rem;
  accent-color: #0284c7;
}

.btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-height: 44px;
  padding: 0.5rem 1.25rem;
  font-size: 0.95rem;
  font-weight: 600;
  border-radius: 8px;
  cursor: pointer;
  transition: all 0.15s ease-in-out;
  border: 1px solid transparent;
}

.btn-sm {
  min-height: 36px;
  padding: 0.25rem 0.75rem;
  font-size: 0.85rem;
}

.btn-primary {
  background: #0f2d59;
  color: #ffffff;
}

.btn-primary:hover:not(:disabled) {
  background: #1e3a8a;
}

.btn-secondary {
  background: #ffffff;
  color: #475569;
  border: 1px solid #cbd5e1;
}

.btn-secondary:hover:not(:disabled) {
  background: #f1f5f9;
  color: #1e293b;
}

.btn-outline-primary {
  background: #ffffff;
  color: #0284c7;
  border: 1px solid #0284c7;
}

.btn-outline-primary:hover:not(:disabled) {
  background: #e0f2fe;
}

.btn-outline-danger {
  background: #ffffff;
  color: #b91c1c;
  border: 1px solid #fecaca;
}

.btn-outline-danger:hover:not(:disabled) {
  background: #fef2f2;
}

.btn-success {
  background: #059669;
  color: #ffffff;
}

.btn-success:hover:not(:disabled) {
  background: #047857;
}

.btn:focus-visible {
  outline: 3px solid rgba(2, 132, 199, 0.35);
  outline-offset: 2px;
}

.btn:disabled {
  opacity: 0.55;
  cursor: not-allowed;
}

input:not([type="checkbox"]):not([type="radio"]),
select,
textarea {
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

textarea {
  min-height: 80px;
  resize: vertical;
}

input:focus-visible,
select:focus-visible,
textarea:focus-visible {
  outline: none;
  border-color: #0284c7;
  box-shadow: 0 0 0 3px rgba(2, 132, 199, 0.2);
}

.alert {
  padding: 0.75rem 1rem;
  border-radius: 8px;
  font-weight: 500;
  font-size: 0.95rem;
  margin-bottom: 1rem;
}

.alert-error {
  color: #b91c1c;
  background: #fef2f2;
  border: 1px solid #fecaca;
}

.alert-info {
  color: #0369a1;
  background: #f0f9ff;
  border: 1px solid #bae6fd;
}

.alert-success {
  color: #166534;
  background: #f0fdf4;
  border: 1px solid #bbf7d0;
}

.allergy-choice-warning {
  display: inline-block;
  margin-top: 0.2rem;
  padding: 0.12rem 0.45rem;
  border-radius: 6px;
  background: #fef2f2;
  border: 1px solid #fecaca;
  color: #b91c1c;
  font-size: 0.78rem;
  font-weight: 600;
}

.allergy-line-warning {
  color: #b91c1c;
  font-weight: 600;
}

.alert-warning {
  color: #92400e;
  background: #fffbeb;
  border: 1px solid #fde68a;
}

.alert-neutral {
  color: #475569;
  background: #f1f5f9;
  border: 1px solid #e2e8f0;
}

.font-bold { font-weight: 700; }
.text-right { text-align: right; }
.text-center { text-align: center; }
.mt-2 { margin-top: 0.5rem; }

@media (max-width: 640px) {
  .rx-page {
    padding: 0.9rem;
  }
  .header-main {
    flex-direction: column;
    align-items: flex-start;
  }
  .header-actions {
    width: 100%;
  }
  .header-actions .btn {
    width: 100%;
  }
  .search-bar {
    flex-direction: column;
    align-items: stretch;
  }
  .line-grid {
    grid-template-columns: 1fr;
  }
  .btn {
    width: 100%;
  }
}
</style>
