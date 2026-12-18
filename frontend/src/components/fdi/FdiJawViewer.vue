<template>
  <section class="jaw-viewer" aria-label="Mô hình 3D sơ đồ FDI">
    <div v-if="!unavailable" class="viewer-bar">
      <div class="jaw-tabs" role="group" aria-label="Vùng hàm hiển thị">
        <button
          v-for="option in jawOptions" :key="option.value" type="button"
          :aria-pressed="jaw === option.value" @click="jaw = option.value"
        >{{ option.label }}</button>
      </div>
      <div class="viewer-actions-right">
        <button
          v-if="canCompareXray"
          type="button"
          class="xray-toggle-btn"
          :aria-pressed="compareXray"
          @click="toggleXrayCompare"
        >
          <svg
            v-if="compareXray"
            class="xray-btn-icon xray-btn-icon--close"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            stroke-width="2"
            stroke-linecap="round"
            stroke-linejoin="round"
            aria-hidden="true"
          >
            <circle cx="12" cy="12" r="9" />
            <path d="m15 9-6 6M9 9l6 6" />
          </svg>
          <svg
            v-else
            class="xray-btn-icon"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            stroke-width="2"
            stroke-linecap="round"
            stroke-linejoin="round"
            aria-hidden="true"
          >
            <rect x="3" y="4" width="18" height="16" rx="2" />
            <line x1="12" y1="4" x2="12" y2="20" />
            <circle cx="7.5" cy="11.5" r="2" />
            <path d="M15.5 9.5h2M15.5 13h2M16.5 8.5v6" />
          </svg>
          <span>{{ compareXray ? 'Đóng so sánh X-quang' : 'So sánh ảnh X-quang' }}</span>
        </button>
        <div class="camera-controls" role="group" aria-label="Góc nhìn 3D">
          <button type="button" aria-label="Thu nhỏ mô hình" @click="scene?.zoom(1.18)">−</button>
          <button type="button" aria-label="Phóng to mô hình" @click="scene?.zoom(1 / 1.18)">+</button>
          <button type="button" @click="scene?.resetView()">Góc mặc định</button>
        </div>
      </div>
    </div>

    <div v-if="!unavailable && problemTeeth.length" class="problem-teeth-bar" role="region" aria-label="Răng có ghi nhận lưu ý">
      <span class="problem-teeth-title">Răng có ghi nhận ({{ problemTeeth.length }}):</span>
      <div class="problem-teeth-chips">
        <button
          v-for="item in problemTeeth"
          :key="item.toothNumber"
          type="button"
          class="problem-chip"
          :class="{ 'is-focused': focusedTooth === item.toothNumber }"
          :aria-pressed="focusedTooth === item.toothNumber"
          @click="focusedTooth = item.toothNumber"
        >
          <span class="problem-chip-dot" :style="{ backgroundColor: item.hex }" aria-hidden="true"></span>
          <strong>R{{ item.toothNumber }}</strong>
          <span class="problem-chip-label">{{ item.label }}</span>
        </button>
      </div>
    </div>

    <div
      v-if="!unavailable && compareXray && canCompareXray"
      class="xray-compare-toolbar"
      role="region"
      aria-label="Thanh điều khiển đối chiếu phim X-quang"
    >
      <div class="xray-toolbar-top">
        <div class="xray-pane-title-group">
          <h2>
            <svg
              class="xray-btn-icon"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              stroke-width="2"
              stroke-linecap="round"
              stroke-linejoin="round"
              aria-hidden="true"
            >
              <rect x="3" y="4" width="18" height="16" rx="2" />
              <line x1="12" y1="4" x2="12" y2="20" />
              <circle cx="7.5" cy="11.5" r="2" />
              <path d="M15.5 9.5h2M15.5 13h2M16.5 8.5v6" />
            </svg>
            <span>Đối chiếu 3D &amp; Phim X-quang</span>
          </h2>
          <span class="xray-focus-badge">{{ focusedTooth ? `Răng #${focusedTooth}` : 'Toàn hàm' }}</span>
        </div>
        <div class="xray-filter-bar">
          <div class="xray-filter-group" role="group" aria-label="Loại ảnh đối chiếu">
            <button
              type="button"
              class="xray-filter-btn"
              :aria-pressed="xrayTypeFilter === 'xray'"
              @click="xrayTypeFilter = 'xray'"
            >
              Phim X-quang ({{ xrayOnlyCount }})
            </button>
            <button
              type="button"
              class="xray-filter-btn"
              :aria-pressed="xrayTypeFilter === 'all'"
              @click="xrayTypeFilter = 'all'"
            >
              Tất cả ảnh ({{ xrayItems.length }})
            </button>
          </div>
          <div v-if="focusedTooth != null" class="xray-filter-group" role="group" aria-label="Phạm vi theo răng">
            <button
              type="button"
              class="xray-filter-btn"
              :aria-pressed="xrayToothScope === 'smart'"
              @click="xrayToothScope = 'smart'"
            >
              Ưu tiên Răng #{{ focusedTooth }} &amp; toàn hàm
            </button>
            <button
              type="button"
              class="xray-filter-btn"
              :aria-pressed="xrayToothScope === 'tooth'"
              @click="xrayToothScope = 'tooth'"
            >
              Chỉ Răng #{{ focusedTooth }}
            </button>
          </div>
          <button type="button" class="xray-mini-btn" :disabled="xrayLoading" @click="loadXrayImages(false)">
            {{ xrayLoading ? 'Đang tải...' : '🔄 Tải lại' }}
          </button>
          <button type="button" class="xray-mini-btn xray-close-btn" @click="closeXrayCompare">
            ✕ Đóng
          </button>
        </div>
      </div>

      <p v-if="xrayContextNote" class="xray-context-note" role="status">{{ xrayContextNote }}</p>

      <div v-if="filteredXrayImages.length > 1 || xrayHasMore" class="xray-film-strip" role="region" aria-label="Chọn nhanh phim X-quang">
        <button
          v-for="img in filteredXrayImages"
          :key="img.id"
          type="button"
          class="xray-film-chip"
          :class="{ 'is-tooth-match': focusedTooth != null && img.toothNumber === focusedTooth }"
          :aria-pressed="activeXrayImage?.id === img.id"
          @click="selectedXrayId = img.id"
        >
          <span>{{ img.toothNumber ? `R#${img.toothNumber}` : 'Toàn hàm' }}</span>
          <span>· {{ formatDentalImageCategory(img.category, true) }}</span>
          <span>· {{ formatShortDate(img.createdAt) }}</span>
          <em v-if="visitId && img.visitId === visitId" class="xray-visit-tag">Ca này</em>
        </button>
        <button
          v-if="xrayHasMore"
          type="button"
          class="xray-load-more-btn"
          :disabled="xrayLoading"
          @click="loadXrayImages(true)"
        >
          {{ xrayLoading ? 'Đang tải...' : '+ Tải thêm ảnh' }}
        </button>
      </div>

      <div v-if="quickUploadSuccess" role="status" class="xray-upload-success">
        <span>{{ quickUploadSuccess }}</span>
        <button type="button" class="xray-upload-success-close" aria-label="Đóng thông báo" @click="quickUploadSuccess = ''">✕</button>
      </div>

      <p v-if="xrayError && activeXrayImage" role="alert" class="xray-inline-error">{{ xrayError }}</p>
    </div>

    <div class="viewer-content" :class="{ 'is-comparing-xray': compareXray && canCompareXray }">
      <div v-if="unavailable" class="viewer-unavailable" role="status">
        <strong>Không thể mở mô hình 3D</strong>
        <p>Trình duyệt hoặc thiết bị hiện không hỗ trợ WebGL. Bạn vẫn có thể xem và chọn răng trong sơ đồ 2D.</p>
        <button type="button" @click="emit('compare', null)">Về sơ đồ 2D</button>
      </div>
      <div v-else class="stage-column" :class="{ 'compare-card compare-card--3d': compareXray && canCompareXray }">
        <div v-if="compareXray && canCompareXray" class="compare-stage-head">
          <div class="compare-stage-title">
            <span class="compare-stage-badge">Mô hình 3D</span>
            <strong>{{ activeJawLabel }} · {{ focusedTooth ? `Răng #${focusedTooth}` : 'Chưa chọn răng' }}</strong>
          </div>
          <div class="compare-stage-tools" role="group" aria-label="Điều khiển nhanh mô hình 3D">
            <button type="button" aria-label="Thu nhỏ mô hình 3D" title="Thu nhỏ" @click="scene?.zoom(1.18)">−</button>
            <button type="button" aria-label="Phóng to mô hình 3D" title="Phóng to" @click="scene?.zoom(1 / 1.18)">+</button>
            <button type="button" @click="scene?.resetView()">Đặt lại</button>
          </div>
        </div>
        <div ref="viewport" class="viewer-stage">
          <canvas
            ref="canvas" tabindex="0" aria-label="Mô hình cung răng 3D" :aria-describedby="hintId"
            @keydown="handleKeys" @webglcontextlost.prevent="handleContextLoss"
          ></canvas>
          <span v-if="labelPosition && focusedTooth" class="tooth-pin" :style="{ left: labelPosition.x + '%', top: labelPosition.y + '%' }" aria-hidden="true">
            FDI {{ focusedTooth }}
          </span>
          <span class="model-note">Minh họa theo sơ đồ FDI</span>
        </div>
        <p v-if="compareXray && canCompareXray" class="compare-stage-foot">
          <span>Kéo chuột để xoay · Lăn chuột thu phóng · Nhấp vào răng để đối chiếu</span>
        </p>
      </div>

      <section
        v-if="!unavailable && compareXray && canCompareXray"
        class="compare-card compare-card--xray"
        aria-label="Đối chiếu phim X-quang với mô hình 3D"
      >
        <DentalImageCanvas
          v-if="activeXrayImage"
          :image="activeXrayImage"
          label="Phim X-quang"
          variant="stage"
        />
        <div v-else class="xray-placeholder-shell">
          <div class="compare-stage-head">
            <div class="compare-stage-title">
              <span class="compare-stage-badge">Phim X-quang</span>
              <strong>{{ focusedTooth ? `Răng #${focusedTooth}` : 'Toàn hàm' }}</strong>
            </div>
          </div>
          <div v-if="xrayLoading" class="xray-placeholder-viewport" role="status">
            Đang tải danh sách phim X-quang của bệnh nhân...
          </div>
          <div v-else-if="xrayError" class="xray-placeholder-viewport is-error" role="alert">
            <p>{{ xrayError }}</p>
            <button type="button" @click="loadXrayImages(false)">Thử tải lại</button>
          </div>
          <div v-else class="xray-placeholder-viewport is-empty">
            <svg
              class="xray-empty-icon"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              stroke-width="1.75"
              stroke-linecap="round"
              stroke-linejoin="round"
              aria-hidden="true"
            >
              <rect x="3" y="4" width="18" height="16" rx="2" />
              <circle cx="8.5" cy="9.5" r="1.5" />
              <path d="m21 15-4.5-4.5L9 18" />
            </svg>
            <strong class="xray-empty-heading">{{ xrayEmptyHeading }}</strong>
            <p class="xray-empty-desc">{{ xrayEmptyMessage }}</p>
            <form v-if="canUploadImages" class="xray-quick-upload" @submit.prevent="uploadQuickXray">
              <div class="xray-quick-row">
                <label class="xray-quick-field">
                  <span>Chọn tệp phim X-quang</span>
                  <input
                    :key="quickUploadKey"
                    type="file"
                    accept="image/jpeg,image/png,image/webp"
                    :disabled="quickUploading"
                    @change="selectQuickUploadFile"
                  />
                </label>
              </div>
              <div class="xray-quick-row xray-quick-row--split">
                <label class="xray-quick-field">
                  <span>Loại phim</span>
                  <select v-model="quickUploadCategory" :disabled="quickUploading">
                    <option v-for="opt in xrayUploadCategories" :key="opt.value" :value="opt.value">
                      {{ opt.label }}
                    </option>
                  </select>
                </label>
                <label v-if="focusedTooth != null" class="xray-quick-checkbox">
                  <input v-model="quickUploadAttachTooth" type="checkbox" :disabled="quickUploading" />
                  <span>Gắn Răng #{{ focusedTooth }}</span>
                </label>
              </div>
              <p v-if="quickUploadError" role="alert" class="xray-quick-error">{{ quickUploadError }}</p>
              <button type="submit" class="xray-quick-submit" :disabled="quickUploading">
                {{ quickUploading ? 'Đang tải phim lên...' : '+ Thêm phim X-quang' }}
              </button>
            </form>
            <div class="xray-empty-actions">
              <button
                v-if="xrayTypeFilter === 'xray' && xrayItems.length > 0"
                type="button"
                @click="xrayTypeFilter = 'all'"
              >
                Xem tất cả ảnh khám ({{ xrayItems.length }})
              </button>
              <button
                v-if="xrayToothScope === 'tooth' && focusedTooth != null"
                type="button"
                @click="xrayToothScope = 'smart'"
              >
                Hiển thị cả phim toàn hàm
              </button>
              <RouterLink v-if="imagesLocation" :to="imagesLocation" class="xray-link-btn">
                Mở trang Ảnh khám →
              </RouterLink>
            </div>
          </div>
          <p class="compare-stage-foot">Dữ liệu ảnh thuộc hồ sơ bệnh nhân được bảo vệ</p>
        </div>
      </section>

      <aside v-if="!unavailable" class="tooth-inspector" :aria-labelledby="inspectorId">
        <div class="inspector-header">
          <h2 :id="inspectorId">Chi tiết răng</h2>
          <label class="inspector-picker">
            <span class="inspector-sr-only">Chọn răng theo mã FDI</span>
            <select v-model.number="focusedTooth">
              <option :value="null">Chọn mã FDI</option>
              <optgroup v-for="arch in visibleArches" :key="arch.teeth[0]" :label="groupLabel(arch)">
                <option v-for="number in arch.teeth" :key="number" :value="number">Răng {{ number }}</option>
              </optgroup>
            </select>
          </label>
        </div>

        <p class="inspector-sr-only" role="status">
          {{ toothInfo ? `Răng ${toothInfo.number}. Đã ghi nhận ${recordedCount} trên 5 mặt.` : '' }}
        </p>

        <div v-if="toothInfo" class="inspector-data">
          <div class="tooth-overview">
            <div class="tooth-identity">
              <p class="tooth-number"><span>FDI</span> <strong>{{ toothInfo.number }}</strong></p>
              <h3>{{ toothInfo.nameVi }}</h3>
            </div>
            <div class="surface-map" aria-hidden="true">
              <span
                v-for="item in detailSurfaces" :key="item.surface"
                :class="[
                  { 'map-selected': item.selected },
                  item.conditionKey ? `map-condition-${item.conditionKey}` : ''
                ]"
                :data-position="item.position"
                :title="`${item.code} - ${item.name}: ${item.label}`"
              >
                {{ item.code }}
              </span>
            </div>
          </div>

          <div class="surface-heading">
            <h4>Tình trạng từng mặt</h4>
            <span>{{ recordedCount }}/5 đã ghi nhận</span>
          </div>
          <dl class="surface-list">
            <div
              v-for="item in detailSurfaces" :key="item.surface"
              :class="[
                { 'surface-selected': item.selected, 'surface-recorded': item.recorded },
                item.conditionKey ? `surface-tone-${item.conditionKey}` : ''
              ]"
            >
              <dt>
                <span class="surface-code">{{ item.code }}</span>
                <span>{{ item.name }}</span>
                <span v-if="item.selected" class="surface-check">
                  <span aria-hidden="true">✓</span>
                  <span class="inspector-sr-only">Đang chọn trên 2D</span>
                </span>
              </dt>
              <dd>
                <span v-if="item.conditionKey" class="surface-status-pill" :class="`pill-tone-${item.conditionKey}`">
                  <span class="condition-dot" :style="{ backgroundColor: item.color }" aria-hidden="true"></span>
                  <span>{{ item.label }}</span>
                </span>
                <span v-else>{{ item.label }}</span>
              </dd>
            </div>
          </dl>
          <p v-if="selectedNumbers.has(toothInfo.number)" class="selection-label"><span aria-hidden="true">✓</span> Đang chọn trên 2D</p>
          <button class="compare-button" type="button" @click="emit('compare', toothInfo.number)">
            Xem răng này trên 2D <span aria-hidden="true">→</span>
          </button>
          <button
            v-if="canCompareXray && !compareXray"
            type="button"
            class="xray-inspector-btn"
            @click="openXrayForFocusedTooth"
          >
            <svg
              class="xray-btn-icon"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              stroke-width="2"
              stroke-linecap="round"
              stroke-linejoin="round"
              aria-hidden="true"
            >
              <rect x="3" y="4" width="18" height="16" rx="2" />
              <line x1="12" y1="4" x2="12" y2="20" />
              <circle cx="7.5" cy="11.5" r="2" />
              <path d="M15.5 9.5h2M15.5 13h2M16.5 8.5v6" />
            </svg>
            <span>So sánh X-quang răng #{{ toothInfo.number }}</span>
          </button>
        </div>
        <p v-else class="inspector-empty">Chạm vào một răng trên mô hình hoặc chọn mã FDI để xem từng mặt.</p>
      </aside>
    </div>
    <p v-if="!unavailable" :id="hintId" class="viewer-hint">Kéo để xoay hoặc dùng phím mũi tên. Dùng nút + và − để thu phóng.</p>
  </section>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, useId, watch } from 'vue';
import type { RouteLocationRaw } from 'vue-router';
import DentalImageCanvas from '@/components/DentalImageCanvas.vue';
import {
  dentalImagesService,
  formatDentalImageCategory,
  imageFileError,
  isXrayCategory,
  type DentalImage,
} from '@/services/dentalImages';
import { FDI_CONDITIONS } from '@/services/fdi';
import {
  ALL_SURFACES, SURFACE_METADATA, dominantToothConditionColor, getPositionForSurface, getToothInfo, isPrimaryTooth, toothConditionColor,
  type SelectedToothSurface, type ToothSurface,
} from '@/types/fdi';
import { createFdiJawScene, FDI_JAW_COLORS, type FdiJawArch, type FdiJawToothState } from './fdiJawScene';

const props = withDefaults(defineProps<{
  arches: FdiJawArch[];
  selection: SelectedToothSurface[];
  conditions: Map<number, Partial<Record<ToothSurface, string>>>;
  selectedTooth: number | null;
  patientId?: number | null;
  canUploadImages?: boolean;
  visitId?: number | null;
  imagesLocation?: RouteLocationRaw | null;
}>(), {
  patientId: null,
  canUploadImages: false,
  visitId: null,
  imagesLocation: null,
});
const emit = defineEmits<{ compare: [tooth: number | null] }>();
const jawOptions = [
  { value: 'all', label: 'Toàn hàm' }, { value: 'upper', label: 'Hàm trên' }, { value: 'lower', label: 'Hàm dưới' },
] as const;
const jaw = ref<(typeof jawOptions)[number]['value']>('all');
const activeJawLabel = computed(() => jawOptions.find(opt => opt.value === jaw.value)?.label ?? 'Toàn hàm');
const focusedTooth = ref<number | null>(null);
const labelPosition = ref<{ x: number; y: number } | null>(null);
const viewport = ref<HTMLElement | null>(null);
const canvas = ref<HTMLCanvasElement | null>(null);
const unavailable = ref(false);
const inspectorId = useId();
const hintId = useId();
let scene: ReturnType<typeof createFdiJawScene> | undefined;

const canCompareXray = computed(() =>
  typeof props.patientId === 'number' && Number.isSafeInteger(props.patientId) && props.patientId > 0
);
const compareXray = ref(false);
const xrayItems = ref<DentalImage[]>([]);
const xrayHasMore = ref(false);
const xrayLoading = ref(false);
const xrayError = ref('');
const xrayLoadedPatientId = ref<number | null>(null);
const xrayTypeFilter = ref<'xray' | 'all'>('xray');
const xrayToothScope = ref<'smart' | 'tooth'>('smart');
const selectedXrayId = ref<number | null>(null);
let xrayGeneration = 0;

const xrayUploadCategories = [
  { value: 'Panorama', label: 'Phim X-quang toàn cảnh' },
  { value: 'Periapical', label: 'Phim X-quang cận chóp' },
  { value: 'Bitewing', label: 'Phim X-quang cắn cánh' },
  { value: 'Cephalometric', label: 'Phim X-quang sọ nghiêng' },
] as const;
const quickUploadFile = ref<File | null>(null);
const quickUploadKey = ref(0);
const quickUploadCategory = ref<(typeof xrayUploadCategories)[number]['value']>('Panorama');
const quickUploadAttachTooth = ref(false);
const quickUploading = ref(false);
const quickUploadError = ref('');
const quickUploadSuccess = ref('');

function formatShortDate(value: string) {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '';
  return new Intl.DateTimeFormat('vi-VN', { day: '2-digit', month: '2-digit', timeZone: 'Asia/Ho_Chi_Minh' }).format(date);
}

const xrayOnlyCount = computed(() => xrayItems.value.filter(img => isXrayCategory(img.category)).length);

const filteredXrayImages = computed(() => {
  const byType = xrayTypeFilter.value === 'xray'
    ? xrayItems.value.filter(img => isXrayCategory(img.category))
    : xrayItems.value;
  const tooth = focusedTooth.value;
  if (tooth == null) return [...byType].sort((a, b) => b.id - a.id);
  if (xrayToothScope.value === 'tooth') {
    return byType.filter(img => img.toothNumber === tooth).sort((a, b) => b.id - a.id);
  }
  const rank = (img: DentalImage) => {
    if (img.toothNumber === tooth) return props.visitId && img.visitId === props.visitId ? 0 : 1;
    if (img.toothNumber === null) return props.visitId && img.visitId === props.visitId ? 2 : 3;
    return 4;
  };
  return [...byType].sort((a, b) => rank(a) - rank(b) || b.id - a.id);
});

const activeXrayImage = computed(() =>
  filteredXrayImages.value.find(img => img.id === selectedXrayId.value) ?? filteredXrayImages.value[0] ?? null
);

const xrayContextNote = computed(() => {
  if (xrayLoading.value && !xrayItems.value.length) return '';
  const active = activeXrayImage.value;
  if (!active) return '';
  const tooth = focusedTooth.value;
  if (tooth == null) return 'Chọn một răng trực tiếp trên mô hình 3D để ưu tiên đối chiếu phim tương ứng.';
  if (active.toothNumber === tooth) return `Đang đối chiếu phim gắn trực tiếp với Răng #${tooth}.`;
  if (active.toothNumber === null) return `Răng #${tooth} chưa có phim gắn riêng — đang hiển thị phim toàn hàm để đối chiếu.`;
  return `Răng #${tooth} chưa có phim riêng hoặc phim toàn hàm — đang hiển thị phim của Răng #${active.toothNumber}.`;
});

const xrayEmptyHeading = computed(() => {
  if (xrayToothScope.value === 'tooth' && focusedTooth.value != null) {
    return `Chưa có phim X-quang cho Răng #${focusedTooth.value}`;
  }
  return 'Yêu cầu thêm phim X-quang';
});

const xrayEmptyMessage = computed(() => {
  if (props.canUploadImages) {
    if (xrayToothScope.value === 'tooth' && focusedTooth.value != null) {
      return `Răng #${focusedTooth.value} chưa có phim X-quang gắn riêng. Vui lòng thêm phim cận chóp/cắn cánh bên dưới để đối chiếu.`;
    }
    if (xrayTypeFilter.value === 'xray' && xrayItems.value.length > 0) {
      return `Bệnh nhân chưa có phim X-quang trong hồ sơ (có ${xrayItems.value.length} ảnh chụp trong miệng). Vui lòng thêm phim X-quang bên dưới hoặc chuyển sang xem tất cả ảnh.`;
    }
    return 'Bệnh nhân chưa có phim X-quang trong hồ sơ. Vui lòng thêm phim X-quang ngay bên dưới để đối chiếu với mô hình 3D.';
  }
  if (xrayTypeFilter.value === 'xray' && xrayItems.value.length > 0) {
    return `Hồ sơ hiện chưa có phim X-quang để đối chiếu (có ${xrayItems.value.length} ảnh chụp trong miệng). Vui lòng yêu cầu nha sĩ bổ sung phim X-quang hoặc xem ảnh trong miệng.`;
  }
  if (xrayToothScope.value === 'tooth' && focusedTooth.value != null) {
    return `Chưa có phim X-quang gắn riêng Răng #${focusedTooth.value}. Vui lòng yêu cầu nha sĩ hoặc phụ tá bổ sung phim.`;
  }
  return 'Hồ sơ hiện chưa có phim X-quang để đối chiếu. Vui lòng yêu cầu nha sĩ hoặc phụ tá chụp và thêm phim X-quang vào hồ sơ.';
});

function selectQuickUploadFile(event: Event) {
  quickUploadFile.value = (event.target as HTMLInputElement).files?.[0] ?? null;
  quickUploadError.value = imageFileError(quickUploadFile.value);
  if (quickUploadError.value) quickUploadSuccess.value = '';
}

function quickUploadProblem(e: unknown) {
  const p = e as { response?: { status?: number; data?: { message?: string; errors?: Record<string, string[] | string> } } };
  if (p.response?.data?.message) return p.response.data.message;
  const errs = p.response?.data?.errors;
  if (errs && typeof errs === 'object') {
    const first = Object.values(errs).flat()[0];
    if (typeof first === 'string' && first.trim()) return first;
  }
  if (p.response?.status === 413) return 'Tệp phim vượt quá giới hạn dung lượng cho phép (tối đa 10MB).';
  if (p.response?.status === 429) return 'Bạn thao tác tải ảnh quá nhanh. Vui lòng chờ ít giây rồi thử lại.';
  return 'Không tải lên được phim X-quang. Vui lòng thử lại hoặc mở trang Ảnh khám.';
}

async function uploadQuickXray() {
  if (!props.canUploadImages || !canCompareXray.value || quickUploading.value) return;
  quickUploadError.value = imageFileError(quickUploadFile.value);
  if (quickUploadError.value) return;
  const patientId = props.patientId!;
  const current = xrayGeneration;
  quickUploading.value = true;
  quickUploadSuccess.value = '';
  try {
    let targetVisitId: number | null = null;
    if (props.visitId && props.visitId > 0) {
      try {
        const targets = await dentalImagesService.targets(patientId);
        if (current !== xrayGeneration) return;
        if (Array.isArray(targets) && targets.some(t => t.visitId === props.visitId)) {
          targetVisitId = props.visitId;
        }
      } catch {
        targetVisitId = null;
      }
    }
    const toothNumber = quickUploadAttachTooth.value && focusedTooth.value != null ? focusedTooth.value : null;
    const saved = await dentalImagesService.upload(
      { patientId, visitId: targetVisitId, toothNumber, category: quickUploadCategory.value },
      quickUploadFile.value!
    );
    if (current !== xrayGeneration) return;
    quickUploadFile.value = null;
    quickUploadKey.value++;
    quickUploadSuccess.value = `Đã thêm phim X-quang #${saved.id}: ${saved.originalFileName}.`;
    xrayTypeFilter.value = 'xray';
    await loadXrayImages(false);
    if (current !== xrayGeneration) return;
    selectedXrayId.value = saved.id;
  } catch (e) {
    if (current === xrayGeneration) quickUploadError.value = quickUploadProblem(e);
  } finally {
    if (current === xrayGeneration) quickUploading.value = false;
  }
}

function pickPreferredXrayId() {
  const list = filteredXrayImages.value;
  if (!list.length) { selectedXrayId.value = null; return; }
  const tooth = focusedTooth.value;
  if (tooth != null) {
    const exactMatch = list.find(img => img.toothNumber === tooth);
    if (exactMatch) { selectedXrayId.value = exactMatch.id; return; }
    const fullJaw = list.find(img => img.toothNumber === null);
    if (fullJaw) { selectedXrayId.value = fullJaw.id; return; }
  }
  selectedXrayId.value = list[0]!.id;
}

function resetXrayState() {
  xrayGeneration++;
  xrayItems.value = [];
  xrayHasMore.value = false;
  xrayLoading.value = false;
  xrayError.value = '';
  xrayLoadedPatientId.value = null;
  selectedXrayId.value = null;
  quickUploadFile.value = null;
  quickUploadKey.value++;
  quickUploading.value = false;
  quickUploadError.value = '';
  quickUploadSuccess.value = '';
}

async function loadXrayImages(more = false) {
  if (!canCompareXray.value) { resetXrayState(); return; }
  const patientId = props.patientId!;
  if (xrayLoading.value && more) return;
  const current = ++xrayGeneration;
  xrayLoading.value = true;
  xrayError.value = '';
  try {
    const beforeId = more ? (xrayItems.value.at(-1)?.id ?? 0) : 0;
    const page = await dentalImagesService.list(patientId, beforeId, null);
    if (current !== xrayGeneration) return;
    if (!Array.isArray(page?.items) || typeof page.hasMore !== 'boolean' || page.items.some(i => i.patientId !== patientId)) {
      throw new Error('Unexpected image scope');
    }
    xrayItems.value = more
      ? [...xrayItems.value, ...page.items.filter(item => !xrayItems.value.some(old => old.id === item.id))]
      : page.items;
    xrayHasMore.value = page.hasMore;
    xrayLoadedPatientId.value = patientId;
    if (!more || !selectedXrayId.value || !filteredXrayImages.value.some(i => i.id === selectedXrayId.value)) {
      pickPreferredXrayId();
    }
  } catch {
    if (current === xrayGeneration) {
      xrayError.value = 'Không tải được danh sách phim X-quang của bệnh nhân.';
    }
  } finally {
    if (current === xrayGeneration) xrayLoading.value = false;
  }
}

function toggleXrayCompare() {
  if (!canCompareXray.value) return;
  compareXray.value = !compareXray.value;
  if (compareXray.value && xrayLoadedPatientId.value !== props.patientId) {
    void loadXrayImages(false);
  } else if (compareXray.value) {
    pickPreferredXrayId();
  }
}

function openXrayForFocusedTooth() {
  if (!canCompareXray.value) return;
  compareXray.value = true;
  xrayToothScope.value = 'smart';
  if (xrayLoadedPatientId.value !== props.patientId) {
    void loadXrayImages(false);
  } else {
    pickPreferredXrayId();
  }
}

function closeXrayCompare() {
  compareXray.value = false;
}

const visibleArches = computed(() => props.arches.filter(arch => jaw.value === 'all' || jaw.value === arch.jaw));
const visibleNumbers = computed(() => new Set(visibleArches.value.flatMap(arch => [...arch.teeth])));
const selectedNumbers = computed(() => new Set(props.selection.map(item => item.toothNumber)));
const toothInfo = computed(() => focusedTooth.value === null ? null : getToothInfo(focusedTooth.value));

function groupLabel(arch: FdiJawArch) {
  return (arch.jaw === 'upper' ? 'Hàm trên' : 'Hàm dưới') + (isPrimaryTooth(arch.teeth[0]) ? ' · Răng sữa' : ' · Răng vĩnh viễn');
}

function focusFromSelection() {
  const preferred = props.selectedTooth ?? props.selection.at(-1)?.toothNumber;
  if (preferred != null && visibleNumbers.value.has(preferred)) {
    focusedTooth.value = preferred;
    return;
  }
  focusedTooth.value = props.selection.find(item => visibleNumbers.value.has(item.toothNumber))?.toothNumber ?? null;
}

const states = computed(() => {
  const result = new Map<number, FdiJawToothState>();
  for (const number of visibleNumbers.value) {
    const conditions = props.conditions.get(number);
    const marks: FdiJawToothState['marks'] = {};
    for (const surface of ALL_SURFACES) marks[surface] = toothConditionColor(conditions?.[surface]);
    result.set(number, {
      selected: selectedNumbers.value.has(number),
      missing: ALL_SURFACES.every(surface => marks[surface] === 'missing'),
      marks,
    });
  }
  return result;
});

const detailSurfaces = computed(() => {
  if (focusedTooth.value === null) return [];
  const number = focusedTooth.value;
  const conditions = props.conditions.get(number);
  return ALL_SURFACES.map(surface => {
    const code = conditions?.[surface];
    const color = toothConditionColor(code);
    return {
      surface, code: SURFACE_METADATA[surface].code, name: SURFACE_METADATA[surface].nameVi,
      position: getPositionForSurface(number, surface),
      recorded: Boolean(code),
      label: code ? FDI_CONDITIONS[code as keyof typeof FDI_CONDITIONS] ?? code : 'Chưa ghi nhận',
      conditionKey: color,
      hasProblem: Boolean(color && color !== 'healthy'),
      color: color ? FDI_JAW_COLORS[color] : undefined,
      selected: props.selection.some(item => item.toothNumber === number && (!item.surface || item.surface === surface)),
    };
  });
});

const recordedCount = computed(() => detailSurfaces.value.filter(item => item.recorded).length);

const problemTeeth = computed(() => {
  const result: Array<{ toothNumber: number; label: string; hex: string }> = [];
  for (const arch of visibleArches.value) {
    for (const number of arch.teeth) {
      const toothState = states.value.get(number);
      if (!toothState) continue;
      const dominant = toothState.missing ? 'missing' : dominantToothConditionColor(toothState.marks);
      if (!dominant || dominant === 'healthy') continue;
      const conditions = props.conditions.get(number);
      const matchingSurface = ALL_SURFACES.find(surface => toothConditionColor(conditions?.[surface]) === dominant);
      const code = matchingSurface ? conditions?.[matchingSurface] : undefined;
      result.push({
        toothNumber: number,
        label: code ? FDI_CONDITIONS[code as keyof typeof FDI_CONDITIONS] ?? code : 'Có ghi nhận',
        hex: FDI_JAW_COLORS[dominant],
      });
    }
  }
  return result;
});

function updateArches() {
  if (focusedTooth.value == null || !visibleNumbers.value.has(focusedTooth.value)) focusFromSelection();
  scene?.setArches(visibleArches.value);
  scene?.setAppearance(states.value, focusedTooth.value);
}

watch(visibleArches, updateArches);
watch([states, focusedTooth], () => scene?.setAppearance(states.value, focusedTooth.value));
watch(() => props.selection, focusFromSelection, { deep: true });
watch([focusedTooth, xrayToothScope], () => {
  if (!quickUploading.value && !quickUploadFile.value) {
    const toothSelected = focusedTooth.value != null;
    if (xrayToothScope.value === 'tooth' && toothSelected) {
      quickUploadAttachTooth.value = true;
      quickUploadCategory.value = 'Periapical';
    } else if (!toothSelected) {
      quickUploadAttachTooth.value = false;
      quickUploadCategory.value = 'Panorama';
    }
  }
  if (compareXray.value) pickPreferredXrayId();
});
watch([xrayTypeFilter, xrayToothScope], () => {
  if (compareXray.value && (!selectedXrayId.value || !filteredXrayImages.value.some(i => i.id === selectedXrayId.value))) {
    pickPreferredXrayId();
  }
});
watch(() => props.patientId, nextPatientId => {
  resetXrayState();
  if (!nextPatientId) {
    compareXray.value = false;
    return;
  }
  if (compareXray.value) {
    void loadXrayImages(false);
  }
});

function handleKeys(event: KeyboardEvent) {
  if (!scene) return;
  const turn = Math.PI / 12;
  switch (event.key) {
    case 'ArrowLeft': scene.rotate(-turn, 0); break;
    case 'ArrowRight': scene.rotate(turn, 0); break;
    case 'ArrowUp': scene.rotate(0, -turn); break;
    case 'ArrowDown': scene.rotate(0, turn); break;
    case '+': case '=': scene.zoom(1 / 1.18); break;
    case '-': scene.zoom(1.18); break;
    case 'Home': scene.resetView(); break;
    default: return;
  }
  event.preventDefault();
}

function handleContextLoss() {
  const currentScene = scene;
  scene = undefined;
  unavailable.value = true;
  currentScene?.dispose();
}

onMounted(() => {
  if (!canvas.value || !viewport.value) return;
  try {
    scene = createFdiJawScene(canvas.value, viewport.value,
      number => { focusedTooth.value = number; },
      point => { labelPosition.value = point; });
    updateArches();
  } catch {
    handleContextLoss();
  }
});
onBeforeUnmount(() => {
  resetXrayState();
  scene?.dispose();
});
</script>

<style scoped>
.jaw-viewer {
  --compare-stage-height: clamp(22rem, 48vh, 31rem);
  min-width: 0; display: grid; gap: .65rem; color: #18354c; container-type: inline-size;
}
.viewer-bar, .jaw-tabs, .camera-controls, .viewer-actions-right { display: flex; align-items: center; flex-wrap: wrap; gap: .3rem; min-width: 0; }
.viewer-bar { justify-content: space-between; gap: .55rem; }
.viewer-actions-right { gap: .45rem; }
.xray-toggle-btn {
  display: inline-flex; align-items: center; gap: .4rem;
  border-color: #0284c7; background: #f0f9ff; color: #075985;
  padding: .35rem .8rem; font-weight: 800;
}
.xray-btn-icon {
  width: 1rem;
  height: 1rem;
  flex-shrink: 0;
}
.xray-toggle-btn[aria-pressed="true"] {
  border-color: #0369a1; background: #0369a1; color: #fff;
  box-shadow: 0 2px 8px rgba(3, 105, 161, 0.25);
}
.problem-teeth-bar {
  display: flex; flex-wrap: wrap; align-items: center; gap: .45rem .65rem;
  padding: .5rem .65rem; border: 1px solid #dbe7f2; border-radius: 9px; background: #f8fbfe;
}
.problem-teeth-title { font-size: .78rem; font-weight: 800; color: #173650; white-space: nowrap; }
.problem-teeth-chips { display: flex; flex-wrap: wrap; gap: .35rem; min-width: 0; }
.problem-chip {
  display: inline-flex; align-items: center; gap: .32rem; min-height: 30px; padding: .2rem .55rem;
  border: 1px solid #c5d7e7; border-radius: 999px; background: #fff; color: #173650;
  font-size: .76rem; font-weight: 650; line-height: 1.2;
}
.problem-chip.is-focused { border-color: #1857a1; background: #e6f1ff; box-shadow: 0 0 0 2px rgba(24, 87, 161, 0.16); }
.problem-chip-dot { width: .58rem; height: .58rem; border-radius: 50%; flex-shrink: 0; border: 1px solid rgba(15, 23, 42, 0.2); }
.problem-chip-label { color: #38556e; font-weight: 600; }
.jaw-tabs { background: #eaf2f8; border-radius: 8px; padding: .2rem; }
button, select {
  font: inherit; border: 1px solid #bed2e3; border-radius: 6px; min-height: 40px; background: #fff; color: #173650;
}
button { padding: .35rem .65rem; cursor: pointer; font-size: .8rem; font-weight: 700; }
.jaw-tabs button { background: transparent; border-color: transparent; }
.jaw-tabs button[aria-pressed="true"] { background: #1857a1; color: #fff; }
.camera-controls button { min-width: 40px; }
button:hover:not([aria-pressed="true"]) { background: #e8f3fb; }
button:focus-visible, select:focus-visible, canvas:focus-visible { outline: 2px solid #2877bf; outline-offset: 2px; }
.viewer-content { display: grid; grid-template-columns: minmax(0, 1fr) minmax(16rem, 29%); gap: .65rem; }
.stage-column { min-width: 0; }
.viewer-content.is-comparing-xray {
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: .8rem;
  align-items: stretch;
}
.compare-card {
  min-width: 0;
  display: grid;
  grid-template-rows: 2.85rem var(--compare-stage-height) minmax(2.25rem, auto);
  gap: .55rem;
  padding: .65rem;
  border: 1px solid #bfdbfe;
  border-radius: 14px;
  background: #ffffff;
  box-shadow: 0 2px 10px rgba(15, 45, 89, 0.05);
}
.compare-card--3d .viewer-stage {
  height: var(--compare-stage-height);
  min-height: var(--compare-stage-height);
  width: 100%;
}
.xray-placeholder-shell {
  min-width: 0;
  display: grid;
  grid-template-rows: 2.85rem var(--compare-stage-height) minmax(2.25rem, auto);
  gap: .55rem;
}
.compare-stage-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: .5rem;
  height: 2.85rem;
  min-height: 2.85rem;
  padding: 0 .15rem;
  min-width: 0;
}
.compare-stage-title {
  display: flex;
  align-items: center;
  gap: .45rem;
  min-width: 0;
  flex: 1;
}
.compare-stage-title strong {
  font-size: .84rem;
  font-weight: 800;
  color: #0f2d59;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.compare-stage-badge {
  flex-shrink: 0;
  font-size: .74rem;
  font-weight: 800;
  padding: .18rem .6rem;
  border-radius: 999px;
  background: #dbeafe;
  color: #1d4ed8;
}
.compare-stage-tools {
  display: flex;
  align-items: center;
  gap: .25rem;
  flex-shrink: 0;
}
.compare-stage-tools button {
  height: 30px;
  min-height: 30px;
  padding: 0 .55rem;
  font-size: .76rem;
  font-weight: 700;
  border-radius: 7px;
  border: 1px solid #cbd5e1;
}
.compare-stage-foot {
  margin: 0;
  display: flex;
  align-items: center;
  min-height: 2.25rem;
  font-size: .76rem;
  color: #475569;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.viewer-content.is-comparing-xray .tooth-inspector {
  grid-column: 1 / -1;
}
.xray-compare-toolbar {
  min-width: 0;
  display: grid;
  gap: .5rem;
  padding: .7rem .85rem;
  border: 1px solid #bfdbfe;
  border-radius: 12px;
  background: #f8fbff;
}
.xray-toolbar-top, .xray-pane-title-group, .xray-filter-bar, .xray-filter-group {
  display: flex; flex-wrap: wrap; align-items: center; gap: .4rem;
}
.xray-toolbar-top { justify-content: space-between; gap: .55rem; }
.xray-pane-title-group h2 {
  display: inline-flex; align-items: center; gap: .4rem;
  margin: 0; font-size: .96rem; font-weight: 800; color: #0f2d59;
}
.xray-focus-badge {
  padding: .15rem .55rem; border-radius: 999px;
  background: #dbeafe; color: #1d4ed8; font-size: .74rem; font-weight: 800;
}
.xray-mini-btn { min-height: 32px; padding: .2rem .6rem; font-size: .76rem; }
.xray-close-btn { border-color: #cbd5e1; color: #334155; }
.xray-filter-bar { gap: .45rem; }
.xray-filter-group { background: #eaf2f8; padding: .18rem; border-radius: 8px; gap: .2rem; }
.xray-filter-btn {
  min-height: 30px; padding: .2rem .55rem; border-color: transparent; background: transparent;
  font-size: .75rem; font-weight: 700; color: #334155;
}
.xray-filter-btn[aria-pressed="true"] { background: #1857a1; color: #fff; }
.xray-context-note {
  margin: 0; padding: .42rem .65rem; border-radius: 8px;
  border-left: 3px solid #0284c7; background: #e0f2fe; color: #0c4a6e;
  font-size: .78rem; font-weight: 600;
}
.xray-film-strip {
  display: flex; flex-wrap: wrap; align-items: center; gap: .35rem;
}
.xray-film-chip {
  display: inline-flex; align-items: center; gap: .25rem;
  min-height: 32px; padding: .2rem .55rem; border-radius: 999px;
  font-size: .74rem; font-weight: 700; border: 1px solid #cbd5e1; background: #fff; color: #1e293b;
}
.xray-film-chip.is-tooth-match:not([aria-pressed="true"]) {
  border-color: #38bdf8; background: #f0f9ff;
}
.xray-film-chip[aria-pressed="true"] {
  border-color: #0f2d59; background: #0f2d59; color: #fff;
}
.xray-visit-tag {
  font-style: normal; padding: .05rem .35rem; border-radius: 999px;
  background: rgba(14, 165, 233, 0.18); color: inherit; font-size: .68rem; font-weight: 800;
}
.xray-load-more-btn { min-height: 32px; padding: .2rem .55rem; font-size: .74rem; border-style: dashed; }
.xray-placeholder-viewport {
  height: var(--compare-stage-height);
  min-height: var(--compare-stage-height);
  display: flex; flex-direction: column; align-items: center; justify-content: center;
  gap: .55rem; padding: .9rem 1rem; text-align: center;
  overflow-y: auto;
  border-radius: 12px; border: 1px solid #334155;
  background: #0f172a; color: #e2e8f0; font-size: .84rem;
}
.xray-placeholder-viewport.is-empty { justify-content: flex-start; padding-top: 1.15rem; }
.xray-placeholder-viewport p { margin: 0; max-width: 42ch; }
.xray-empty-icon { width: 2.2rem; height: 2.2rem; color: #7dd3fc; flex-shrink: 0; }
.xray-empty-heading { font-size: .98rem; font-weight: 800; color: #f8fafc; }
.xray-empty-desc { color: #cbd5e1; font-size: .8rem; line-height: 1.45; }
.xray-quick-upload {
  width: 100%; max-width: 24rem;
  display: grid; gap: .45rem;
  padding: .65rem .75rem;
  border-radius: 10px;
  border: 1px solid #334155;
  background: rgba(30, 41, 59, 0.85);
  text-align: start;
}
.xray-quick-row { display: grid; gap: .45rem; }
.xray-quick-row--split { grid-template-columns: minmax(0, 1fr) auto; align-items: end; }
.xray-quick-field { display: grid; gap: .2rem; min-width: 0; font-size: .74rem; font-weight: 700; color: #cbd5e1; }
.xray-quick-field input, .xray-quick-field select {
  width: 100%; min-width: 0; font: inherit; font-size: .78rem;
  min-height: 32px; padding: .2rem .45rem;
  border-radius: 6px; border: 1px solid #475569; background: #0f172a; color: #f8fafc;
}
.xray-quick-checkbox {
  display: inline-flex; align-items: center; gap: .35rem;
  min-height: 32px; font-size: .76rem; font-weight: 700; color: #e2e8f0; white-space: nowrap;
}
.xray-quick-error {
  margin: 0; padding: .35rem .55rem; border-radius: 6px;
  background: rgba(185, 28, 28, 0.25); border: 1px solid #f87171; color: #fecaca;
  font-size: .76rem; font-weight: 600;
}
.xray-quick-submit {
  min-height: 36px; border-color: #0284c7; background: #0284c7; color: #fff; font-weight: 800;
}
.xray-quick-submit:hover:not(:disabled) { background: #0369a1; }
.xray-quick-submit:disabled { opacity: .6; cursor: not-allowed; }
.xray-upload-success {
  display: flex; align-items: center; justify-content: space-between; gap: .5rem;
  padding: .42rem .65rem; border-radius: 8px;
  border: 1px solid #6ee7b7; background: #ecfdf5; color: #065f46;
  font-size: .78rem; font-weight: 700;
}
.xray-upload-success-close {
  min-height: 24px; padding: 0 .35rem; border: none; background: transparent; color: inherit;
}
.xray-placeholder-viewport.is-error { border-color: #ef4444; color: #fecaca; }
.xray-inline-error {
  border: 1px solid #fca5a5; background: #fef2f2; color: #b91c1c;
  padding: .5rem .75rem; border-radius: 8px; margin: 0; font-size: .8rem; font-weight: 600;
}
.xray-empty-actions { display: flex; flex-wrap: wrap; align-items: center; justify-content: center; gap: .5rem; }
.xray-link-btn {
  display: inline-flex; align-items: center; min-height: 36px; padding: .3rem .75rem;
  border-radius: 7px; border: 1px solid #0284c7; background: #0284c7; color: #fff;
  font-size: .8rem; font-weight: 700; text-decoration: none;
}
.xray-link-btn:hover { background: #0369a1; }
.xray-inspector-btn {
  display: flex; align-items: center; justify-content: center; gap: .35rem;
  border-color: #0284c7; background: #f0f9ff; color: #075985;
}
.xray-inspector-btn:hover { background: #e0f2fe; }
.viewer-stage {
  position: relative; min-width: 0; min-height: clamp(18rem, 44vw, 28rem); overflow: hidden;
  border-radius: 12px; background: radial-gradient(ellipse at 50% 48%, #294964, #102436 78%);
}
canvas { display: block; width: 100%; height: 100%; position: absolute; inset: 0; touch-action: none; cursor: grab; }
canvas:active { cursor: grabbing; }
canvas:focus-visible { outline-color: #a8d9ff; outline-offset: -3px; }
.model-note { position: absolute; bottom: .6rem; left: .7rem; font-size: .7rem; color: #e1edf7; pointer-events: none; }
.tooth-pin {
  position: absolute; z-index: 1; transform: translate(-50%, -150%); pointer-events: none; white-space: nowrap;
  padding: .17rem .4rem; border-radius: 5px; background: #e2f3ff; color: #113654; font-size: .72rem; font-weight: 800;
}
.tooth-inspector {
  display: grid;
  align-content: start;
  gap: .65rem;
  min-width: 0;
  padding: .8rem;
  border: 1px solid #dce6ee;
  border-radius: 12px;
  background: #fff;
}
.inspector-header, .surface-heading {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: .35rem .6rem;
}
.inspector-header h2, .tooth-identity h3, .surface-heading h4 { margin: 0; color: #173650; }
.inspector-header h2 { font-size: 1rem; }
.inspector-picker { flex: 0 1 8rem; min-width: 0; }
.inspector-picker select { width: 100%; padding: .3rem .5rem; font-size: .85rem; }
.inspector-sr-only {
  position: absolute;
  inline-size: 1px;
  block-size: 1px;
  overflow: hidden;
  clip-path: inset(50%);
  white-space: nowrap;
}
.inspector-data { display: grid; gap: .6rem; min-width: 0; }
.tooth-overview {
  display: grid;
  grid-template-columns: minmax(0, 1fr) auto;
  align-items: center;
  gap: .65rem;
  padding: .6rem;
  border: 1px solid #dceaf5;
  border-radius: 8px;
  background: #eef6fc;
}
.tooth-identity h3 { margin-top: .2rem; font-size: .87rem; line-height: 1.35; overflow-wrap: anywhere; }
.tooth-number { display: flex; align-items: baseline; gap: .35rem; margin: 0; color: #17568a; }
.tooth-number span { font-size: .7rem; font-weight: 750; }
.tooth-number strong { font-size: 1.62rem; line-height: 1; font-variant-numeric: tabular-nums; }
.surface-map {
  display: grid;
  grid-template: repeat(3, 1.75rem) / repeat(3, 1.75rem);
  gap: .22rem;
}
.surface-map > span {
  position: relative;
  display: grid;
  place-items: center;
  border: 1.5px solid #b9cfe1;
  border-radius: 6px;
  background: #fff;
  color: #274761;
  font-size: .8rem;
  font-weight: 800;
  transition: transform .12s ease, box-shadow .12s ease;
}
.surface-map > [data-position="top"] { grid-area: 1 / 2; }
.surface-map > [data-position="left"] { grid-area: 2 / 1; }
.surface-map > [data-position="center"] { grid-area: 2 / 2; }
.surface-map > [data-position="right"] { grid-area: 2 / 3; }
.surface-map > [data-position="bottom"] { grid-area: 3 / 2; }
.surface-map > .map-condition-healthy { border-color: #22c55e; background: #dcfce7; color: #14532d; }
.surface-map > .map-condition-caries { border-color: #b91c1c; background: #ef4444; color: #fff; }
.surface-map > .map-condition-restored { border-color: #0f766e; background: #0d9488; color: #fff; }
.surface-map > .map-condition-treatment { border-color: #b45309; background: #f59e0b; color: #451a03; }
.surface-map > .map-condition-prosthetic { border-color: #6d28d9; background: #8b5cf6; color: #fff; }
.surface-map > .map-condition-missing { border-color: #334155; background: #64748b; color: #fff; }
.surface-map > .map-selected { border-color: #102e56; background: #1857b6; color: #fff; }
.surface-map > .map-selected[class*="map-condition-"] {
  box-shadow: 0 0 0 1.5px #fff, 0 0 0 3.5px #1857b6;
}
.surface-map > .map-selected.map-condition-caries { border-color: #b91c1c; background: #ef4444; color: #fff; }
.surface-map > .map-selected.map-condition-restored { border-color: #0f766e; background: #0d9488; color: #fff; }
.surface-map > .map-selected.map-condition-treatment { border-color: #b45309; background: #f59e0b; color: #451a03; }
.surface-map > .map-selected.map-condition-prosthetic { border-color: #6d28d9; background: #8b5cf6; color: #fff; }
.surface-map > .map-selected.map-condition-missing { border-color: #334155; background: #64748b; color: #fff; }
.surface-map > .map-selected.map-condition-healthy { border-color: #22c55e; background: #dcfce7; color: #14532d; }
.surface-heading h4 { font-size: .85rem; }
.surface-heading > span, .selection-label { color: #42627a; font-size: .75rem; }
.surface-list { display: grid; gap: .3rem; margin: 0; font-size: .8rem; }
.surface-list > div {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
  align-items: center;
  gap: .35rem;
  min-height: 2.15rem;
  padding: .28rem .45rem;
  border-radius: 6px;
  border-left: 3.5px solid transparent;
  background: #f5f8fb;
}
.surface-list dt, .surface-list dd { display: flex; align-items: center; gap: .3rem; margin: 0; overflow-wrap: anywhere; }
.surface-list dd { color: #4a657a; justify-content: flex-end; }
.surface-list > .surface-recorded dd { color: #173650; font-weight: 700; }
.surface-list > .surface-selected { background: #e6f1ff; }
.surface-list > .surface-tone-caries { border-left-color: #ef4444; background: #fff5f5; }
.surface-list > .surface-tone-restored { border-left-color: #0d9488; background: #f0fdfa; }
.surface-list > .surface-tone-treatment { border-left-color: #f59e0b; background: #fffbeb; }
.surface-list > .surface-tone-prosthetic { border-left-color: #8b5cf6; background: #f5f3ff; }
.surface-list > .surface-tone-missing { border-left-color: #64748b; background: #f1f5f9; }
.surface-list > .surface-tone-healthy { border-left-color: #22c55e; background: #f0fdf4; }
.surface-status-pill {
  display: inline-flex; align-items: center; gap: .3rem; padding: .15rem .45rem;
  border-radius: 999px; font-size: .74rem; font-weight: 750; line-height: 1.2;
}
.pill-tone-caries { background: #fee2e2; color: #b91c1c; }
.pill-tone-restored { background: #ccfbf1; color: #0f766e; }
.pill-tone-treatment { background: #fef3c7; color: #92400e; }
.pill-tone-prosthetic { background: #ede9fe; color: #6d28d9; }
.pill-tone-missing { background: #e2e8f0; color: #334155; }
.pill-tone-healthy { background: #dcfce7; color: #166534; }
.surface-code { flex-shrink: 0; min-width: .85rem; font-weight: 800; color: #17568a; }
.surface-check { margin-inline-start: auto; flex-shrink: 0; color: #1857a1; font-weight: 800; }
.condition-dot { width: .62rem; height: .62rem; flex-shrink: 0; border: 1px solid rgba(15, 23, 42, 0.25); border-radius: 50%; }
.selection-label { margin: 0; }
.compare-button {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: .45rem;
  padding-inline: .65rem;
  border-color: #1857a1;
  background: #1857a1;
  color: #fff;
  text-align: start;
}
.compare-button:hover:not([aria-pressed="true"]) { background: #10477f; }
.inspector-empty, .viewer-hint { margin: 0; color: #4a657a; font-size: .8rem; line-height: 1.45; }
.inspector-empty { padding: .7rem; border: 1px dashed #b9cfe1; border-radius: 8px; background: #f5f9fc; }
.viewer-unavailable { grid-column: 1 / -1; padding: 1.2rem; background: #f5f9fc; border: 1px solid #dce8f1; border-radius: 10px; }
.viewer-unavailable p { font-size: .85rem; }
@container (max-width: 52rem) {
  .jaw-viewer { --compare-stage-height: clamp(18rem, 44vh, 24rem); }
  .viewer-content.is-comparing-xray { grid-template-columns: minmax(0, 1fr); }
}
@container (max-width: 43rem) {
  .viewer-content { grid-template-columns: minmax(0, 1fr); }
}
@media (max-width: 470px) {
  button, select { min-height: 44px; }
  .viewer-stage { min-height: 17rem; }
}
</style>
