<template>
  <section class="image-pane" :class="{ 'image-pane--stage': variant === 'stage' }" :aria-label="label">
    <div v-if="variant === 'stage'" class="stage-head">
      <div class="stage-title">
        <span class="pane-badge pane-badge--stage">{{ label }}</span>
        <h3 :title="image.originalFileName">{{ image.originalFileName }}</h3>
      </div>
      <div class="stage-tools" role="group" :aria-label="`Điều khiển ${label}`">
        <button type="button" :disabled="zoom <= 50" title="Thu nhỏ ảnh" @click="changeZoom(-25)">−</button>
        <span class="stage-zoom">{{ zoom }}%</span>
        <button type="button" :disabled="zoom >= 500" title="Phóng to ảnh" @click="changeZoom(25)">+</button>
        <button type="button" title="Xoay 90 độ" @click="angle = (angle + 90) % 360">↻ 90°</button>
        <button type="button" @click="reset">Đặt lại</button>
      </div>
    </div>
    <template v-else>
      <div class="pane-head">
        <span class="pane-badge" :class="label === 'Trước' ? 'pane-badge--before' : label === 'Sau' ? 'pane-badge--after' : ''">{{ label }}</span>
        <h3 :title="image.originalFileName">{{ image.originalFileName }}</h3>
      </div>
      <div class="controls-bar">
        <div class="toolbar" role="group" :aria-label="`Điều khiển ${label}`">
          <button type="button" :disabled="zoom <= 50" @click="changeZoom(-25)">－ Thu nhỏ</button>
          <label :for="`zoom-${image.id}`">{{ zoom }}%</label>
          <input :id="`zoom-${image.id}`" v-model.number="zoom" type="range" min="50" max="500" step="25" />
          <button type="button" :disabled="zoom >= 500" @click="changeZoom(25)">＋ Phóng to</button>
          <button type="button" @click="angle = (angle + 90) % 360">↻ Xoay 90°</button>
          <button type="button" @click="reset">Đặt lại</button>
        </div>
        <div class="pan-controls" role="group" :aria-label="`Di chuyển ${label}`">
          <button type="button" title="Di chuyển trái" @click="pan(-30, 0)">← Trái</button>
          <button type="button" title="Di chuyển phải" @click="pan(30, 0)">Phải →</button>
          <button type="button" title="Di chuyển lên" @click="pan(0, -30)">↑ Lên</button>
          <button type="button" title="Di chuyển xuống" @click="pan(0, 30)">↓ Xuống</button>
        </div>
      </div>
    </template>
    <div class="viewport" role="group" tabindex="0" :aria-label="`Vùng ${label}; dùng phím mũi tên để di chuyển, cộng trừ để thu phóng`" :style="{ touchAction: zoom > 100 ? 'none' : 'pan-y' }"
      @wheel="wheel" @keydown="key" @pointerdown="startDrag" @pointermove="drag" @pointerup="stopDrag" @pointercancel="stopDrag" @lostpointercapture="stopDrag">
      <img v-if="src" :src="src" :alt="image.originalFileName" draggable="false" :style="{ transform: `translate(${x}px, ${y}px) rotate(${angle}deg) scale(${zoom / 100})` }" @error="imageFailed" />
      <p v-else role="status">{{ loading ? 'Đang tải ảnh...' : error || 'Chưa tải ảnh.' }}</p>
    </div>
    <button v-if="error" type="button" class="retry-btn" @click="load">Thử tải lại</button>
    <div v-if="variant === 'stage'" class="stage-footer">
      <span class="stage-meta-pill">{{ formatCategory(image.category) }}</span>
      <span class="stage-meta-pill">{{ image.toothNumber ? `Răng #${image.toothNumber}` : 'Toàn hàm' }}</span>
      <span class="stage-meta-date">{{ formatVietnamDateTime(image.createdAt) }}</span>
      <span v-if="image.notes" class="stage-meta-note" :title="image.notes">· {{ image.notes }}</span>
    </div>
    <dl v-else class="meta-grid">
      <div><dt>Phân loại</dt><dd>{{ formatCategory(image.category) }}</dd></div>
      <div><dt>Răng FDI</dt><dd>{{ image.toothNumber ? `Răng #${image.toothNumber}` : 'Toàn hàm / Không gắn răng' }}</dd></div>
      <div><dt>Ngày tải</dt><dd>{{ formatVietnamDateTime(image.createdAt) }}</dd></div>
      <div><dt>Người tải</dt><dd>{{ image.uploadedByFullName || 'Nhân viên' }}</dd></div>
      <div class="meta-notes"><dt>Ghi chú</dt><dd class="notes">{{ image.notes || 'Chưa có ghi chú ảnh.' }}</dd></div>
    </dl>
  </section>
</template>
<script setup lang="ts">
import { onMounted, ref, watch } from 'vue';
import type { DentalImage } from '@/services/dentalImages';
import { useDentalImageBlob } from '@/composables/useDentalImageBlob';
import { formatVietnamDateTime } from '@/utils/formatters';
const props = defineProps<{ image: DentalImage; label: string; variant?: 'default' | 'stage' }>();
const categoryLabels: Record<string, string> = {
  Panorama: 'Phim X-quang toàn cảnh',
  Periapical: 'Phim X-quang cận chóp',
  Bitewing: 'Phim X-quang cắn cánh',
  Cephalometric: 'Phim X-quang sọ nghiêng',
  Intraoral: 'Ảnh chụp trong miệng',
};
function formatCategory(category: string) { return categoryLabels[category] ?? category; }
const { src, loading, error, load, release } = useDentalImageBlob(() => props.image.id);
const zoom = ref(100), angle = ref(0), x = ref(0), y = ref(0);
let dragging: { id: number; x: number; y: number } | null = null;
function changeZoom(delta: number) { zoom.value = Math.max(50, Math.min(500, zoom.value + delta)); }
function pan(dx: number, dy: number) { x.value = Math.max(-10000, Math.min(10000, x.value + dx)); y.value = Math.max(-10000, Math.min(10000, y.value + dy)); }
function reset() { zoom.value = 100; angle.value = 0; x.value = y.value = 0; dragging = null; }
function wheel(event: WheelEvent) { if (event.ctrlKey || event.metaKey || !event.deltaY) return; event.preventDefault(); changeZoom(event.deltaY < 0 ? 25 : -25); }
function key(event: KeyboardEvent) {
  if (event.ctrlKey || event.metaKey || event.altKey) return;
  const moves: Record<string, [number, number]> = { ArrowLeft: [-30, 0], ArrowRight: [30, 0], ArrowUp: [0, -30], ArrowDown: [0, 30] };
  if (moves[event.key]) { event.preventDefault(); pan(...moves[event.key]!); }
  else if (['+', '=', '-'].includes(event.key)) { event.preventDefault(); changeZoom(event.key === '-' ? -25 : 25); }
}
function startDrag(event: PointerEvent) {
  if (event.button !== 0 || event.isPrimary === false || zoom.value <= 100) return;
  event.preventDefault(); const host = event.currentTarget as HTMLElement; host.focus(); host.setPointerCapture(event.pointerId);
  dragging = { id: event.pointerId, x: event.clientX, y: event.clientY };
}
function drag(event: PointerEvent) { if (dragging?.id !== event.pointerId) return; pan(event.clientX - dragging.x, event.clientY - dragging.y); dragging.x = event.clientX; dragging.y = event.clientY; }
function stopDrag() { dragging = null; }
function imageFailed(event?: Event) {
  const image = event?.target as HTMLImageElement | null;
  if (!src.value || image?.currentSrc && image.currentSrc !== src.value) return;
  release(); error.value = 'Không đọc được nội dung ảnh. Có thể tệp ảnh đã hỏng.';
}
onMounted(load); watch(() => props.image.id, () => { reset(); void load(); });
</script>
<style scoped>
.image-pane {
  min-width: 0;
  overflow-wrap: anywhere;
  background: #ffffff;
  border: 1px solid #e2e8f0;
  border-radius: 12px;
  padding: 0.9rem 1rem;
  box-shadow: 0 2px 8px rgba(15, 45, 89, 0.04);
}

.pane-head {
  display: flex;
  align-items: center;
  gap: 0.55rem;
  margin-bottom: 0.65rem;
}

.pane-head h3 {
  margin: 0;
  font-size: 0.95rem;
  font-weight: 800;
  color: #0f2d59;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.pane-badge {
  flex-shrink: 0;
  font-size: 0.74rem;
  font-weight: 800;
  padding: 0.18rem 0.6rem;
  border-radius: 999px;
  background: #e2e8f0;
  color: #334155;
}

.pane-badge--before {
  background: #dbeafe;
  color: #1d4ed8;
}

.pane-badge--after {
  background: #dcfce7;
  color: #166534;
}

.controls-bar {
  display: flex;
  flex-direction: column;
  gap: 0.45rem;
  margin-bottom: 0.65rem;
  padding: 0.5rem 0.6rem;
  background: #f8fafc;
  border: 1px solid #e2e8f0;
  border-radius: 10px;
}

.toolbar, .pan-controls {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.35rem;
  margin: 0;
}

.toolbar label {
  font-size: 0.78rem;
  font-weight: 700;
  color: #475569;
  min-width: 3rem;
  text-align: center;
}

.toolbar input[type='range'] {
  width: 82px;
  accent-color: #0284c7;
}

button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  height: 30px;
  padding: 0 0.6rem;
  font-size: 0.78rem;
  font-weight: 700;
  border-radius: 7px;
  border: 1px solid #cbd5e1;
  background: #ffffff;
  color: #0f2d59;
  cursor: pointer;
  transition: all 0.15s ease-in-out;
}

button:hover:not(:disabled) {
  background: #eff6ff;
  border-color: #93c5fd;
}

button:focus-visible {
  outline: 3px solid rgba(2, 132, 199, 0.35);
  outline-offset: 2px;
}

button:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.viewport {
  height: clamp(13.5rem, 36vh, 21rem);
  overflow: hidden;
  display: flex;
  align-items: center;
  justify-content: center;
  background: #0f172a;
  color: #f8fafc;
  border-radius: 10px;
  border: 1px solid #334155;
}

.viewport img {
  max-width: 100%;
  max-height: 100%;
  object-fit: contain;
  user-select: none;
}

.retry-btn {
  margin-top: 0.5rem;
}

.meta-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0.45rem 0.75rem;
  margin: 0.75rem 0 0;
  padding: 0.65rem 0.75rem;
  background: #f8fafc;
  border-radius: 8px;
  border: 1px solid #e2e8f0;
  font-size: 0.82rem;
}

.meta-notes {
  grid-column: 1 / -1;
}

dt {
  font-size: 0.72rem;
  font-weight: 700;
  color: #64748b;
  text-transform: uppercase;
}

dd {
  margin: 0.1rem 0 0;
  color: #1e293b;
  font-weight: 600;
}

.notes {
  white-space: pre-wrap;
  font-weight: 500;
}

.image-pane--stage {
  padding: 0;
  border: 0;
  border-radius: 0;
  box-shadow: none;
  background: transparent;
  display: grid;
  grid-template-rows: 2.85rem var(--compare-stage-height, clamp(21rem, 48vh, 30rem)) minmax(2.25rem, auto);
  gap: 0.55rem;
}

.stage-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.5rem;
  height: 2.85rem;
  min-height: 2.85rem;
  padding: 0 0.15rem;
  min-width: 0;
}

.stage-title {
  display: flex;
  align-items: center;
  gap: 0.45rem;
  min-width: 0;
  flex: 1;
}

.stage-title h3 {
  margin: 0;
  font-size: 0.84rem;
  font-weight: 800;
  color: #0f2d59;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.pane-badge--stage {
  background: #dbeafe;
  color: #1d4ed8;
}

.stage-tools {
  display: flex;
  align-items: center;
  gap: 0.25rem;
  flex-shrink: 0;
}

.stage-zoom {
  min-width: 2.75rem;
  text-align: center;
  font-size: 0.76rem;
  font-weight: 800;
  color: #334155;
  font-variant-numeric: tabular-nums;
}

.image-pane--stage .viewport {
  height: var(--compare-stage-height, clamp(21rem, 48vh, 30rem));
  min-height: var(--compare-stage-height, clamp(21rem, 48vh, 30rem));
  width: 100%;
  border-radius: 12px;
}

.image-pane--stage .viewport img {
  width: 100%;
  height: 100%;
  max-width: 100%;
  max-height: 100%;
  object-fit: contain;
}

.stage-footer {
  display: flex;
  align-items: center;
  flex-wrap: nowrap;
  gap: 0.4rem;
  min-height: 2.25rem;
  overflow: hidden;
  font-size: 0.76rem;
  color: #475569;
}

.stage-meta-pill {
  flex-shrink: 0;
  padding: 0.14rem 0.5rem;
  border-radius: 999px;
  background: #e2e8f0;
  color: #1e293b;
  font-weight: 700;
}

.stage-meta-date {
  flex-shrink: 0;
  font-weight: 600;
}

.stage-meta-note {
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
</style>
