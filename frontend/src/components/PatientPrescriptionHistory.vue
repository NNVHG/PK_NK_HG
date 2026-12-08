<template>
  <section aria-label="Lịch sử đơn thuốc" class="rx-history">
    <div class="rx-header">
      <div class="header-info">
        <h2 ref="heading" tabindex="-1" class="rx-title">Đơn thuốc điện tử</h2>
        <p class="rx-subtitle">Lịch sử kê đơn và hướng dẫn dùng thuốc qua các lần khám</p>
      </div>
      <button type="button" class="btn-refresh" :disabled="busy" @click="load(1)">
        <span class="refresh-icon" :class="{ 'spin': busy }">🔄</span>
        <span>{{ busy ? 'Đang tải…' : 'Tải lại danh sách' }}</span>
      </button>
    </div>

    <p v-if="error" class="alert alert-error" role="alert">{{ error }}</p>

    <template v-if="history">
      <p v-if="!history.items.length" class="empty-state">
        Chưa có đơn thuốc nào trong hồ sơ của bệnh nhân.
      </p>
      <ol v-else class="rx-card-list">
        <li v-for="row in history.items" :key="row.id" class="rx-card">
          <div class="card-main">
            <div class="rx-badge-row">
              <span class="rx-code-badge">{{ row.prescriptionCode }}</span>
              <span
                class="status-pill"
                :class="row.isCancelled ? 'pill-cancelled' : row.dispensedAt ? 'pill-dispensed' : 'pill-pending'"
              >
                {{ row.isCancelled ? 'ĐÃ HỦY' : row.dispensedAt ? 'Đã giao thuốc' : 'Chưa giao thuốc' }}
              </span>
            </div>
            <div class="rx-meta-grid">
              <div class="meta-item">
                <span class="meta-label">Ngày kê:</span>
                <span class="meta-val">{{ date(row.createdAt) }}</span>
              </div>
              <div class="meta-item">
                <span class="meta-label">Nha sĩ:</span>
                <span class="meta-val">{{ row.doctorName }}</span>
              </div>
              <div class="meta-item">
                <span class="meta-label">Số loại thuốc:</span>
                <span class="meta-val font-semibold">{{ row.medicineCount }} loại</span>
              </div>
              <div class="meta-item full-width">
                <span class="meta-label">Chẩn đoán:</span>
                <span class="meta-val">{{ row.visitDiagnosis || 'Chưa ghi nhận' }}</span>
              </div>
            </div>
          </div>
          <div class="card-actions">
            <button type="button" class="btn-view-detail" :disabled="busy" @click="showDetail(row)">
              <span>{{ busy && loadingDetailId === row.id ? 'Đang mở…' : 'Xem chi tiết' }}</span>
              <span v-if="!(busy && loadingDetailId === row.id)" aria-hidden="true">→</span>
            </button>
          </div>
        </li>
      </ol>

      <nav v-if="history.totalPages > 1" aria-label="Phân trang đơn thuốc" class="pagination-bar">
        <button
          type="button"
          class="btn-page"
          :disabled="busy || !history.hasPreviousPage"
          @click="load(history.page - 1)"
        >
          ← Trang trước
        </button>
        <span class="page-indicator">
          Trang <strong>{{ history.page }}</strong> / {{ Math.max(1, history.totalPages) }} · Tổng {{ history.totalCount }} đơn
        </span>
        <button
          type="button"
          class="btn-page"
          :disabled="busy || !history.hasNextPage"
          @click="load(history.page + 1)"
        >
          Trang sau →
        </button>
      </nav>
    </template>

    <Teleport to="body">
      <div
        v-if="detail"
        class="rx-detail-backdrop"
        @click.self="closeDetail"
        @keydown.esc="closeDetail"
      >
        <section
          ref="detailHeading"
          tabindex="-1"
          role="dialog"
          aria-modal="true"
          aria-labelledby="rx-detail-modal-title"
          aria-label="Chi tiết đơn thuốc lịch sử"
          class="detail-modal-box"
        >
          <header class="detail-header">
            <div class="detail-header-text">
              <span class="detail-eyebrow">Đơn thuốc điện tử</span>
              <h3 id="rx-detail-modal-title" class="detail-title">Chi tiết đơn: {{ detail.prescriptionCode }}</h3>
              <p class="detail-doctor">Kê bởi: <strong>{{ detail.doctorName }}</strong> · {{ date(detail.createdAt) }}</p>
            </div>
            <button type="button" class="btn-close" :disabled="busy" aria-label="Đóng chi tiết" @click="closeDetail">✕</button>
          </header>

          <div class="detail-body">
            <div class="detail-status-bar">
              <span
                class="status-pill"
                :class="detail.isCancelled ? 'pill-cancelled' : detail.dispensedAt ? 'pill-dispensed' : 'pill-pending'"
              >
                {{ detail.isCancelled ? 'ĐÃ HỦY' : detail.dispensedAt ? 'Đã giao thuốc' : 'Chưa giao thuốc' }}
              </span>
              <span class="diagnosis-text"><strong>Chẩn đoán:</strong> {{ detail.diagnosis }}</span>
            </div>

            <div class="medicine-table-wrap">
              <table class="medicine-table">
                <thead>
                  <tr>
                    <th scope="col" class="col-index">#</th>
                    <th scope="col">Tên thuốc</th>
                    <th scope="col" class="col-qty">Số lượng</th>
                    <th scope="col">Hướng dẫn sử dụng</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="(line, index) in detail.items" :key="index">
                    <td class="col-index">{{ index + 1 }}</td>
                    <td>
                      <strong class="med-name">{{ line.medicineName }}</strong>
                      <span v-if="line.strength" class="med-strength"> ({{ line.strength }})</span>
                    </td>
                    <td class="col-qty">
                      <span class="med-qty-chip">{{ line.quantity }} {{ line.unit }}</span>
                    </td>
                    <td>
                      <p class="med-instruction">{{ line.usageInstructions }}</p>
                      <small v-if="line.treatmentDays" class="med-days">Dùng {{ line.treatmentDays }} ngày</small>
                    </td>
                  </tr>
                </tbody>
              </table>
            </div>

            <div v-if="detail.doctorAdvice || detail.revisitDate" class="advice-box">
              <p v-if="detail.doctorAdvice"><strong>Lời dặn nha sĩ:</strong> {{ detail.doctorAdvice }}</p>
              <p v-if="detail.revisitDate"><strong>Hẹn tái khám:</strong> {{ detail.revisitDate }}</p>
            </div>
          </div>

          <footer class="detail-footer">
            <div class="detail-footer-main">
              <PrescriptionPrint
                v-if="detail.canPrint && !detail.isCancelled"
                :visit-id="detail.visitId"
                :prescription-id="detail.id"
                :prescription-version="detail.version"
                :blocked="busy"
              />
              <p v-else class="print-disabled-text">Đơn hoặc lần khám đã hủy, không được in lại.</p>
            </div>
            <div class="detail-footer-close">
              <button type="button" class="btn-secondary" :disabled="busy" @click="closeDetail">
                Đóng chi tiết
              </button>
            </div>
          </footer>
        </section>
      </div>
    </Teleport>
  </section>
</template>
<script setup lang="ts">
import { computed, nextTick, onUnmounted, ref, watch } from 'vue';
import { useAuthStore } from '@/stores/auth';
import PrescriptionPrint from '@/components/PrescriptionPrint.vue';
import { patientPrescriptionHistoryService, MOD_RX_validHistoryRow, MOD_RX_validHistoryDetail,
 type PatientPrescriptionSummary, type PatientPrescriptionDetail } from '@/services/patientPrescriptionHistory';
import type { PagedResult } from '@/services/patients';
import { formatVietnamDateTime } from '@/utils/formatters';
const props = defineProps<{patientId:number}>(), auth = useAuthStore();
const history = ref<PagedResult<PatientPrescriptionSummary> | null>(null), detail = ref<PatientPrescriptionDetail | null>(null);
const busy = ref(false), loadingDetailId = ref<number | null>(null), error = ref(''), heading = ref<HTMLElement | null>(null), detailHeading = ref<HTMLElement | null>(null);
let generation = 0, disposed = false;
const identity = () => [props.patientId,auth.user?.userId,auth.role].join('/');
const mayRead = computed(() => Number.isInteger(props.patientId) && props.patientId > 0 && props.patientId <= 2147483647 && ['ADMIN','RECEPTIONIST','ASSISTANT','DENTIST','PATIENT'].includes(auth.role));
const alive = (n:number, id:string) => !disposed && generation === n && identity() === id;
function date(s:string) { return formatVietnamDateTime(s); }
function clear() { history.value = null; detail.value = null; loadingDetailId.value = null; error.value = ''; }
async function load(page = 1) {
 if (disposed || busy.value || !mayRead.value || !Number.isInteger(page) || page < 1 || page > 1000000) return;
 const n = ++generation, id = identity(); clear(); busy.value = true;
 try {
  const data = await patientPrescriptionHistoryService.list(props.patientId,page); if (!alive(n,id)) return;
  if (!data || data.page !== page || data.pageSize !== 10 || !Number.isInteger(data.totalCount) || data.totalCount < 0 ||
   data.totalPages !== Math.ceil(data.totalCount / 10) || data.hasNextPage !== (page < data.totalPages) || data.hasPreviousPage !== (page > 1) ||
   !Array.isArray(data.items) || data.items.length > 10 || data.items.some(r => !MOD_RX_validHistoryRow(r,props.patientId))) throw Error('Invalid history');
  history.value = data; await nextTick(); if (alive(n,id) && page > 1) heading.value?.focus();
 } catch { if (alive(n,id)) error.value = 'Không tải được lịch sử đơn hoặc bạn không có quyền xem hồ sơ này.'; }
 finally { if (alive(n,id)) busy.value = false; }
}
async function showDetail(row:PatientPrescriptionSummary) {
 if (disposed || busy.value || !mayRead.value || !MOD_RX_validHistoryRow(row,props.patientId)) return;
 const n = ++generation, id = identity(); detail.value = null; error.value = ''; loadingDetailId.value = row.id; busy.value = true;
 try {
  const data = await patientPrescriptionHistoryService.detail(props.patientId,row.id); if (!alive(n,id)) return;
  if (!MOD_RX_validHistoryDetail(data,props.patientId,row.id) || data.visitId !== row.visitId) throw Error('Invalid detail');
  detail.value = data; await nextTick(); if (alive(n,id)) detailHeading.value?.focus();
 } catch { if (alive(n,id)) error.value = 'Không mở được đơn: dữ liệu hoặc quyền đọc có thể đã thay đổi. Tải lại danh sách để đối chiếu.'; }
 finally { if (alive(n,id)) { busy.value = false; loadingDetailId.value = null; } }
}
function closeDetail() { if (!busy.value) { generation++; detail.value = null; heading.value?.focus(); } }
watch(identity, () => { generation++; busy.value = false; clear(); void load(1); }, {immediate:true});
onUnmounted(() => { disposed = true; generation++; clear(); });
</script>
<style scoped>
.rx-history {
  display: flex;
  flex-direction: column;
  gap: 1.25rem;
}

.rx-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  flex-wrap: wrap;
  gap: 0.75rem;
  padding-bottom: 0.75rem;
  border-bottom: 1px solid #e2e8f0;
}

.rx-title {
  margin: 0;
  font-size: 1.25rem;
  font-weight: 700;
  color: #0f2d59;
}

.rx-subtitle {
  margin: 0.2rem 0 0;
  font-size: 0.875rem;
  color: #64748b;
}

.btn-refresh {
  display: inline-flex;
  align-items: center;
  gap: 0.35rem;
  padding: 0.45rem 0.85rem;
  border-radius: 6px;
  border: 1px solid #cbd5e1;
  background: #f8fafc;
  color: #334155;
  font-size: 0.875rem;
  font-weight: 600;
  cursor: pointer;
  transition: all 0.15s ease;
}

.btn-refresh:hover:not(:disabled) {
  background: #f1f5f9;
  border-color: #94a3b8;
}

.btn-refresh:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}

.refresh-icon.spin {
  display: inline-block;
  animation: spin 1s linear infinite;
}

@keyframes spin {
  100% { transform: rotate(360deg); }
}

.alert {
  padding: 0.75rem 1rem;
  border-radius: 6px;
  font-size: 0.875rem;
  margin: 0;
}

.alert-error {
  background: #fef2f2;
  border: 1px solid #fecaca;
  color: #b91c1c;
}

.empty-state {
  padding: 2.5rem 1rem;
  text-align: center;
  color: #64748b;
  background: #f8fafc;
  border: 1px dashed #cbd5e1;
  border-radius: 8px;
  font-size: 0.95rem;
}

.rx-card-list {
  list-style: none;
  padding: 0;
  margin: 0;
  display: flex;
  flex-direction: column;
  gap: 1rem;
}

.rx-card {
  display: flex;
  justify-content: space-between;
  align-items: center;
  flex-wrap: wrap;
  gap: 1rem;
  padding: 1.25rem;
  background: #ffffff;
  border: 1px solid #e2e8f0;
  border-radius: 10px;
  box-shadow: 0 1px 3px rgba(0, 0, 0, 0.05);
  transition: all 0.15s ease;
}

.rx-card:hover {
  border-color: #0284c7;
  box-shadow: 0 4px 8px -2px rgba(2, 132, 199, 0.12);
}

.card-main {
  flex: 1;
  min-width: 260px;
  display: flex;
  flex-direction: column;
  gap: 0.65rem;
}

.rx-badge-row {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.rx-code-badge {
  font-weight: 700;
  font-size: 1rem;
  color: #0f2d59;
  letter-spacing: 0.03em;
}

.status-pill {
  display: inline-block;
  padding: 0.2rem 0.55rem;
  border-radius: 9999px;
  font-size: 0.75rem;
  font-weight: 600;
}

.pill-pending {
  background: #fef3c7;
  color: #b45309;
}

.pill-dispensed {
  background: #dcfce7;
  color: #15803d;
}

.pill-cancelled {
  background: #fee2e2;
  color: #b91c1c;
}

.rx-meta-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(180px, 1fr));
  gap: 0.5rem 1rem;
  font-size: 0.85rem;
}

.meta-item {
  display: flex;
  gap: 0.35rem;
}

.meta-item.full-width {
  grid-column: 1 / -1;
}

.meta-label {
  color: #64748b;
}

.meta-val {
  color: #1e293b;
}

.font-semibold {
  font-weight: 600;
}

.btn-view-detail {
  display: inline-flex;
  align-items: center;
  gap: 0.4rem;
  padding: 0.55rem 1rem;
  border-radius: 6px;
  background: #f0f9ff;
  color: #0369a1;
  border: 1px solid #bae6fd;
  font-weight: 600;
  font-size: 0.875rem;
  cursor: pointer;
  transition: all 0.15s ease;
}

.btn-view-detail:hover:not(:disabled) {
  background: #0284c7;
  color: #ffffff;
  border-color: #0284c7;
}

.pagination-bar {
  display: flex;
  justify-content: center;
  align-items: center;
  gap: 0.75rem;
  padding: 0.75rem 0;
  flex-wrap: wrap;
}

.btn-page {
  padding: 0.4rem 0.85rem;
  border-radius: 6px;
  border: 1px solid #cbd5e1;
  background: #ffffff;
  color: #334155;
  font-size: 0.85rem;
  font-weight: 600;
  cursor: pointer;
}

.btn-page:hover:not(:disabled) {
  background: #f1f5f9;
}

.btn-page:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.page-indicator {
  font-size: 0.875rem;
  color: #475569;
}

.rx-detail-backdrop {
  position: fixed;
  inset: 0;
  z-index: 900;
  display: grid;
  place-items: center;
  padding: 1.25rem;
  background: rgba(15, 23, 42, 0.56);
  backdrop-filter: blur(4px);
  overflow-y: auto;
  overscroll-behavior: contain;
}

.detail-modal-box {
  width: min(100%, 780px);
  max-height: min(90vh, 840px);
  background: #ffffff;
  border: 1px solid #d5e4f0;
  border-radius: 18px;
  box-shadow: 0 24px 60px rgba(16, 46, 86, 0.28), 0 4px 16px rgba(15, 23, 42, 0.08);
  display: flex;
  flex-direction: column;
  overflow: hidden;
  animation: rxModalIn 0.18s cubic-bezier(0.22, 1, 0.36, 1);
}

.detail-modal-box:focus {
  outline: none;
}

@keyframes rxModalIn {
  from {
    opacity: 0;
    transform: translateY(10px) scale(0.985);
  }
  to {
    opacity: 1;
    transform: translateY(0) scale(1);
  }
}

.detail-header {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 1rem;
  padding: 1.2rem 1.5rem 1rem;
  background: linear-gradient(180deg, #f8fbff 0%, #ffffff 100%);
  border-bottom: 1px solid #e2ecf5;
  flex-shrink: 0;
}

.detail-header-text {
  min-width: 0;
}

.detail-eyebrow {
  display: inline-block;
  margin-bottom: 0.25rem;
  font-size: 0.72rem;
  font-weight: 800;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  color: #1857b6;
}

.detail-title {
  margin: 0;
  font-size: 1.2rem;
  font-weight: 800;
  color: #0f2d59;
  line-height: 1.3;
}

.detail-doctor {
  margin: 0.3rem 0 0;
  font-size: 0.86rem;
  color: #64748b;
}

.detail-doctor strong {
  color: #1e293b;
}

.btn-close {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 36px;
  height: 36px;
  flex-shrink: 0;
  background: #ffffff;
  color: #475569;
  border: 1px solid #dbe6f0;
  border-radius: 10px;
  font-size: 1rem;
  font-weight: 700;
  cursor: pointer;
  transition: background-color 0.15s ease, border-color 0.15s ease, color 0.15s ease;
}

.btn-close:hover:not(:disabled) {
  background: #f1f5f9;
  border-color: #94a3b8;
  color: #0f172a;
}

.btn-close:focus-visible {
  outline: none;
  box-shadow: 0 0 0 3px rgba(2, 132, 199, 0.28);
}

.btn-close:disabled {
  opacity: 0.55;
  cursor: not-allowed;
}

.detail-body {
  padding: 1.25rem 1.5rem;
  overflow-y: auto;
  overscroll-behavior: contain;
  display: flex;
  flex-direction: column;
  gap: 1.1rem;
  flex: 1 1 auto;
  min-height: 0;
}

.detail-status-bar {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 0.75rem;
  padding: 0.8rem 1rem;
  background: #f4f9ff;
  border: 1px solid #dceaf8;
  border-radius: 12px;
  font-size: 0.88rem;
  color: #1e293b;
}

.diagnosis-text {
  line-height: 1.45;
}

.medicine-table-wrap {
  overflow-x: auto;
  border: 1px solid #e2e8f0;
  border-radius: 12px;
  background: #ffffff;
}

.medicine-table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.88rem;
}

.medicine-table th,
.medicine-table td {
  padding: 0.75rem 0.9rem;
  border-bottom: 1px solid #eef2f6;
  text-align: left;
  vertical-align: top;
}

.medicine-table tbody tr:last-child td {
  border-bottom: none;
}

.medicine-table tbody tr:hover {
  background: #f8fbff;
}

.medicine-table th {
  background: #f8fafc;
  color: #334155;
  font-size: 0.78rem;
  font-weight: 700;
  text-transform: uppercase;
  letter-spacing: 0.04em;
  white-space: nowrap;
}

.col-index {
  width: 44px;
  text-align: center !important;
  color: #64748b;
  font-weight: 600;
}

.col-qty {
  white-space: nowrap;
}

.med-name {
  color: #0f2d59;
  font-weight: 700;
}

.med-strength {
  color: #64748b;
  font-size: 0.82rem;
}

.med-qty-chip {
  display: inline-flex;
  align-items: center;
  padding: 0.2rem 0.6rem;
  border-radius: 9999px;
  background: #eff6ff;
  color: #1d4ed8;
  font-weight: 700;
  font-size: 0.82rem;
}

.med-instruction {
  margin: 0;
  color: #1e293b;
  line-height: 1.45;
}

.med-days {
  display: inline-block;
  margin-top: 0.3rem;
  padding: 0.12rem 0.5rem;
  border-radius: 6px;
  background: #f1f5f9;
  color: #475569;
  font-size: 0.76rem;
  font-weight: 600;
}

.advice-box {
  display: flex;
  flex-direction: column;
  gap: 0.4rem;
  padding: 0.9rem 1.05rem;
  background: #fffbeb;
  border: 1px solid #fde68a;
  border-left: 4px solid #f59e0b;
  border-radius: 10px;
  font-size: 0.88rem;
  color: #78350f;
}

.advice-box p {
  margin: 0;
  line-height: 1.5;
}

.detail-footer {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 0.85rem 1.25rem;
  padding: 1rem 1.5rem 1.15rem;
  background: #f8fbff;
  border-top: 1px solid #e2ecf5;
  flex-shrink: 0;
}

.detail-footer-main {
  flex: 1 1 auto;
  min-width: 0;
}

.detail-footer-close {
  flex-shrink: 0;
  display: flex;
  align-items: flex-start;
}

.btn-secondary {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-height: 40px;
  padding: 0.55rem 1.15rem;
  background: #ffffff;
  color: #334155;
  border: 1px solid #cbd5e1;
  border-radius: 10px;
  font-family: inherit;
  font-size: 0.875rem;
  font-weight: 700;
  line-height: 1.2;
  white-space: nowrap;
  cursor: pointer;
  transition: background-color 0.15s ease, border-color 0.15s ease, color 0.15s ease, box-shadow 0.15s ease;
}

.btn-secondary:hover:not(:disabled) {
  background: #f1f5f9;
  border-color: #94a3b8;
  color: #0f172a;
}

.btn-secondary:focus-visible {
  outline: none;
  box-shadow: 0 0 0 3px rgba(2, 132, 199, 0.28);
}

.btn-secondary:disabled {
  opacity: 0.55;
  cursor: not-allowed;
}

.print-disabled-text {
  min-height: 40px;
  display: flex;
  align-items: center;
  font-size: 0.86rem;
  color: #64748b;
  font-style: italic;
  margin: 0;
}

@media (max-width: 640px) {
  .rx-detail-backdrop {
    padding: 0.75rem;
  }

  .detail-header,
  .detail-body,
  .detail-footer {
    padding-inline: 1rem;
  }

  .detail-footer {
    flex-direction: column;
    align-items: stretch;
  }

  .detail-footer-close {
    width: 100%;
  }

  .btn-secondary {
    width: 100%;
  }
}

@media (prefers-reduced-motion: reduce) {
  .detail-modal-box {
    animation: none;
  }

  .btn-close,
  .btn-secondary {
    transition: none;
  }
}
</style>
