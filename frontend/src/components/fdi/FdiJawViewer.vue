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
                :class="{ 'map-selected': item.selected }" :data-position="item.position"
              >
                {{ item.code }}
                <i v-if="item.color" class="map-dot" :style="{ backgroundColor: item.color }"></i>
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
              :class="{ 'surface-selected': item.selected, 'surface-recorded': item.recorded }"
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
                <span v-if="item.color" class="condition-dot" :style="{ backgroundColor: item.color }" aria-hidden="true"></span>
                <span>{{ item.label }}</span>
              </dd>
            </div>
          </dl>
          <p v-if="selectedNumbers.has(toothInfo.number)" class="selection-label"><span aria-hidden="true">✓</span> Đang chọn trên 2D</p>
          <button class="compare-button" type="button" @click="emit('compare', toothInfo.number)">
            Xem răng này trên 2D <span aria-hidden="true">→</span>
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
import { FDI_CONDITIONS } from '@/services/fdi';
import {
  ALL_SURFACES, SURFACE_METADATA, getPositionForSurface, getToothInfo, isPrimaryTooth, toothConditionColor,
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
const inspectorId = useId();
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
      position: getPositionForSurface(number, surface),
      recorded: Boolean(code),
      label: code ? FDI_CONDITIONS[code as keyof typeof FDI_CONDITIONS] ?? code : 'Chưa ghi nhận',
      color: color ? FDI_JAW_COLORS[color] : undefined,
      selected: props.selection.some(item => item.toothNumber === number && (!item.surface || item.surface === surface)),
    };
  });
});

const recordedCount = computed(() => detailSurfaces.value.filter(item => item.recorded).length);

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
.viewer-content { display: grid; grid-template-columns: minmax(0, 1fr) minmax(16rem, 29%); gap: .65rem; }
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
  grid-template: repeat(3, 1.32rem) / repeat(3, 1.32rem);
  gap: .13rem;
}
.surface-map > span {
  position: relative;
  display: grid;
  place-items: center;
  border: 1px solid #b9cfe1;
  border-radius: 4px;
  background: #fff;
  color: #274761;
  font-size: .69rem;
  font-weight: 750;
}
.surface-map > [data-position="top"] { grid-area: 1 / 2; }
.surface-map > [data-position="left"] { grid-area: 2 / 1; }
.surface-map > [data-position="center"] { grid-area: 2 / 2; }
.surface-map > [data-position="right"] { grid-area: 2 / 3; }
.surface-map > [data-position="bottom"] { grid-area: 3 / 2; }
.surface-map > .map-selected { border-color: #1857a1; background: #dcecff; }
.map-dot {
  position: absolute;
  inset-block-start: 1px;
  inset-inline-end: 1px;
  inline-size: .32rem;
  block-size: .32rem;
  border-radius: 50%;
  border: 1px solid #617c93;
}
.surface-heading h4 { font-size: .85rem; }
.surface-heading > span, .selection-label { color: #42627a; font-size: .75rem; }
.surface-list { display: grid; gap: .25rem; margin: 0; font-size: .8rem; }
.surface-list > div {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
  align-items: center;
  gap: .35rem;
  min-height: 2rem;
  padding: .25rem .35rem;
  border-radius: 5px;
  background: #f5f8fb;
}
.surface-list dt, .surface-list dd { display: flex; align-items: baseline; gap: .3rem; margin: 0; overflow-wrap: anywhere; }
.surface-list dd { color: #4a657a; }
.surface-list > .surface-recorded dd { color: #173650; font-weight: 700; }
.surface-list > .surface-selected { background: #e6f1ff; }
.surface-code { flex-shrink: 0; min-width: .85rem; font-weight: 800; color: #17568a; }
.surface-check { margin-inline-start: auto; flex-shrink: 0; color: #1857a1; font-weight: 800; }
.condition-dot { width: .52rem; height: .52rem; flex-shrink: 0; border: 1px solid #617c93; border-radius: 50%; }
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
@container (max-width: 43rem) {
  .viewer-content { grid-template-columns: minmax(0, 1fr); }
}
@media (max-width: 470px) {
  button, select { min-height: 44px; }
  .viewer-stage { min-height: 17rem; }
}
</style>
