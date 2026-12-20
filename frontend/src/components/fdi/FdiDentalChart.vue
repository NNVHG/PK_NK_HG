<template>
  <div class="fdi-chart-container" :class="{ 'is-readonly': readonly }">
    <!-- Thanh điều khiển phía trên -->
    <header class="chart-header">
      <div class="header-left">
        <h3 class="chart-title">Sơ đồ răng FDI</h3>
        <!-- Nha sĩ chọn loại bộ răng (DL-018) -->
        <div class="dentition-selector" role="radiogroup" aria-label="Chọn loại bộ răng">
          <button
            v-for="opt in visibleDentitionOptions"
            :key="opt.value"
            type="button"
            class="dentition-btn"
            :class="{ active: currentDentition === opt.value }"
            :disabled="readonly"
            role="radio"
            :aria-checked="currentDentition === opt.value"
            @click="setDentition(opt.value)"
          >
            {{ opt.label }}
          </button>
        </div>
      </div>

      <div class="header-right">
        <button
          type="button" class="view-mode-btn" :aria-pressed="showThreeD"
          @click="showThreeD = !showThreeD"
        >{{ showThreeD ? 'Về sơ đồ 2D' : 'Xem 3D' }}</button>

        <!-- Bộ công cụ thu phóng -->
        <div v-if="!showThreeD" class="zoom-controls" role="group" aria-label="Thu phóng sơ đồ">
          <button
            type="button"
            class="zoom-btn"
            title="Thu nhỏ"
            aria-label="Thu nhỏ sơ đồ"
            :disabled="zoomLevel <= 0.75"
            @click="zoomOut"
          >
            −
          </button>
          <span class="zoom-text">{{ Math.round(zoomLevel * 100) }}%</span>
          <button
            type="button"
            class="zoom-btn"
            title="Phóng to"
            aria-label="Phóng to sơ đồ"
            :disabled="zoomLevel >= 1.35"
            @click="zoomIn"
          >
            +
          </button>
          <button
            type="button"
            class="zoom-btn reset-btn"
            title="Khôi phục kích thước"
            aria-label="Khôi phục kích thước 100%"
            @click="resetZoom"
          >
            Mặc định
          </button>
        </div>

        <button
          v-if="!readonly && selectedCount > 0"
          type="button"
          class="clear-btn"
          aria-label="Bỏ chọn tất cả"
          @click="clearAllSelections"
        >
          Bỏ chọn ({{ selectedCount }})
        </button>
      </div>
    </header>

    <FdiJawViewer
      v-if="showThreeD" :arches="viewerArches" :selection="modelValue" :conditions="latestBySurface"
      :selected-tooth="selectedTooth" :patient-id="patientId" :visit-id="visitId" :images-location="imagesLocation" :hide-xray-when-empty="hideXrayWhenEmpty"
      @compare="compareIn2d"
    />

    <!-- Khu vực cuộn hiển thị sơ đồ răng -->
    <div v-show="!showThreeD" class="chart-viewport" ref="viewportRef">
      <div
        class="chart-canvas"
        :style="{ transform: `scale(${zoomLevel})`, transformOrigin: 'top center' }"
      >
        <!-- Hàng chỉ hướng giải phẫu -->
        <div class="orientation-bar" aria-hidden="true">
          <span class="side-label side-right">◀ BÊN PHẢI BỆNH NHÂN (PHẢI)</span>
          <span class="midline-label">ĐƯỜNG GIỮA</span>
          <span class="side-label side-left">BÊN TRÁI BỆNH NHÂN (TRÁI) ▶</span>
        </div>

        <!-- HÀM TRÊN (Maxilla) -->
        <section class="arch-section upper-arch" aria-label="Hàm trên">
          <div class="arch-tag">HÀM TRÊN (MAXILLA)</div>

          <!-- Răng sữa hàm trên -->
          <div
            v-if="currentDentition === 'child' || currentDentition === 'mixed'"
            class="arch-row primary-row"
            aria-label="Cung răng sữa hàm trên"
          >
            <div class="quadrant quad-5">
              <FdiTooth
                v-for="num in childUpperRight"
                :key="num"
                :tooth-number="num"
                :selected-surfaces="getSurfacesForTooth(num)"
                :is-whole-tooth-selected="isWholeToothSelected(num)"
                :condition-by-surface="conditionsForTooth(num)"
                :assigned-service-count="serviceCountForTooth(num)"
                :assigned-service-tooltip="serviceTooltipForTooth(num)"
                :missing-tooth="isMissingTooth(num)"
                :readonly="readonly"
                @surface-click="(s) => onSurfaceClick(num, s)"
                @tooth-click="() => onToothClick(num)"
              />
            </div>
            <div class="midline-divider" aria-hidden="true"></div>
            <div class="quadrant quad-6">
              <FdiTooth
                v-for="num in childUpperLeft"
                :key="num"
                :tooth-number="num"
                :selected-surfaces="getSurfacesForTooth(num)"
                :is-whole-tooth-selected="isWholeToothSelected(num)"
                :condition-by-surface="conditionsForTooth(num)"
                :assigned-service-count="serviceCountForTooth(num)"
                :assigned-service-tooltip="serviceTooltipForTooth(num)"
                :missing-tooth="isMissingTooth(num)"
                :readonly="readonly"
                @surface-click="(s) => onSurfaceClick(num, s)"
                @tooth-click="() => onToothClick(num)"
              />
            </div>
          </div>

          <!-- Răng vĩnh viễn hàm trên -->
          <div
            v-if="currentDentition === 'adult' || currentDentition === 'mixed'"
            class="arch-row permanent-row"
            aria-label="Cung răng vĩnh viễn hàm trên"
          >
            <div class="quadrant quad-1">
              <FdiTooth
                v-for="num in adultUpperRight"
                :key="num"
                :tooth-number="num"
                :selected-surfaces="getSurfacesForTooth(num)"
                :is-whole-tooth-selected="isWholeToothSelected(num)"
                :condition-by-surface="conditionsForTooth(num)"
                :assigned-service-count="serviceCountForTooth(num)"
                :assigned-service-tooltip="serviceTooltipForTooth(num)"
                :missing-tooth="isMissingTooth(num)"
                :readonly="readonly"
                @surface-click="(s) => onSurfaceClick(num, s)"
                @tooth-click="() => onToothClick(num)"
              />
            </div>
            <div class="midline-divider" aria-hidden="true"></div>
            <div class="quadrant quad-2">
              <FdiTooth
                v-for="num in adultUpperLeft"
                :key="num"
                :tooth-number="num"
                :selected-surfaces="getSurfacesForTooth(num)"
                :is-whole-tooth-selected="isWholeToothSelected(num)"
                :condition-by-surface="conditionsForTooth(num)"
                :assigned-service-count="serviceCountForTooth(num)"
                :assigned-service-tooltip="serviceTooltipForTooth(num)"
                :missing-tooth="isMissingTooth(num)"
                :readonly="readonly"
                @surface-click="(s) => onSurfaceClick(num, s)"
                @tooth-click="() => onToothClick(num)"
              />
            </div>
          </div>
        </section>

        <!-- Mặt phẳng cắn (Occlusal Plane) -->
        <div class="occlusal-plane" aria-hidden="true">
          <span class="plane-line"></span>
          <span class="plane-text">Mặt phẳng cắn</span>
          <span class="plane-line"></span>
        </div>

        <!-- HÀM DƯỚI (Mandible) -->
        <section class="arch-section lower-arch" aria-label="Hàm dưới">
          <!-- Răng vĩnh viễn hàm dưới -->
          <div
            v-if="currentDentition === 'adult' || currentDentition === 'mixed'"
            class="arch-row permanent-row"
            aria-label="Cung răng vĩnh viễn hàm dưới"
          >
            <div class="quadrant quad-4">
              <FdiTooth
                v-for="num in adultLowerRight"
                :key="num"
                :tooth-number="num"
                :selected-surfaces="getSurfacesForTooth(num)"
                :is-whole-tooth-selected="isWholeToothSelected(num)"
                :condition-by-surface="conditionsForTooth(num)"
                :assigned-service-count="serviceCountForTooth(num)"
                :assigned-service-tooltip="serviceTooltipForTooth(num)"
                :missing-tooth="isMissingTooth(num)"
                :readonly="readonly"
                @surface-click="(s) => onSurfaceClick(num, s)"
                @tooth-click="() => onToothClick(num)"
              />
            </div>
            <div class="midline-divider" aria-hidden="true"></div>
            <div class="quadrant quad-3">
              <FdiTooth
                v-for="num in adultLowerLeft"
                :key="num"
                :tooth-number="num"
                :selected-surfaces="getSurfacesForTooth(num)"
                :is-whole-tooth-selected="isWholeToothSelected(num)"
                :condition-by-surface="conditionsForTooth(num)"
                :assigned-service-count="serviceCountForTooth(num)"
                :assigned-service-tooltip="serviceTooltipForTooth(num)"
                :missing-tooth="isMissingTooth(num)"
                :readonly="readonly"
                @surface-click="(s) => onSurfaceClick(num, s)"
                @tooth-click="() => onToothClick(num)"
              />
            </div>
          </div>

          <!-- Răng sữa hàm dưới -->
          <div
            v-if="currentDentition === 'child' || currentDentition === 'mixed'"
            class="arch-row primary-row"
            aria-label="Cung răng sữa hàm dưới"
          >
            <div class="quadrant quad-8">
              <FdiTooth
                v-for="num in childLowerRight"
                :key="num"
                :tooth-number="num"
                :selected-surfaces="getSurfacesForTooth(num)"
                :is-whole-tooth-selected="isWholeToothSelected(num)"
                :condition-by-surface="conditionsForTooth(num)"
                :assigned-service-count="serviceCountForTooth(num)"
                :assigned-service-tooltip="serviceTooltipForTooth(num)"
                :missing-tooth="isMissingTooth(num)"
                :readonly="readonly"
                @surface-click="(s) => onSurfaceClick(num, s)"
                @tooth-click="() => onToothClick(num)"
              />
            </div>
            <div class="midline-divider" aria-hidden="true"></div>
            <div class="quadrant quad-7">
              <FdiTooth
                v-for="num in childLowerLeft"
                :key="num"
                :tooth-number="num"
                :selected-surfaces="getSurfacesForTooth(num)"
                :is-whole-tooth-selected="isWholeToothSelected(num)"
                :condition-by-surface="conditionsForTooth(num)"
                :assigned-service-count="serviceCountForTooth(num)"
                :assigned-service-tooltip="serviceTooltipForTooth(num)"
                :missing-tooth="isMissingTooth(num)"
                :readonly="readonly"
                @surface-click="(s) => onSurfaceClick(num, s)"
                @tooth-click="() => onToothClick(num)"
              />
            </div>
          </div>

          <div class="arch-tag">HÀM DƯỚI (MANDIBLE)</div>
        </section>

      </div>
    </div>

    <!-- Bảng chú thích mặt răng & Trạng thái đã chọn -->
    <footer class="chart-footer">
      <div class="surface-legend" aria-label="Chú thích mặt răng">
        <template v-if="!showThreeD">
          <span class="legend-title">Mặt răng:</span>
          <span class="legend-badge"><strong>B</strong> Mặt ngoài (Buccal)</span>
          <span class="legend-badge"><strong>L</strong> Mặt trong (Lingual)</span>
          <span class="legend-badge"><strong>M</strong> Mặt gần (Mesial)</span>
          <span class="legend-badge"><strong>D</strong> Mặt xa (Distal)</span>
          <span class="legend-badge"><strong>O</strong> Mặt nhai (Occlusal)</span>
          <span class="legend-divider">|</span>
        </template>
        <span class="legend-color normal"><span class="swatch white"></span> Khỏe mạnh / chưa ghi</span>
        <span class="legend-color selected"><span class="swatch blue"></span> Đang chọn</span>
        <span v-for="item in TOOTH_CONDITION_LEGEND" :key="item.color" class="legend-color">
          <span class="swatch" :class="`status-${item.color}`"></span>{{ item.label }}
        </span>
        <span v-if="hasAnyAssignedService" class="legend-color legend-service">
          <span class="swatch-service-badge">1</span> Đã chỉ định dịch vụ
        </span>
      </div>

      <!-- Tóm tắt đang chọn -->
      <div v-if="selectedCount > 0" class="selection-summary" role="status">
        <span class="summary-label">Đang chọn:</span>
        <span class="summary-content">{{ selectionSummaryText }}</span>
      </div>
    </footer>

  </div>
</template>

<script setup lang="ts">
import { ref, computed, defineAsyncComponent, h, nextTick, watch } from 'vue';
import type { RouteLocationRaw } from 'vue-router';
import {
  type DentitionType,
  type ToothSurface,
  type SelectedToothSurface,
  type LatestToothCondition,
  ALL_SURFACES,
  SURFACE_METADATA,
  ADULT_UPPER_RIGHT,
  ADULT_UPPER_LEFT,
  ADULT_LOWER_RIGHT,
  ADULT_LOWER_LEFT,
  CHILD_UPPER_RIGHT,
  CHILD_UPPER_LEFT,
  CHILD_LOWER_RIGHT,
  CHILD_LOWER_LEFT,
  latestConditionBySurface,
  toothConditionColor,
  TOOTH_CONDITION_LEGEND
} from '@/types/fdi';
import FdiTooth from './FdiTooth.vue';
import type { FdiJawArch } from './fdiJawScene';

const FdiJawViewer = defineAsyncComponent({
  loader: () => import('./FdiJawViewer.vue'),
  loadingComponent: () => h('p', { role: 'status' }, 'Đang mở mô hình 3D…'),
  errorComponent: () => h('p', { role: 'alert' }, 'Không tải được mô hình 3D. Bạn có thể quay về sơ đồ 2D.'),
  timeout: 15000,
});

interface Props {
  modelValue?: SelectedToothSurface[];
  dentitionType?: DentitionType;
  lockedDentition?: 'adult' | 'child' | null;
  readonly?: boolean;
  multiple?: boolean;
  multiSurface?: boolean;
  selectedTooth?: number | null;
  selectedSurface?: ToothSurface | null;
  latestConditions?: LatestToothCondition[];
  assignedServicesByTooth?: Record<number, number>;
  assignedServiceTitlesByTooth?: Record<number, string>;
  patientId?: number | null;
  visitId?: number | null;
  imagesLocation?: RouteLocationRaw | null;
  hideXrayWhenEmpty?: boolean;
}

const props = withDefaults(defineProps<Props>(), {
  modelValue: () => [],
  dentitionType: 'adult',
  lockedDentition: null,
  readonly: false,
  multiple: true,
  multiSurface: false,
  selectedTooth: null,
  selectedSurface: null,
  latestConditions: () => [],
  assignedServicesByTooth: () => ({}),
  assignedServiceTitlesByTooth: () => ({}),
  patientId: null,
  visitId: null,
  imagesLocation: null,
  hideXrayWhenEmpty: false,
});

const emit = defineEmits<{
  (e: 'update:modelValue', val: SelectedToothSurface[]): void;
  (e: 'update:dentitionType', val: DentitionType): void;
  (e: 'update:selectedTooth', val: number | null): void;
  (e: 'update:selectedSurface', val: ToothSurface | null): void;
  (e: 'select', payload: { toothNumber: number; surface?: ToothSurface }): void;
  (e: 'toothClick', toothNumber: number): void;
  (e: 'surfaceClick', payload: { toothNumber: number; surface: ToothSurface }): void;
}>();

// Bộ răng do Nha sĩ lựa chọn (DL-018) hoặc tự khóa theo độ tuổi bệnh nhân
const currentDentition = ref<DentitionType>(props.lockedDentition ?? props.dentitionType);

const dentitionOptions: Array<{ value: DentitionType; label: string }> = [
  { value: 'adult', label: 'Người lớn (32 răng)' },
  { value: 'child', label: 'Trẻ em (20 răng)' },
  { value: 'mixed', label: 'Hỗn hợp' }
];

const visibleDentitionOptions = computed(() => {
  if (props.lockedDentition === 'adult' || props.lockedDentition === 'child') {
    return dentitionOptions.filter((opt) => opt.value === props.lockedDentition);
  }
  return dentitionOptions;
});

watch(
  () => props.lockedDentition,
  (locked) => {
    if (locked === 'adult' || locked === 'child') {
      currentDentition.value = locked;
      if (props.dentitionType !== locked) {
        emit('update:dentitionType', locked);
      }
    }
  },
  { immediate: true }
);

watch(
  () => props.dentitionType,
  (newVal) => {
    if (props.lockedDentition === 'adult' || props.lockedDentition === 'child') {
      currentDentition.value = props.lockedDentition;
      if (newVal !== props.lockedDentition) {
        emit('update:dentitionType', props.lockedDentition);
      }
      return;
    }
    currentDentition.value = newVal;
  }
);

function setDentition(val: DentitionType) {
  if (props.readonly) return;
  if ((props.lockedDentition === 'adult' || props.lockedDentition === 'child') && val !== props.lockedDentition) {
    return;
  }
  currentDentition.value = val;
  emit('update:dentitionType', val);
}

// Danh sách răng theo cung và tiêu chuẩn FDI
const adultUpperRight = ADULT_UPPER_RIGHT;
const adultUpperLeft = ADULT_UPPER_LEFT;
const adultLowerRight = ADULT_LOWER_RIGHT;
const adultLowerLeft = ADULT_LOWER_LEFT;

const childUpperRight = CHILD_UPPER_RIGHT;
const childUpperLeft = CHILD_UPPER_LEFT;
const childLowerRight = CHILD_LOWER_RIGHT;
const childLowerLeft = CHILD_LOWER_LEFT;

const showThreeD = ref(false);
const viewportRef = ref<HTMLElement | null>(null);
const viewerArches = computed<FdiJawArch[]>(() => {
  const primary = currentDentition.value !== 'adult';
  const permanent = currentDentition.value !== 'child';
  const arches: FdiJawArch[] = [];
  if (primary) arches.push({ jaw: 'upper', teeth: [...childUpperRight, ...childUpperLeft] });
  if (permanent) {
    arches.push({ jaw: 'upper', teeth: [...adultUpperRight, ...adultUpperLeft] });
    arches.push({ jaw: 'lower', teeth: [...adultLowerRight, ...adultLowerLeft] });
  }
  if (primary) arches.push({ jaw: 'lower', teeth: [...childLowerRight, ...childLowerLeft] });
  return arches;
});

async function compareIn2d(tooth: number | null) {
  showThreeD.value = false;
  if (tooth === null) return;
  await nextTick();
  const element = viewportRef.value?.querySelector<HTMLElement>(`[data-fdi-tooth="${tooth}"]`);
  element?.scrollIntoView({ block: 'nearest', inline: 'center' });
  element?.focus({ preventScroll: true });
}

// Điều khiển thu phóng (Zoom)
const zoomLevel = ref<number>(1);
function zoomIn() {
  zoomLevel.value = Math.min(1.35, +(zoomLevel.value + 0.1).toFixed(2));
}
function zoomOut() {
  zoomLevel.value = Math.max(0.75, +(zoomLevel.value - 0.1).toFixed(2));
}
function resetZoom() {
  zoomLevel.value = 1;
}

function getSurfacesForTooth(toothNumber: number): ToothSurface[] {
  const surfaces: ToothSurface[] = [];
  for (const item of props.modelValue) {
    if (item.toothNumber === toothNumber) {
      if (!item.surface) {
        return [...ALL_SURFACES];
      }
      if (!surfaces.includes(item.surface)) {
        surfaces.push(item.surface);
      }
    }
  }
  return surfaces;
}

function isWholeToothSelected(toothNumber: number): boolean {
  const hasWholeItem = props.modelValue.some(
    (item) => item.toothNumber === toothNumber && !item.surface
  );
  if (hasWholeItem) return true;
  const surfaces = getSurfacesForTooth(toothNumber);
  return surfaces.length >= ALL_SURFACES.length;
}

const latestBySurface = computed(() => latestConditionBySurface(props.latestConditions));
function conditionsForTooth(toothNumber: number): Partial<Record<ToothSurface, string>> {
  return latestBySurface.value.get(toothNumber) ?? {};
}
function serviceCountForTooth(toothNumber: number): number {
  return props.assignedServicesByTooth[toothNumber] ?? 0;
}
function serviceTooltipForTooth(toothNumber: number): string {
  const count = serviceCountForTooth(toothNumber);
  if (!count) return '';
  return props.assignedServiceTitlesByTooth[toothNumber] || `Đã chỉ định ${count} dịch vụ cho răng ${toothNumber}`;
}
const hasAnyAssignedService = computed(() => Object.values(props.assignedServicesByTooth).some(count => count > 0));
function isMissingTooth(toothNumber: number): boolean {
  const conditions = conditionsForTooth(toothNumber);
  return ALL_SURFACES.every(surface => toothConditionColor(conditions[surface]) === 'missing');
}

const selectedCount = computed(() => {
  return props.modelValue.length;
});

function onSurfaceClick(toothNumber: number, surface: ToothSurface) {
  if (props.readonly) return;

  emit('surfaceClick', { toothNumber, surface });
  emit('update:selectedTooth', toothNumber);
  emit('update:selectedSurface', surface);
  emit('select', { toothNumber, surface });

  if (!props.multiple) {
    if (!props.multiSurface) {
      emit('update:modelValue', [{ toothNumber, surface }]);
      return;
    }

    const sameTooth = props.modelValue.filter((item) => item.toothNumber === toothNumber);
    if (!sameTooth.length) {
      emit('update:modelValue', [{ toothNumber, surface }]);
      return;
    }

    if (sameTooth.some((item) => !item.surface)) {
      emit(
        'update:modelValue',
        ALL_SURFACES.filter((s) => s !== surface).map((s) => ({ toothNumber, surface: s }))
      );
      return;
    }

    const hasSurface = sameTooth.some((item) => item.surface === surface);
    if (hasSurface) {
      emit(
        'update:modelValue',
        sameTooth.filter((item) => item.surface !== surface)
      );
      return;
    }

    const next = [...sameTooth, { toothNumber, surface }];
    const uniqueSurfaces = new Set(next.map((item) => item.surface).filter(Boolean));
    emit(
      'update:modelValue',
      uniqueSurfaces.size >= ALL_SURFACES.length ? [{ toothNumber }] : next
    );
    return;
  }

  const isAlreadySelected = props.modelValue.some(
    (item) => item.toothNumber === toothNumber && (item.surface === surface || !item.surface)
  );

  let newSelections: SelectedToothSurface[];

  if (isAlreadySelected) {
    const wholeItemIndex = props.modelValue.findIndex(
      (item) => item.toothNumber === toothNumber && !item.surface
    );
    if (wholeItemIndex !== -1) {
      const remaining = ALL_SURFACES.filter((s) => s !== surface).map((s) => ({
        toothNumber,
        surface: s
      }));
      newSelections = [
        ...props.modelValue.filter((item) => item.toothNumber !== toothNumber),
        ...remaining
      ];
    } else {
      newSelections = props.modelValue.filter(
        (item) => !(item.toothNumber === toothNumber && item.surface === surface)
      );
    }
  } else {
    newSelections = [...props.modelValue, { toothNumber, surface }];
  }

  emit('update:modelValue', newSelections);
}

function onToothClick(toothNumber: number) {
  if (props.readonly) return;

  emit('toothClick', toothNumber);
  emit('update:selectedTooth', toothNumber);
  emit('select', { toothNumber });

  if (!props.multiple) {
    if (props.multiSurface && isWholeToothSelected(toothNumber)) {
      emit('update:modelValue', []);
      return;
    }
    emit('update:modelValue', [{ toothNumber }]);
    return;
  }

  const alreadyWhole = isWholeToothSelected(toothNumber);
  let newSelections: SelectedToothSurface[];

  if (alreadyWhole) {
    newSelections = props.modelValue.filter((item) => item.toothNumber !== toothNumber);
  } else {
    const otherTeeth = props.modelValue.filter((item) => item.toothNumber !== toothNumber);
    newSelections = [...otherTeeth, { toothNumber }];
  }

  emit('update:modelValue', newSelections);
}

function clearAllSelections() {
  if (props.readonly) return;
  emit('update:modelValue', []);
  emit('update:selectedTooth', null);
  emit('update:selectedSurface', null);
}

const selectionSummaryText = computed(() => {
  if (!props.modelValue.length) return '';

  const toothMap = new Map<number, Set<ToothSurface | 'ALL'>>();
  for (const item of props.modelValue) {
    if (!toothMap.has(item.toothNumber)) {
      toothMap.set(item.toothNumber, new Set());
    }
    if (!item.surface) {
      toothMap.get(item.toothNumber)!.add('ALL');
    } else {
      toothMap.get(item.toothNumber)!.add(item.surface);
    }
  }

  const parts: string[] = [];
  for (const [tNum, sSet] of toothMap.entries()) {
    if (sSet.has('ALL') || sSet.size >= ALL_SURFACES.length) {
      parts.push(`Răng ${tNum} (Cả răng)`);
    } else {
      const surfaceCodes = Array.from(sSet)
        .filter((s): s is ToothSurface => s !== 'ALL')
        .map((s) => SURFACE_METADATA[s].code)
        .join(',');
      parts.push(`Răng ${tNum} (${surfaceCodes})`);
    }
  }

  return parts.join('; ');
});
</script>

<style scoped>
.fdi-chart-container {
  display: flex;
  flex-direction: column;
  min-width: 0;
  gap: 18px;
  background: #ffffff;
  border: 1px solid #e2e8f0;
  border-radius: 12px;
  padding: 20px;
  box-shadow: 0 1px 3px rgba(0, 0, 0, 0.05);
}

.chart-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  flex-wrap: wrap;
  padding-bottom: 12px;
  border-bottom: 1px solid #f1f5f9;
}

.header-left {
  display: flex;
  align-items: center;
  gap: 16px;
  flex-wrap: wrap;
}

.chart-title {
  margin: 0;
  font-size: 18px;
  font-weight: 700;
  color: #102e56;
}

.dentition-selector {
  display: inline-flex;
  flex-wrap: wrap;
  background: #f4faff;
  padding: 3px;
  border: 1px solid #d8ecfa;
  border-radius: 8px;
  gap: 2px;
}

.dentition-btn {
  font-family: inherit;
  font-size: 13px;
  font-weight: 600;
  color: #18354c;
  background: transparent;
  border: none;
  min-height: 40px;
  padding: 7px 14px;
  border-radius: 6px;
  cursor: pointer;
  transition: all 0.15s ease;
  display: inline-flex;
  align-items: center;
  justify-content: center;
}

.dentition-btn:hover:not(:disabled) {
  color: #102e56;
  background: #d8ecfa;
}

.dentition-btn.active {
  background: #1857b6;
  color: #ffffff;
  box-shadow: 0 1px 2px rgba(16, 46, 86, 0.15);
}

.dentition-btn:disabled {
  cursor: default;
  opacity: 0.8;
}

.header-right {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
}

.view-mode-btn {
  min-height: 36px;
  padding: 6px 12px;
  border: 1px solid #85b6df;
  border-radius: 8px;
  background: #edf6ff;
  color: #154a7d;
  font: inherit;
  font-size: 12px;
  font-weight: 750;
  cursor: pointer;
}
.view-mode-btn:hover { background: #dceeff; }
.view-mode-btn[aria-pressed="true"] { background: #1857a1; color: #fff; }
.view-mode-btn:focus-visible { outline: 2px solid #2877bf; outline-offset: 2px; }

.zoom-controls {
  display: inline-flex;
  align-items: center;
  background: #f4faff;
  border: 1px solid #cbd5e1;
  border-radius: 8px;
  overflow: hidden;
}

.zoom-btn {
  font-family: inherit;
  font-size: 15px;
  font-weight: 700;
  color: #18354c;
  background: transparent;
  border: none;
  min-height: 40px;
  padding: 7px 13px;
  cursor: pointer;
  transition: background 0.15s ease;
  display: inline-flex;
  align-items: center;
  justify-content: center;
}

.zoom-btn:hover:not(:disabled) {
  background: #d8ecfa;
}

.zoom-btn:disabled {
  opacity: 0.4;
  cursor: not-allowed;
}

.zoom-btn.reset-btn {
  font-size: 12px;
  font-weight: 600;
  border-left: 1px solid #cbd5e1;
}

.zoom-text {
  font-size: 12px;
  font-weight: 600;
  color: #18354c;
  min-width: 48px;
  text-align: center;
  border-left: 1px solid #e2e8f0;
  border-right: 1px solid #e2e8f0;
  padding: 6px 2px;
}

.clear-btn {
  font-family: inherit;
  font-size: 13px;
  font-weight: 600;
  color: #b91c1c;
  background: #fef2f2;
  border: 1px solid #fecaca;
  border-radius: 8px;
  min-height: 40px;
  padding: 7px 14px;
  cursor: pointer;
  transition: all 0.15s ease;
  display: inline-flex;
  align-items: center;
  justify-content: center;
}

.clear-btn:hover {
  background: #fee2e2;
  border-color: #fca5a5;
}

.chart-viewport {
  overflow-x: auto;
  overflow-y: hidden;
  padding: 16px 14px;
  background: #f8fbff;
  border-radius: 16px;
  border: 1px solid #e2edf7;
  -webkit-overflow-scrolling: touch;
}

.chart-canvas {
  display: inline-flex;
  flex-direction: column;
  align-items: center;
  min-width: 936px;
  width: 100%;
  gap: 11px;
  transition: transform 0.2s ease;
}

.orientation-bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  width: 100%;
  max-width: 920px;
  padding: 2px 8px;
  font-size: 12px;
  font-weight: 700;
  color: #526c80;
  letter-spacing: 0.03em;
}

.midline-label {
  color: #64748b;
  font-weight: 700;
}

.arch-section {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 6px;
  width: 100%;
}

.arch-tag {
  font-size: 12px;
  font-weight: 800;
  color: #526c80;
  letter-spacing: 0.04em;
}

.arch-row {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 9px;
  width: 100%;
}

.arch-row.primary-row {
  opacity: 0.96;
}

.quadrant {
  display: inline-flex;
  align-items: center;
  gap: 4px;
}

.midline-divider {
  width: 2px;
  height: 102px;
  background-color: #cbd5e1;
  border-radius: 2px;
  margin: 0 4px;
}

.occlusal-plane {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 10px;
  width: 100%;
  max-width: 920px;
  margin: 6px 0;
}

.plane-line {
  flex: 1;
  height: 0;
  border-top: 1px dashed #cbd5e1;
}

.plane-text {
  font-size: 12px;
  font-weight: 700;
  color: #64748b;
  letter-spacing: 0.03em;
}

.chart-footer {
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding-top: 10px;
  border-top: 1px solid #f1f5f9;
}

.surface-legend {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 10px;
  font-size: 12px;
  color: #475569;
}

.legend-title {
  font-weight: 700;
  color: #0f172a;
}

.legend-badge {
  background: #f1f5f9;
  border: 1px solid #e2e8f0;
  border-radius: 4px;
  padding: 2px 6px;
}

.legend-badge strong {
  color: #0284c7;
  margin-right: 2px;
}

.legend-divider {
  color: #cbd5e1;
}

.legend-color {
  display: inline-flex;
  align-items: center;
  gap: 5px;
}

.swatch {
  display: inline-block;
  width: 13px;
  height: 13px;
  border-radius: 3px;
  border: 1px solid #94a3b8;
}

.swatch.white {
  background: #ffffff;
}

.swatch.blue {
  background: #1857b6;
  border-color: #102e56;
  box-shadow: 0 0 0 2px #bfdbfe;
}

.swatch.status-healthy { background: #ffffff; border-color: #cbd5e1; }
.swatch.status-caries { background: #ef4444; border-color: #dc2626; }
.swatch.status-restored { background: #0d9488; border-color: #0f766e; }
.swatch-service-badge {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-width: 15px;
  height: 15px;
  padding: 0 3px;
  border-radius: 999px;
  background: #0f766e;
  color: #ffffff;
  font-size: 9.5px;
  font-weight: 800;
}
.swatch.status-missing { background: #64748b; border-color: #475569; }
.swatch.status-treatment { background: #e5b95e; border-color: #b45309; }
.swatch.status-prosthetic { background: #8b5cf6; border-color: #6d28d9; }

.selection-summary {
  display: flex;
  align-items: baseline;
  gap: 8px;
  background: #f4faff;
  border: 1px solid #d8ecfa;
  border-radius: 8px;
  padding: 9px 13px;
  font-size: 13px;
  color: #102e56;
}

.summary-label {
  font-weight: 700;
  white-space: nowrap;
  color: #1857b6;
}

.summary-content {
  font-weight: 500;
  word-break: break-word;
}
</style>



