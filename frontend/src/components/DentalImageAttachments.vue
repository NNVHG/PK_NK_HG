<template>
  <section class="image-attachments" aria-labelledby="image-heading">
    <div
      v-if="toast"
      class="image-toast"
      :class="`image-toast--${toast.type}`"
      :role="toast.type === 'error' ? 'alert' : 'status'"
      :aria-live="toast.type === 'error' ? 'assertive' : 'polite'"
    >
      <span class="image-toast-icon" aria-hidden="true">{{ toast.type === 'success' ? '✅' : toast.type === 'error' ? '⚠️' : '⏳' }}</span>
      <span class="image-toast-text">{{ toast.text }}</span>
      <button type="button" class="image-toast-close" aria-label="Đóng thông báo" @click="clearToast">✕</button>
    </div>

    <h2 id="image-heading">Ảnh hồ sơ</h2>
    <p v-if="auth.role !== 'PATIENT'">Ảnh nhận muộn có thể lưu theo bệnh nhân. Chỉ gắn vào ca đang mở hoặc đính chính hợp lệ, chưa thu tiền.</p>
    <form v-if="canUpload" @submit.prevent="upload">
      <fieldset :disabled="busy">
        <legend>Tải ảnh và gắn thông tin</legend>
        <label for="image-file">Tệp ảnh</label>
        <input id="image-file" :key="fileKey" ref="fileInput" type="file" accept="image/jpeg,image/png,image/webp" :aria-invalid="validationTarget === 'file'" :aria-describedby="validationTarget === 'file' ? 'image-rules image-error' : 'image-rules'" @change="selectFile" />
        <small id="image-rules">JPG, PNG, WebP; tối đa 10MB/tệp, 4096px mỗi chiều. Mỗi ca tối đa 20 ảnh, 3 ảnh/răng và 100MB.</small>
        <label for="image-category">Phân loại</label>
        <select id="image-category" v-model="category"><option v-for="(label, key) in categories" :key="key" :value="key">{{ label }}</option></select>
        <label for="image-notes">Ghi chú ảnh (không bắt buộc)</label>
        <textarea id="image-notes" ref="notesInput" v-model="notes" maxlength="500" rows="2" :aria-invalid="validationTarget === 'notes'" :aria-describedby="validationTarget === 'notes' ? 'image-error' : undefined" />
        <label for="image-tooth">Răng FDI (không bắt buộc)</label>
        <input id="image-tooth" ref="toothInput" v-model="toothText" inputmode="numeric" maxlength="2" :aria-invalid="validationTarget === 'tooth'" :aria-describedby="validationTarget === 'tooth' ? 'image-error' : undefined" placeholder="Ví dụ: 46" />
        <label for="image-visit">Lần khám</label>
        <select id="image-visit" v-model="visitId" :disabled="preferredVisitId != null"><option v-if="preferredVisitId == null" :value="null">Lưu riêng theo bệnh nhân</option><option v-for="visit in targets" :key="visit.visitId" :value="visit.visitId">#{{ visit.visitId }} · {{ visit.status === 'Correcting' ? 'Đính chính' : visit.status === 'Created' ? 'Chưa bắt đầu' : 'Đang khám' }}</option></select>
        <p v-if="targetError" role="alert" class="target-error-banner">{{ targetError }}</p>
        <button type="button" :disabled="loadingTargets" @click="loadTargets">{{ loadingTargets ? 'Đang tải ca...' : 'Tải lại ca có thể gắn' }}</button>
        <button type="submit">{{ busy ? 'Đang lưu...' : 'Tải ảnh lên' }}</button>
      </fieldset>
    </form>
    <div v-if="busy" role="status" aria-live="polite" class="upload-feedback upload-feedback--info">
      <span aria-hidden="true">⏳</span>
      <span>Đang tải ảnh lên hệ thống, vui lòng chờ…</span>
    </div>
    <div v-if="error" id="image-error" role="alert" class="upload-feedback upload-feedback--error">
      <span aria-hidden="true">⚠️</span>
      <span class="upload-feedback-text">{{ error }}</span>
      <button type="button" class="upload-feedback-close" aria-label="Đóng thông báo lỗi" @click="error = ''">✕</button>
    </div>
    <div v-if="success" role="status" aria-live="polite" class="upload-feedback upload-feedback--success">
      <span aria-hidden="true">✅</span>
      <span class="upload-feedback-text">{{ success }}</span>
      <button type="button" class="upload-feedback-close" aria-label="Đóng thông báo thành công" @click="success = ''">✕</button>
    </div>
    <template v-if="canRead">
      <div class="gallery-toolbar">
        <div class="gallery-toolbar-info">
          <div class="gallery-title-row">
            <span class="gallery-count-badge">{{ store.items.length }} ảnh</span>
            <p v-if="toothNumber != null" class="tooth-filter-note" role="status">
              Đang lọc ảnh răng FDI <strong>#{{ toothNumber }}</strong> qua các lần khám
            </p>
            <p id="comparison-help" class="compare-hint">
              Chọn tối đa 2 ảnh để so sánh; thứ tự chọn tương ứng <strong>Trước</strong> và <strong>Sau</strong>.
            </p>
          </div>
          <div class="compare-slots">
            <span class="compare-slot" :class="{ 'compare-slot--filled': comparedImages[0] }">
              <em>1 · Trước</em>
              {{ comparedImages[0] ? comparedImages[0].originalFileName : 'Chưa chọn' }}
            </span>
            <span class="compare-slot" :class="{ 'compare-slot--filled': comparedImages[1] }">
              <em>2 · Sau</em>
              {{ comparedImages[1] ? comparedImages[1].originalFileName : 'Chưa chọn' }}
            </span>
          </div>
        </div>
        <div class="gallery-toolbar-actions">
          <button type="button" class="btn-compare" :disabled="comparedImages.length !== 2" @click="showComparison">
            ⚖️ So sánh 2 ảnh đã chọn ({{ comparedImages.length }}/2)
          </button>
          <button type="button" class="btn-refresh" :disabled="store.loading || busy" @click="refresh">
            {{ store.loading ? 'Đang tải...' : '🔄 Tải lại danh sách' }}
          </button>
        </div>
      </div>

      <p v-if="listError" role="alert" class="error">{{ listError }}</p>
      <div v-if="!store.loading && !listError && !store.items.length" class="empty-gallery">
        <span class="empty-gallery-icon">🖼️</span>
        <p>Chưa có ảnh được lưu trong hồ sơ này.</p>
      </div>

      <ul v-else class="image-list">
        <li
          v-for="image in store.items"
          :key="image.id"
          class="image-card"
          :class="{ 'image-card--selected': comparisonIds.includes(image.id) }"
        >
          <div class="image-card-media">
            <DentalImageThumbnail :image="image" @open="showImage" />
            <span class="category-pill">{{ categories[image.category] ?? image.category }}</span>
            <span v-if="comparisonIds.includes(image.id)" class="compare-order-pill">
              {{ comparisonIds.indexOf(image.id) === 0 ? '1 · Trước' : '2 · Sau' }}
            </span>
          </div>

          <div class="image-card-body">
            <div class="image-card-badges">
              <span class="meta-chip meta-chip--visit">{{ image.visitId ? `Lần khám #${image.visitId}` : 'Lưu theo hồ sơ' }}</span>
              <span v-if="image.toothNumber" class="meta-chip meta-chip--tooth">Răng #{{ image.toothNumber }}</span>
              <span v-else class="meta-chip">Toàn hàm</span>
            </div>

            <strong class="image-filename" :title="image.originalFileName">{{ image.originalFileName }}</strong>
            <p class="image-dims">{{ image.width }} × {{ image.height }} px · {{ Math.ceil(image.sizeBytes / 1024) }} KB</p>
            <p v-if="image.notes" class="image-notes">{{ image.notes }}</p>
          </div>

          <div class="image-card-footer">
            <label
              :for="`compare-image-${image.id}`"
              class="compare-check-label"
              :class="{ 'compare-check-label--checked': comparisonIds.includes(image.id) }"
            >
              <input
                :id="`compare-image-${image.id}`"
                type="checkbox"
                :checked="comparisonIds.includes(image.id)"
                :disabled="!comparisonIds.includes(image.id) && comparisonIds.length >= 2"
                aria-describedby="comparison-help"
                @change="toggleComparison(image)"
              />
              <span>
                {{
                  comparisonIds.includes(image.id)
                    ? `Đã chọn (${comparisonIds.indexOf(image.id) === 0 ? 'Trước' : 'Sau'})`
                    : `So sánh ${image.originalFileName}`
                }}
              </span>
            </label>
            <button type="button" class="btn-view-card" @click="showImage(image)">🔍 Xem</button>
          </div>

          <div v-if="canManage && image.visitId === null" class="attach-box">
            <label :for="`attach-visit-${image.id}`">Gắn ảnh vào lần khám</label>
            <div class="attach-row">
              <select :id="`attach-visit-${image.id}`" v-model="attachTargets[image.id]" :disabled="busy">
                <option :value="undefined">Chọn ca đang mở</option>
                <option v-for="target in targets" :key="target.visitId" :value="target.visitId">#{{ target.visitId }}</option>
              </select>
              <button type="button" class="btn-attach" :disabled="busy || !attachTargets[image.id]" @click="attach(image)">Gắn vào ca</button>
            </div>
          </div>
        </li>
      </ul>
      <button v-if="store.hasMore" type="button" class="btn-load-more" :disabled="store.loading || busy" @click="loadMore">Xem thêm ảnh</button>
      <DentalImageViewer v-if="viewerImages.length" :images="viewerImages" @close="viewerImages = []" @changed="refresh" @metadata-updated="metadataUpdated" />
    </template>
    <p v-else-if="canUpload">Phụ tá được tải lên theo quyền hiện hành. Danh sách ảnh đã lưu dành cho vai trò có quyền xem.</p>
    <DentalImageDeletion v-if="canUpload" :patient-id="patientId" :refresh-key="deletionRefreshKey" @deleted="imageDeleted" />
  </section>
</template>

<script setup lang="ts">
import { computed, onUnmounted, ref, watch } from 'vue';
import { useAuthStore } from '@/stores/auth';
import { useDentalImagesStore } from '@/stores/dentalImages';
import { dentalImagesService, imageFileError, validImageTooth, type DentalImage, type ImageVisitTarget } from '@/services/dentalImages';
import DentalImageThumbnail from './DentalImageThumbnail.vue';
import DentalImageViewer from './DentalImageViewer.vue';
import DentalImageDeletion from './DentalImageDeletion.vue';
import type { ImageMetadataContext } from '@/services/imageMetadata';
const props = defineProps<{ patientId: number; toothNumber?: number | null; preferredVisitId?: number | null; defaultVisitId?: number | null }>();
const auth = useAuthStore(), store = useDentalImagesStore();
const canUpload = computed(() => ['ADMIN', 'DENTIST', 'ASSISTANT'].includes(auth.role));
const canRead = computed(() => ['ADMIN', 'DENTIST', 'RECEPTIONIST', 'PATIENT'].includes(auth.role));
const canManage = computed(() => ['ADMIN', 'DENTIST'].includes(auth.role));
const categories: Record<string, string> = { Panorama: 'Toàn cảnh', Periapical: 'Cận chóp', Bitewing: 'Cắn cánh', Cephalometric: 'Sọ nghiêng', Intraoral: 'Trong miệng' };
const file = ref<File | null>(null), fileInput = ref<HTMLInputElement | null>(null), fileKey = ref(0);
const toothInput = ref<HTMLInputElement | null>(null), notesInput = ref<HTMLTextAreaElement | null>(null), validationTarget = ref<'file' | 'tooth' | 'notes' | ''>('');
const category = ref('Intraoral'), notes = ref(''), toothText = ref(''), visitId = ref<number | null>(null);
const busy = ref(false), error = ref(''), success = ref(''), listError = ref(''), targetError = ref(''), loadingTargets = ref(false);
const toast = ref<{ type: 'success' | 'error' | 'info'; text: string } | null>(null);
let toastTimer: ReturnType<typeof setTimeout> | null = null;
const targets = ref<ImageVisitTarget[]>([]), attachTargets = ref<Record<number, number | undefined>>({});
const comparisonIds = ref<number[]>([]), viewerImages = ref<DentalImage[]>([]);
const deletionRefreshKey = ref(0);
const comparedImages = computed(() => comparisonIds.value.map(id => store.items.find(image => image.id === id)).filter((image): image is DentalImage => !!image));
function clearToast() { if (toastTimer !== null) { clearTimeout(toastTimer); toastTimer = null; } toast.value = null; }
function showToast(type: 'success' | 'error' | 'info', text: string, durationMs = 4500) {
  clearToast();
  toast.value = { type, text };
  if (durationMs > 0) {
    toastTimer = setTimeout(() => { toast.value = null; toastTimer = null; }, durationMs);
  }
}
function showImage(image: DentalImage) { if (canRead.value && image.patientId === props.patientId) viewerImages.value = [image]; }
function toggleComparison(image: DentalImage) {
  if (!canRead.value || image.patientId !== props.patientId) return;
  comparisonIds.value = comparisonIds.value.includes(image.id) ? comparisonIds.value.filter(id => id !== image.id) : comparisonIds.value.length < 2 ? [...comparisonIds.value, image.id] : comparisonIds.value;
}
function showComparison() { if (canRead.value && comparedImages.value.length === 2 && comparedImages.value.every(image => image.patientId === props.patientId)) viewerImages.value = [...comparedImages.value]; }
let generation = 0;
function problem(e: unknown) {
  const p = e as { response?: { status?: number; data?: { message?: string; errors?: Record<string, string[] | string> } } };
  if (p.response?.data?.message) return p.response.data.message;
  const errs = p.response?.data?.errors;
  if (errs && typeof errs === 'object') {
    const first = Object.values(errs).flat()[0];
    if (typeof first === 'string' && first.trim()) return first;
  }
  if (p.response?.status === 413) return 'Tệp ảnh vượt quá giới hạn dung lượng cho phép (tối đa 10MB).';
  if (p.response?.status === 429) return 'Bạn thao tác tải ảnh quá nhanh. Vui lòng chờ ít giây rồi thử lại.';
  return 'Không xác định được kết quả. Tải lại danh sách để đối chiếu trước khi thử tiếp.';
}
function selectFile(event: Event) {
  file.value = (event.target as HTMLInputElement).files?.[0] ?? null;
  error.value = imageFileError(file.value);
  validationTarget.value = error.value ? 'file' : '';
  success.value = '';
  if (error.value) showToast('error', error.value, 5000);
  else clearToast();
}
async function loadTargets() {
  if (!canUpload.value || loadingTargets.value) return;
  const current = generation; loadingTargets.value = true; targetError.value = '';
  try {
    const result = await dentalImagesService.targets(props.patientId);
    if (current !== generation) return;
    targets.value = result;
    const targetId = props.preferredVisitId ?? visitId.value ?? props.defaultVisitId ?? null;
    visitId.value = targetId != null && result.some(x => x.visitId === targetId) ? targetId : null;
    if (props.preferredVisitId && !visitId.value) targetError.value = 'Không thể gắn ảnh vào lần khám được liên kết (ca có thể đã khóa hoặc đã thu tiền).';
  }
  catch (e) { if (current === generation) { targets.value = []; visitId.value = null; targetError.value = problem(e); } }
  finally { if (current === generation) loadingTargets.value = false; }
}
async function refresh() { deletionRefreshKey.value++; if (!canRead.value) return; const current = generation; listError.value = ''; try { await store.load(props.patientId, false, props.toothNumber); } catch(e) { if(current === generation) listError.value = problem(e); } }
function imageDeleted(id:number) { viewerImages.value=[]; comparisonIds.value=[]; store.clear(); error.value=''; success.value=`Đã xóa mềm ảnh #${id}. Tệp vật lý và lịch sử được giữ lại.`; showToast('success', success.value, 5000); void refresh(); }
function metadataUpdated(value:ImageMetadataContext) { if(value.patientId!==props.patientId)return;if(props.toothNumber!=null&&value.toothNumber!==props.toothNumber){viewerImages.value=[];comparisonIds.value=comparisonIds.value.filter(id=>id!==value.id);return;}viewerImages.value=viewerImages.value.map(i=>i.id===value.id?{...i,version:value.version,category:value.category,toothNumber:value.toothNumber,notes:value.notes}:i); }
async function loadMore() { const current = generation; try { await store.load(props.patientId, true, props.toothNumber); } catch(e) { if(current === generation) listError.value = problem(e); } }
async function upload() {
  if (busy.value || !canUpload.value) return;
  if (props.preferredVisitId && (loadingTargets.value || visitId.value !== props.preferredVisitId)) {
    error.value = targetError.value || (loadingTargets.value ? 'Đang kiểm tra trạng thái lần khám được liên kết, vui lòng chờ giây lát.' : 'Không thể tải ảnh vì lần khám được liên kết đã đóng hoặc không đủ điều kiện gắn ảnh.');
    showToast('error', error.value, 6000);
    return;
  }
  error.value = imageFileError(file.value);
  validationTarget.value = error.value ? 'file' : '';
  if (!error.value && notes.value.length > 500) { error.value = 'Ghi chú ảnh tối đa 500 ký tự.'; validationTarget.value = 'notes'; }
  const tooth = toothText.value.trim() ? Number(toothText.value.trim()) : null;
  if (!error.value && !validImageTooth(tooth)) { error.value = 'Nhập số răng FDI hợp lệ: 11–18, 21–28, 31–38, 41–48 hoặc bộ răng trẻ em.'; validationTarget.value = 'tooth'; }
  if (error.value) {
    showToast('error', error.value, 5000);
    (validationTarget.value === 'notes' ? notesInput.value : validationTarget.value === 'tooth' ? toothInput.value : fileInput.value)?.focus();
    return;
  }
  const current = generation; busy.value = true; error.value = ''; success.value = '';
  try {
    const saved = await dentalImagesService.upload({ patientId: props.patientId, visitId: visitId.value, toothNumber: tooth, category: category.value, notes: notes.value }, file.value!);
    if (current !== generation) return;
    const visitNote = saved.visitId ? ` vào lần khám #${saved.visitId}` : ' vào hồ sơ bệnh nhân';
    const filterNote = props.toothNumber != null && saved.toothNumber !== props.toothNumber
      ? ` (Lưu ý: ảnh chưa gắn Răng #${props.toothNumber} nên đang bị ẩn bởi bộ lọc răng)`
      : '';
    success.value = `Đã lưu ảnh #${saved.id}: ${saved.originalFileName}${visitNote}${filterNote}.`;
    showToast('success', success.value, 5000);
    file.value = null; notes.value = ''; toothText.value = props.toothNumber != null ? String(props.toothNumber) : '';
    fileKey.value++;
    await refresh();
    await loadTargets();
  } catch (e) {
    if (current === generation) {
      error.value = problem(e);
      showToast('error', error.value, 6000);
    }
  }
  finally { if (current === generation) busy.value = false; }
}
async function attach(image: DentalImage) {
  const target = attachTargets.value[image.id]; if (busy.value || !canManage.value || !target) return;
  const current = generation; busy.value = true; error.value = ''; success.value = '';
  try {
    await dentalImagesService.attach(image, target);
    if (current === generation) {
      success.value = `Đã gắn ảnh #${image.id} vào lần khám #${target}.`;
      showToast('success', success.value, 4500);
      await refresh();
    }
  }
  catch (e) {
    if (current === generation) {
      error.value = problem(e);
      showToast('error', error.value, 6000);
    }
  }
  finally { if (current === generation) busy.value = false; }
}
watch(() => [props.patientId, props.toothNumber, props.preferredVisitId, props.defaultVisitId, auth.role, auth.user?.userId], () => {
  generation++;
  clearToast();
  store.clear();
  comparisonIds.value = [];
  viewerImages.value = [];
  file.value = null;
  notes.value = '';
  toothText.value = props.toothNumber != null ? String(props.toothNumber) : '';
  category.value = 'Intraoral';
  validationTarget.value = '';
  fileKey.value++;
  visitId.value = null;
  targets.value = [];
  attachTargets.value = {};
  busy.value = false;
  loadingTargets.value = false;
  error.value = '';
  success.value = '';
  listError.value = '';
  targetError.value = '';
  void refresh();
  void loadTargets();
}, { immediate: true });
onUnmounted(() => { generation++; clearToast(); viewerImages.value = []; comparisonIds.value = []; file.value = null; notes.value = ''; toothText.value = ''; store.clear(); });
</script>

<style scoped>
.image-attachments {
  overflow-wrap: anywhere;
  display: flex;
  flex-direction: column;
  gap: 1.15rem;
  margin-top: 0.25rem;
}

#image-heading {
  font-size: 1.25rem;
  font-weight: 800;
  color: #0f2d59;
  margin: 0;
}

.gallery-toolbar {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 1rem;
  flex-wrap: wrap;
  padding: 0.9rem 1.1rem;
  background: #f8fbff;
  border: 1px solid #dbeafe;
  border-radius: 12px;
}

.gallery-toolbar-info {
  display: flex;
  flex-direction: column;
  gap: 0.45rem;
  flex: 1 1 420px;
}

.gallery-title-row {
  display: flex;
  align-items: center;
  gap: 0.6rem;
  flex-wrap: wrap;
}

.gallery-count-badge {
  background: #0f2d59;
  color: #ffffff;
  font-size: 0.75rem;
  font-weight: 800;
  padding: 0.18rem 0.6rem;
  border-radius: 999px;
}

.tooth-filter-note,
.compare-hint {
  margin: 0;
  font-size: 0.84rem;
  color: #475569;
}

.compare-slots {
  display: flex;
  align-items: center;
  gap: 0.55rem;
  flex-wrap: wrap;
}

.compare-slot {
  display: inline-flex;
  align-items: center;
  gap: 0.4rem;
  padding: 0.25rem 0.65rem;
  border-radius: 8px;
  background: #ffffff;
  border: 1px dashed #cbd5e1;
  color: #64748b;
  font-size: 0.78rem;
  max-width: 260px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.compare-slot em {
  font-style: normal;
  font-weight: 800;
  color: #0f2d59;
}

.compare-slot--filled {
  border-style: solid;
  border-color: #0284c7;
  background: #e0f2fe;
  color: #0369a1;
  font-weight: 700;
}

.gallery-toolbar-actions {
  display: flex;
  align-items: center;
  gap: 0.6rem;
  flex-wrap: wrap;
}

.btn-compare,
.btn-refresh,
.btn-view-card,
.btn-attach,
.btn-load-more {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 0.35rem;
  min-height: 36px;
  padding: 0.45rem 0.9rem;
  border-radius: 8px;
  font: inherit;
  font-size: 0.84rem;
  font-weight: 700;
  cursor: pointer;
  transition: all 0.15s ease;
}

.btn-compare {
  background: #0284c7;
  color: #ffffff;
  border: 1px solid #0284c7;
}

.btn-compare:hover:not(:disabled) {
  background: #0369a1;
}

.btn-compare:disabled {
  background: #cbd5e1;
  border-color: #cbd5e1;
  color: #475569;
  cursor: not-allowed;
}

.btn-refresh,
.btn-load-more {
  background: #ffffff;
  color: #334155;
  border: 1px solid #cbd5e1;
}

.btn-refresh:hover:not(:disabled),
.btn-load-more:hover:not(:disabled) {
  background: #f1f5f9;
}

.empty-gallery {
  padding: 2.5rem 1rem;
  text-align: center;
  border: 1px dashed #cbd5e1;
  border-radius: 12px;
  color: #64748b;
  background: #f8fafc;
}

.empty-gallery-icon {
  display: block;
  font-size: 2rem;
  margin-bottom: 0.4rem;
}

fieldset {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 0.85rem 1.15rem;
  border: 1px solid #bae6fd;
  background: linear-gradient(180deg, #f0f9ff 0%, #ffffff 100%);
  border-radius: 14px;
  padding: 1.25rem;
  box-shadow: 0 4px 14px rgba(2, 132, 199, 0.06);
  box-sizing: border-box;
}

legend {
  font-weight: 800;
  color: #0284c7;
  padding: 0 0.65rem;
  font-size: 0.98rem;
  background: #fff;
  border-radius: 6px;
  border: 1px solid #bae6fd;
}

fieldset > label, fieldset > input, fieldset > select, fieldset > textarea, fieldset > small, fieldset > button, fieldset > p {
  grid-column: span 1;
}

fieldset > label[for="image-file"],
fieldset > input#image-file,
fieldset > small#image-rules,
fieldset > label[for="image-notes"],
fieldset > textarea#image-notes {
  grid-column: span 2;
}

fieldset input, fieldset select, fieldset textarea {
  font: inherit;
  padding: 0.5rem 0.75rem;
  min-height: 38px;
  border: 1px solid #cbd5e1;
  border-radius: 8px;
  box-sizing: border-box;
  background: #fff;
  min-width: 0;
}

fieldset button {
  cursor: pointer;
  font-weight: 700;
  min-height: 38px;
  padding: 0.45rem 0.9rem;
  border-radius: 8px;
  background: #0284c7;
  color: #fff;
  border: none;
}

fieldset button:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.image-list {
  list-style: none;
  padding: 0;
  margin: 0;
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(295px, 1fr));
  gap: 1.1rem;
}

.image-card {
  border: 1px solid #e2e8f0;
  background: #ffffff;
  border-radius: 14px;
  overflow: hidden;
  box-shadow: 0 2px 10px rgba(15, 23, 42, 0.04);
  display: flex;
  flex-direction: column;
  transition: transform 0.18s ease, box-shadow 0.18s ease, border-color 0.18s ease;
}

.image-card:hover {
  transform: translateY(-2px);
  border-color: #7dd3fc;
  box-shadow: 0 10px 24px rgba(2, 132, 199, 0.12);
}

.image-card--selected {
  border-color: #0284c7;
  box-shadow: 0 0 0 2px rgba(2, 132, 199, 0.25);
  background: #f8fcff;
}

.image-card-media {
  position: relative;
  background: #0f172a;
}

.category-pill {
  position: absolute;
  top: 0.6rem;
  left: 0.6rem;
  background: rgba(15, 23, 42, 0.78);
  backdrop-filter: blur(4px);
  color: #ffffff;
  font-size: 0.72rem;
  font-weight: 700;
  padding: 0.2rem 0.55rem;
  border-radius: 999px;
  pointer-events: none;
}

.compare-order-pill {
  position: absolute;
  top: 0.6rem;
  right: 0.6rem;
  background: #0284c7;
  color: #ffffff;
  font-size: 0.72rem;
  font-weight: 800;
  padding: 0.2rem 0.6rem;
  border-radius: 999px;
  box-shadow: 0 2px 6px rgba(0, 0, 0, 0.25);
  pointer-events: none;
}

.image-card-body {
  padding: 0.85rem 1rem 0.6rem;
  display: flex;
  flex-direction: column;
  gap: 0.4rem;
  flex: 1;
}

.image-card-badges {
  display: flex;
  align-items: center;
  gap: 0.35rem;
  flex-wrap: wrap;
}

.meta-chip {
  font-size: 0.72rem;
  font-weight: 700;
  padding: 0.14rem 0.5rem;
  border-radius: 6px;
  background: #f1f5f9;
  color: #475569;
}

.meta-chip--visit {
  background: #eff6ff;
  color: #1d4ed8;
}

.meta-chip--tooth {
  background: #ecfeff;
  color: #0e7490;
}

.image-filename {
  font-size: 0.94rem;
  font-weight: 800;
  color: #0f172a;
  line-height: 1.35;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.image-dims {
  margin: 0;
  font-size: 0.78rem;
  color: #64748b;
}

.image-notes {
  margin: 0.2rem 0 0;
  white-space: pre-wrap;
  background: #f8fafc;
  padding: 0.5rem 0.65rem;
  border-radius: 8px;
  font-size: 0.82rem;
  color: #334155;
  border: 1px solid #e2e8f0;
  line-height: 1.4;
}

.image-card-footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.5rem;
  padding: 0.65rem 1rem;
  border-top: 1px solid #f1f5f9;
  background: #fbfdff;
}

.compare-check-label {
  display: inline-flex;
  align-items: center;
  gap: 0.45rem;
  flex: 1;
  min-width: 0;
  font-size: 0.8rem;
  font-weight: 700;
  color: #334155;
  cursor: pointer;
}

.compare-check-label span {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.compare-check-label input {
  width: 1rem;
  height: 1rem;
  accent-color: #0284c7;
  flex-shrink: 0;
}

.compare-check-label--checked {
  color: #0369a1;
}

.btn-view-card {
  background: #eff6ff;
  color: #1d4ed8;
  border: 1px solid #bfdbfe;
  min-height: 32px;
  padding: 0.25rem 0.65rem;
  font-size: 0.78rem;
  flex-shrink: 0;
}

.btn-view-card:hover {
  background: #dbeafe;
}

.attach-box {
  padding: 0.65rem 1rem 0.85rem;
  border-top: 1px solid #e2e8f0;
  background: #f8fafc;
  display: flex;
  flex-direction: column;
  gap: 0.35rem;
}

.attach-box label {
  font-size: 0.78rem;
  font-weight: 700;
  color: #475569;
}

.attach-row {
  display: flex;
  gap: 0.45rem;
}

.attach-row select {
  flex: 1;
  min-width: 0;
  padding: 0.35rem 0.5rem;
  border: 1px solid #cbd5e1;
  border-radius: 6px;
  font: inherit;
  font-size: 0.82rem;
}

.btn-attach {
  background: #0f2d59;
  color: #fff;
  border: none;
  min-height: 32px;
  padding: 0.3rem 0.65rem;
  font-size: 0.78rem;
}

.error {
  color: #b91c1c;
  background: #fef2f2;
  border: 1px solid #fecaca;
  padding: 0.75rem 1rem;
  border-radius: 8px;
  font-weight: 500;
}

.target-error-banner {
  grid-column: span 2;
  margin: 0;
  padding: 0.65rem 0.85rem;
  border-radius: 8px;
  border: 1px solid #fcd34d;
  background: #fffbeb;
  color: #92400e;
  font-size: 0.84rem;
  font-weight: 600;
}

.upload-feedback {
  display: flex;
  align-items: center;
  gap: 0.65rem;
  padding: 0.78rem 1rem;
  border-radius: 10px;
  border: 1px solid transparent;
  font-size: 0.9rem;
  font-weight: 600;
  line-height: 1.4;
}

.upload-feedback--info {
  background: #eff6ff;
  border-color: #93c5fd;
  color: #1e40af;
}

.upload-feedback--success {
  background: #ecfdf5;
  border-color: #6ee7b7;
  color: #065f46;
}

.upload-feedback--error {
  background: #fef2f2;
  border-color: #fca5a5;
  color: #b91c1c;
}

.upload-feedback-text {
  flex: 1;
  min-width: 0;
}

.upload-feedback-close,
.image-toast-close {
  border: none;
  background: transparent;
  color: inherit;
  cursor: pointer;
  font-size: 0.9rem;
  font-weight: 800;
  padding: 0.15rem 0.4rem;
  border-radius: 6px;
  flex-shrink: 0;
}

.upload-feedback-close:hover,
.image-toast-close:hover {
  background: rgba(15, 23, 42, 0.08);
}

.image-toast {
  position: fixed;
  top: 1.15rem;
  right: 1.15rem;
  z-index: 1200;
  max-width: min(440px, calc(100vw - 1.5rem));
  display: flex;
  align-items: flex-start;
  gap: 0.6rem;
  padding: 0.85rem 1rem;
  border-radius: 12px;
  border: 1px solid transparent;
  box-shadow: 0 12px 30px rgba(15, 23, 42, 0.18);
  font-size: 0.88rem;
  font-weight: 650;
  line-height: 1.4;
  animation: imageToastSlide 0.2s ease-out;
}

.image-toast--success {
  background: #ecfdf5;
  border-color: #10b981;
  color: #065f46;
}

.image-toast--error {
  background: #fef2f2;
  border-color: #ef4444;
  color: #991b1b;
}

.image-toast--info {
  background: #eff6ff;
  border-color: #3b82f6;
  color: #1e3a8a;
}

.image-toast-text {
  flex: 1;
  min-width: 0;
}

@keyframes imageToastSlide {
  from {
    opacity: 0;
    transform: translateY(-8px);
  }
  to {
    opacity: 1;
    transform: translateY(0);
  }
}

@media (max-width: 520px) {
  .image-toast {
    left: 0.75rem;
    right: 0.75rem;
    max-width: none;
  }
}

@media (max-width: 768px) {
  fieldset {
    grid-template-columns: 1fr;
  }
  fieldset > * {
    grid-column: span 1 !important;
  }
  .image-list {
    grid-template-columns: 1fr;
  }
}
</style>
