<template>
  <section class="jaw-viewer" aria-label="Mô hình 3D sơ đồ FDI">
    <div v-if="!unavailable" class="viewer-bar">
      <div class="jaw-tabs" role="group" aria-label="Vùng hàm hiển thị">
        <button
          v-for="option in jawOptions" :key="option.value" type="button"
          :aria-pressed="jaw === option.value" @click="jaw = option.value"
        >{{ option.label }}</button>
      </div>
      <div class="camera-controls" role="group" aria-label="Góc nhìn 3D">
        <button type="button" aria-label="Thu nhỏ mô hình" @click="scene?.zoom(1.18)">−</button>
        <button type="button" aria-label="Phóng to mô hình" @click="scene?.zoom(1 / 1.18)">+</button>
        <button type="button" @click="scene?.resetView()">Góc mặc định</button>
      </div>
    </div>

    <div class="viewer-content">
      <div v-if="unavailable" class="viewer-unavailable" role="status">
        <strong>Không thể mở mô hình 3D</strong>
        <p>Trình duyệt hoặc thiết bị hiện không hỗ trợ WebGL. Bạn vẫn có thể xem và chọn răng trong sơ đồ 2D.</p>
        <button type="button" @click="emit('compare', null)">Về sơ đồ 2D</button>
      </div>
      <div v-else ref="viewport" class="viewer-stage">
        <canvas
          ref="canvas" tabindex="0" aria-label="Mô hình cung răng 3D" :aria-describedby="hintId"
          @keydown="handleKeys" @webglcontextlost.prevent="handleContextLoss"
        ></canvas>
        <span v-if="labelPosition && focusedTooth" class="tooth-pin" :style="{ left: labelPosition.x + '%', top: labelPosition.y + '%' }" aria-hidden="true">
          FDI {{ focusedTooth }}
        </span>
        <span class="model-note">Minh họa theo sơ đồ FDI</span>
      </div>

      <aside v-if="!unavailable" class="tooth-inspector" aria-label="Đối chiếu răng với sơ đồ 2D">
        <label :for="pickerId">Tra cứu răng</label>
        <select :id="pickerId" v-model.number="focusedTooth">
          <option :value="null">Chọn mã FDI</option>
          <optgroup v-for="arch in visibleArches" :key="arch.teeth[0]" :label="groupLabel(arch)">
            <option v-for="number in arch.teeth" :key="number" :value="number">Răng {{ number }}</option>
          </optgroup>
        </select>
        <div v-if="focusedTooth && toothInfo" class="inspector-data" aria-live="polite">
          <div class="tooth-title">
            <strong>{{ toothInfo.nameVi }}</strong>
            <span v-if="selectedNumbers.has(focusedTooth)" class="selection-label">Đang chọn trên 2D</span>
          </div>
          <dl class="surface-list">
            <div v-for="item in detailSurfaces" :key="item.surface" :class="{ 'surface-selected': item.selected }">
              <dt><span class="surface-code">{{ item.code }}</span> {{ item.name }}</dt>
              <dd><span v-if="item.color" class="condition-dot" :style="{ backgroundColor: item.color }" aria-hidden="true"></span>{{ item.label }}</dd>
            </div>
          </dl>
          <button class="compare-button" type="button" @click="emit('compare', focusedTooth)">Đối chiếu trên sơ đồ 2D</button>
        </div>
        <p v-else class="inspector-empty">Chạm vào một răng hoặc chọn mã FDI để xem trạng thái từng mặt.</p>
      </aside>
    </div>
    <p v-if="!unavailable" :id="hintId" class="viewer-hint">Kéo để xoay hoặc dùng phím mũi tên. Dùng nút + và − để thu phóng.</p>
  </section>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, useId, watch } from 'vue';
import { FDI_CONDITIONS } from '@/services/fdi';
import {
  ALL_SURFACES, SURFACE_METADATA, getToothInfo, isPrimaryTooth, toothConditionColor,
  type SelectedToothSurface, type ToothSurface,
} from '@/types/fdi';
import { createFdiJawScene, FDI_JAW_COLORS, type FdiJawArch, type FdiJawToothState } from './fdiJawScene';

const props = defineProps<{
  arches: FdiJawArch[];
  selection: SelectedToothSurface[];
  conditions: Map<number, Partial<Record<ToothSurface, string>>>;
  selectedTooth: number | null;
}>();
const emit = defineEmits<{ compare: [tooth: number | null] }>();
const jawOptions = [
  { value: 'all', label: 'Toàn hàm' }, { value: 'upper', label: 'Hàm trên' }, { value: 'lower', label: 'Hàm dưới' },
] as const;
const jaw = ref<(typeof jawOptions)[number]['value']>('all');
const focusedTooth = ref<number | null>(null);
const labelPosition = ref<{ x: number; y: number } | null>(null);
const viewport = ref<HTMLElement | null>(null);
const canvas = ref<HTMLCanvasElement | null>(null);
const unavailable = ref(false);
const pickerId = useId();
const hintId = useId();
let scene: ReturnType<typeof createFdiJawScene> | undefined;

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
      label: code ? FDI_CONDITIONS[code as keyof typeof FDI_CONDITIONS] ?? code : 'Chưa ghi',
      color: color ? FDI_JAW_COLORS[color] : undefined,
      selected: props.selection.some(item => item.toothNumber === number && (!item.surface || item.surface === surface)),
    };
  });
});

function updateArches() {
  if (focusedTooth.value == null || !visibleNumbers.value.has(focusedTooth.value)) focusFromSelection();
  scene?.setArches(visibleArches.value);
  scene?.setAppearance(states.value, focusedTooth.value);
}

watch(visibleArches, updateArches);
watch([states, focusedTooth], () => scene?.setAppearance(states.value, focusedTooth.value));
watch(() => props.selection, focusFromSelection, { deep: true });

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
onBeforeUnmount(() => scene?.dispose());
</script>

<style scoped>
.jaw-viewer { min-width: 0; display: grid; gap: .65rem; color: #18354c; container-type: inline-size; }
.viewer-bar, .jaw-tabs, .camera-controls { display: flex; align-items: center; flex-wrap: wrap; gap: .3rem; min-width: 0; }
.viewer-bar { justify-content: space-between; gap: .55rem; }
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
.viewer-content { display: grid; grid-template-columns: minmax(0, 1fr) minmax(12.5rem, 28%); gap: .65rem; }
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
  min-width: 0; display: grid; align-content: start; gap: .6rem; padding: .8rem; background: #f5f9fc;
  border: 1px solid #dce8f1; border-radius: 10px;
}
.tooth-inspector > label { font-size: .8rem; font-weight: 750; }
.tooth-inspector select { width: 100%; padding: .35rem .55rem; font-size: .84rem; }
.inspector-data, .tooth-title { display: grid; gap: .45rem; min-width: 0; }
.tooth-title { font-size: .85rem; overflow-wrap: anywhere; }
.selection-label { width: fit-content; padding: .15rem .35rem; border-radius: 4px; background: #dbedff; color: #154779; font-size: .7rem; }
.surface-list { display: grid; gap: .25rem; margin: 0; font-size: .72rem; }
.surface-list > div { display: grid; align-items: center; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: .25rem; padding: .3rem .25rem; border-bottom: 1px solid #dce8f1; }
.surface-list dd { display: flex; align-items: baseline; gap: .25rem; margin: 0; overflow-wrap: anywhere; }
.surface-selected { border-radius: 4px; background: #e3f0ff; font-weight: 700; }
.surface-code { font-weight: 850; color: #17568a; }
.condition-dot { width: .54rem; height: .54rem; flex-shrink: 0; border: 1px solid #68849a; border-radius: 50%; }
.inspector-empty, .viewer-hint { margin: 0; color: #4a657a; font-size: .76rem; }
.viewer-unavailable { grid-column: 1 / -1; padding: 1.2rem; background: #f5f9fc; border: 1px solid #dce8f1; border-radius: 10px; }
.viewer-unavailable p { font-size: .85rem; }
@container (max-width: 43rem) {
  .viewer-content { grid-template-columns: minmax(0, 1fr); }
}
@media (max-width: 470px) {
  button, select { min-height: 44px; }
  .viewer-stage { min-height: 17rem; }
}
</style>
