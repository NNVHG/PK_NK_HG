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
    <form v-if="canUpload" class="upload-form" @submit.prevent="upload">
      <fieldset class="upload-fieldset" :disabled="busy">
        <legend class="upload-legend">
          <svg class="upload-legend-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
            <rect x="3" y="3" width="18" height="18" rx="3" />
            <circle cx="8.5" cy="8.5" r="1.5" />
            <path d="m21 15-4.5-4.5L9 18" />
          </svg>
          <span>Tải ảnh và gắn thông tin</span>
        </legend>

        <div class="upload-field upload-field--full">
          <label for="image-file" class="upload-label">Tệp ảnh</label>
          <div
            class="file-dropzone"
            :class="{
              'is-dragging': isDragging,
              'has-file': Boolean(file),
              'is-invalid': validationTarget === 'file'
            }"
            @dragover.prevent="onDragOver"
            @dragleave.prevent="isDragging = false"
            @drop.prevent="handleFileDrop"
          >
            <input
              id="image-file"
              :key="fileKey"
              ref="fileInput"
              type="file"
              accept="image/jpeg,image/png,image/webp"
              class="file-dropzone-input"
              :class="{ 'is-compact-input': Boolean(file) }"
              :aria-invalid="validationTarget === 'file'"
              :aria-describedby="validationTarget === 'file' ? 'image-rules image-error' : 'image-rules'"
              @change="selectFile"
            />

            <div v-if="!file" class="file-dropzone-empty">
              <span class="file-dropzone-circle" aria-hidden="true">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                  <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4" />
                  <polyline points="17 8 12 3 7 8" />
                  <line x1="12" y1="3" x2="12" y2="15" />
                </svg>
              </span>
              <div class="file-dropzone-copy">
                <strong>Nhấn để chọn ảnh hoặc kéo thả tệp vào đây</strong>
                <span>Hỗ trợ JPG, PNG, WebP (tối đa 10MB)</span>
              </div>
              <span class="file-dropzone-pill" aria-hidden="true">Chọn tệp ảnh</span>
            </div>

            <div v-else class="file-preview-card">
              <div class="file-preview-thumb" aria-hidden="true">
                <img v-if="previewUrl" :src="previewUrl" :alt="file.name" />
                <svg v-else viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">
                  <rect x="3" y="4" width="18" height="16" rx="2" />
                  <circle cx="8.5" cy="9.5" r="1.5" />
                  <path d="m21 15-4.5-4.5L9 18" />
                </svg>
              </div>
              <div class="file-preview-info">
                <strong class="file-preview-name" :title="file.name">{{ file.name }}</strong>
                <div class="file-preview-meta">
                  <span class="file-preview-badge">{{ fileFormatBadge(file) }}</span>
                  <span>{{ formatFileSize(file.size) }}</span>
                </div>
              </div>
              <div class="file-preview-actions">
                <label for="image-file" class="preview-action-btn preview-action-btn--change">Đổi ảnh</label>
                <button type="button" class="preview-action-btn preview-action-btn--clear" :disabled="busy" @click="clearSelectedFile">✕ Xóa chọn</button>
              </div>
            </div>
          </div>
          <small id="image-rules" class="upload-rules">JPG, PNG, WebP; tối đa 10MB/tệp, 4096px mỗi chiều. Mỗi ca tối đa 20 ảnh, 3 ảnh/răng và 100MB.</small>
        </div>

        <div class="upload-meta-grid">
          <div class="upload-field">
            <label for="image-category" class="upload-label">Phân loại</label>
            <select id="image-category" v-model="category" class="upload-control">
              <option v-for="(label, key) in categories" :key="key" :value="key">{{ label }}</option>
            </select>
          </div>

          <div class="upload-field">
            <label for="image-visit" class="upload-label">Lần khám</label>
            <select id="image-visit" v-model="visitId" class="upload-control" :disabled="preferredVisitId != null">
              <option v-if="preferredVisitId == null" :value="null">Lưu riêng theo bệnh nhân</option>
              <option v-for="visit in targets" :key="visit.visitId" :value="visit.visitId">#{{ visit.visitId }} · {{ visit.status === 'Correcting' ? 'Đính chính' : visit.status === 'Created' ? 'Chưa bắt đầu' : 'Đang khám' }}</option>
            </select>
          </div>
        </div>

        <div class="upload-field upload-field--full">
          <div class="upload-label-row">
            <label for="image-notes" class="upload-label">Ghi chú ảnh (không bắt buộc)</label>
            <span class="upload-char-count">{{ notes.length }}/500</span>
          </div>
          <textarea
            id="image-notes"
            ref="notesInput"
            v-model="notes"
            class="upload-control upload-textarea"
            maxlength="500"
            rows="2"
            placeholder="Nhập mô tả tình trạng, vị trí chụp hoặc lưu ý thêm cho ảnh..."
            :aria-invalid="validationTarget === 'notes'"
            :aria-describedby="validationTarget === 'notes' ? 'image-error' : undefined"
          />
        </div>

        <p v-if="targetError" role="alert" class="target-error-banner">{{ targetError }}</p>

        <div class="upload-actions">
          <button type="button" class="btn-upload-secondary" :disabled="loadingTargets || busy" @click="loadTargets">
            {{ loadingTargets ? 'Đang tải ca...' : '🔄 Tải lại ca có thể gắn' }}
          </button>
          <button type="submit" class="btn-upload-primary" :disabled="busy">
            <svg class="btn-upload-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
              <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4" />
              <polyline points="17 8 12 3 7 8" />
              <line x1="12" y1="3" x2="12" y2="15" />
            </svg>
            <span>{{ busy ? 'Đang lưu...' : 'Tải ảnh lên' }}</span>
          </button>
        </div>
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
const isDragging = ref(false), previewUrl = ref('');
const notesInput = ref<HTMLTextAreaElement | null>(null), validationTarget = ref<'file' | 'notes' | ''>('');
const category = ref('Intraoral'), notes = ref(''), visitId = ref<number | null>(null);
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
function revokePreview() {
  if (previewUrl.value && typeof URL !== 'undefined' && typeof URL.revokeObjectURL === 'function') {
    URL.revokeObjectURL(previewUrl.value);
  }
  previewUrl.value = '';
}
function formatFileSize(bytes: number) {
  if (!Number.isFinite(bytes) || bytes <= 0) return '0 KB';
  if (bytes >= 1024 * 1024) return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
  return `${Math.max(1, Math.ceil(bytes / 1024))} KB`;
}
function fileFormatBadge(target: Pick<File, 'name' | 'type'>) {
  if (target.type === 'image/png') return 'PNG';
  if (target.type === 'image/webp') return 'WEBP';
  if (target.type === 'image/jpeg') return 'JPG';
  return target.name.split('.').pop()?.toUpperCase() || 'ẢNH';
}
function applySelectedFile(nextFile: File | null) {
  revokePreview();
  file.value = nextFile;
  error.value = imageFileError(nextFile);
  validationTarget.value = error.value ? 'file' : '';
  success.value = '';
  if (error.value) {
    showToast('error', error.value, 5000);
    return;
  }
  clearToast();
  if (nextFile && typeof URL !== 'undefined' && typeof URL.createObjectURL === 'function' && typeof Blob !== 'undefined' && nextFile instanceof Blob) {
    previewUrl.value = URL.createObjectURL(nextFile);
  }
}
function selectFile(event: Event) {
  applySelectedFile((event.target as HTMLInputElement).files?.[0] ?? null);
}
function onDragOver() {
  if (!busy.value) isDragging.value = true;
}
function handleFileDrop(event: DragEvent) {
  isDragging.value = false;
  if (busy.value) return;
  applySelectedFile(event.dataTransfer?.files?.[0] ?? null);
}
function clearSelectedFile() {
  revokePreview();
  isDragging.value = false;
  file.value = null;
  fileKey.value++;
  error.value = '';
  validationTarget.value = '';
  clearToast();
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
  const tooth = props.toothNumber ?? null;
  if (!error.value && !validImageTooth(tooth)) { error.value = 'Số răng FDI của ngữ cảnh hiện tại không hợp lệ.'; }
  if (error.value) {
    showToast('error', error.value, 5000);
    (validationTarget.value === 'notes' ? notesInput.value : fileInput.value)?.focus();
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
    revokePreview();
    isDragging.value = false;
    file.value = null; notes.value = '';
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
  revokePreview();
  isDragging.value = false;
  store.clear();
  comparisonIds.value = [];
  viewerImages.value = [];
  file.value = null;
  notes.value = '';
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
onUnmounted(() => { generation++; clearToast(); revokePreview(); isDragging.value = false; viewerImages.value = []; comparisonIds.value = []; file.value = null; notes.value = ''; store.clear(); });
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

.upload-fieldset {
  display: flex;
  flex-direction: column;
  gap: 1rem;
  margin: 0;
  border: 1px solid #dbeafe;
  background: #ffffff;
  border-radius: 16px;
  padding: 1.25rem 1.35rem;
  box-shadow: 0 4px 16px rgba(15, 45, 89, 0.05);
  box-sizing: border-box;
}

.upload-legend {
  display: inline-flex;
  align-items: center;
  gap: 0.45rem;
  font-weight: 800;
  color: #0f2d59;
  padding: 0.2rem 0.75rem;
  font-size: 0.96rem;
  background: #eff6ff;
  border-radius: 999px;
  border: 1px solid #bfdbfe;
}

.upload-legend-icon {
  width: 1.05rem;
  height: 1.05rem;
  color: #0284c7;
  flex-shrink: 0;
}

.upload-meta-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0.9rem 1.15rem;
}

.upload-field {
  display: flex;
  flex-direction: column;
  gap: 0.4rem;
  min-width: 0;
}

.upload-label-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.5rem;
}

.upload-label {
  font-size: 0.84rem;
  font-weight: 700;
  color: #1e293b;
}

.upload-char-count {
  font-size: 0.74rem;
  font-weight: 600;
  color: #64748b;
  font-variant-numeric: tabular-nums;
}

.upload-control {
  width: 100%;
  font: inherit;
  font-size: 0.9rem;
  padding: 0.55rem 0.8rem;
  min-height: 40px;
  border: 1px solid #cbd5e1;
  border-radius: 10px;
  box-sizing: border-box;
  background: #ffffff;
  color: #0f172a;
  min-width: 0;
  transition: border-color 0.15s ease, box-shadow 0.15s ease;
}

.upload-control:focus {
  outline: none;
  border-color: #0284c7;
  box-shadow: 0 0 0 3px rgba(2, 132, 199, 0.15);
}

.upload-control:disabled {
  background: #f8fafc;
  color: #64748b;
  cursor: not-allowed;
}

.upload-textarea {
  resize: vertical;
  min-height: 70px;
  line-height: 1.45;
}

.file-dropzone {
  position: relative;
  border: 2px dashed #93c5fd;
  border-radius: 14px;
  background: linear-gradient(180deg, #f8fbff 0%, #f0f9ff 100%);
  padding: 1.15rem 1rem;
  transition: border-color 0.15s ease, background-color 0.15s ease, box-shadow 0.15s ease;
}

.file-dropzone:hover:not(.has-file) {
  border-color: #0284c7;
  background: #eff6ff;
}

.file-dropzone.is-dragging {
  border-color: #0369a1;
  background: #e0f2fe;
  box-shadow: 0 0 0 4px rgba(2, 132, 199, 0.16);
}

.file-dropzone:focus-within {
  border-color: #0284c7;
  box-shadow: 0 0 0 3px rgba(2, 132, 199, 0.2);
}

.file-dropzone.has-file {
  border-style: solid;
  border-color: #bae6fd;
  background: #f8fafc;
  padding: 0.75rem 0.9rem;
}

.file-dropzone.is-invalid {
  border-color: #ef4444;
  background: #fef2f2;
}

.file-dropzone-input {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  opacity: 0;
  cursor: pointer;
  z-index: 1;
}

.file-dropzone-input.is-compact-input {
  width: 1px;
  height: 1px;
  inset: auto;
  pointer-events: none;
}

.file-dropzone-empty {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
  flex-wrap: wrap;
}

.file-dropzone-circle {
  width: 2.75rem;
  height: 2.75rem;
  border-radius: 999px;
  background: #dbeafe;
  color: #0284c7;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
}

.file-dropzone-circle svg {
  width: 1.35rem;
  height: 1.35rem;
}

.file-dropzone-copy {
  flex: 1 1 220px;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 0.18rem;
}

.file-dropzone-copy strong {
  font-size: 0.92rem;
  font-weight: 800;
  color: #0f2d59;
}

.file-dropzone-copy span {
  font-size: 0.8rem;
  color: #475569;
}

.file-dropzone-pill {
  flex-shrink: 0;
  padding: 0.45rem 0.9rem;
  border-radius: 9px;
  background: #0284c7;
  color: #ffffff;
  font-size: 0.82rem;
  font-weight: 700;
  box-shadow: 0 2px 6px rgba(2, 132, 199, 0.22);
}

.file-preview-card {
  position: relative;
  z-index: 2;
  display: flex;
  align-items: center;
  gap: 0.85rem;
  flex-wrap: wrap;
}

.file-preview-thumb {
  width: 3.5rem;
  height: 3.5rem;
  border-radius: 10px;
  border: 1px solid #cbd5e1;
  background: #0f172a;
  color: #7dd3fc;
  overflow: hidden;
  display: flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
}

.file-preview-thumb img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.file-preview-thumb svg {
  width: 1.5rem;
  height: 1.5rem;
}

.file-preview-info {
  flex: 1 1 180px;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 0.25rem;
}

.file-preview-name {
  font-size: 0.9rem;
  font-weight: 800;
  color: #0f172a;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.file-preview-meta {
  display: flex;
  align-items: center;
  gap: 0.45rem;
  font-size: 0.78rem;
  color: #475569;
  font-weight: 600;
}

.file-preview-badge {
  padding: 0.1rem 0.45rem;
  border-radius: 6px;
  background: #dbeafe;
  color: #1d4ed8;
  font-size: 0.72rem;
  font-weight: 800;
}

.file-preview-actions {
  display: flex;
  align-items: center;
  gap: 0.45rem;
  flex-shrink: 0;
}

.preview-action-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-height: 34px;
  padding: 0.3rem 0.75rem;
  border-radius: 8px;
  font: inherit;
  font-size: 0.8rem;
  font-weight: 700;
  cursor: pointer;
  transition: background-color 0.15s ease, border-color 0.15s ease;
}

.preview-action-btn--change {
  border: 1px solid #bfdbfe;
  background: #eff6ff;
  color: #1d4ed8;
}

.preview-action-btn--change:hover {
  background: #dbeafe;
}

.preview-action-btn--clear {
  border: 1px solid #fecaca;
  background: #fff5f5;
  color: #b91c1c;
}

.preview-action-btn--clear:hover:not(:disabled) {
  background: #fee2e2;
}

.upload-rules {
  font-size: 0.78rem;
  color: #64748b;
  line-height: 1.4;
}

.upload-actions {
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: 0.65rem;
  flex-wrap: wrap;
  padding-top: 0.25rem;
  border-top: 1px solid #f1f5f9;
}

.btn-upload-secondary,
.btn-upload-primary {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 0.4rem;
  min-height: 40px;
  padding: 0.5rem 1rem;
  border-radius: 10px;
  font: inherit;
  font-size: 0.88rem;
  font-weight: 700;
  cursor: pointer;
  transition: background-color 0.15s ease, border-color 0.15s ease, box-shadow 0.15s ease;
}

.btn-upload-secondary {
  border: 1px solid #cbd5e1;
  background: #ffffff;
  color: #334155;
}

.btn-upload-secondary:hover:not(:disabled) {
  background: #f8fafc;
  border-color: #94a3b8;
}

.btn-upload-primary {
  border: 1px solid #0284c7;
  background: #0284c7;
  color: #ffffff;
  box-shadow: 0 2px 8px rgba(2, 132, 199, 0.24);
}

.btn-upload-primary:hover:not(:disabled) {
  background: #0369a1;
  border-color: #0369a1;
}

.btn-upload-secondary:disabled,
.btn-upload-primary:disabled {
  opacity: 0.55;
  cursor: not-allowed;
  box-shadow: none;
}

.btn-upload-icon {
  width: 1rem;
  height: 1rem;
  flex-shrink: 0;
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
  .upload-meta-grid {
    grid-template-columns: 1fr;
  }
  .upload-actions {
    justify-content: stretch;
  }
  .btn-upload-secondary,
  .btn-upload-primary {
    flex: 1 1 180px;
  }
  .image-list {
    grid-template-columns: 1fr;
  }
}
</style>
