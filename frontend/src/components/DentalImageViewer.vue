<template>
  <dialog ref="dialog" :class="{ 'dialog--compare': images.length === 2 }" aria-labelledby="image-viewer-title" @close="emit('close')">
    <header class="viewer-header">
      <div class="viewer-title-group">
        <h2 id="image-viewer-title" ref="heading" tabindex="-1">{{ images.length === 2 ? 'So sánh Trước / Sau' : 'Xem ảnh hồ sơ' }}</h2>
        <p v-if="images.length === 2" class="viewer-subtitle">Ảnh chọn thứ nhất ở bên Trước; ảnh chọn thứ hai ở bên Sau. Mỗi ảnh có điều khiển riêng.</p>
      </div>
      <button type="button" class="btn-close-viewer" @click="dialog?.close()">✕ Đóng ảnh</button>
    </header>
    <div class="viewer-body">
      <div class="image-panes" :class="{ compare: images.length === 2 }">
        <section v-for="(image, index) in images.slice(0, 2)" :key="image.id" class="image-detail">
          <DentalImageCanvas :image="image" :label="images.length === 2 ? index === 0 ? 'Trước' : 'Sau' : 'Ảnh'" />
          <div class="image-records">
            <DentalImageMetadataEditor :image-id="image.id" :patient-id="image.patientId" :label="images.length === 2 ? index === 0 ? 'Trước' : 'Sau' : 'Ảnh'" @updated="metadataUpdated" />
            <DentalImageClinicalNotes :image-id="image.id" :patient-id="image.patientId" :label="images.length === 2 ? index === 0 ? 'Trước' : 'Sau' : 'Ảnh'" @changed="emit('changed')" />
          </div>
        </section>
      </div>
    </div>
  </dialog>
</template>
<script setup lang="ts">
import { nextTick, onMounted, onUnmounted, ref } from 'vue';
import type { DentalImage } from '@/services/dentalImages';
import DentalImageCanvas from './DentalImageCanvas.vue';
import DentalImageClinicalNotes from './DentalImageClinicalNotes.vue';
import DentalImageMetadataEditor from './DentalImageMetadataEditor.vue';
import type { ImageMetadataContext } from '@/services/imageMetadata';
defineProps<{ images: DentalImage[] }>();
const emit = defineEmits<{ close: []; changed: []; metadataUpdated:[value:ImageMetadataContext] }>();
function metadataUpdated(value:ImageMetadataContext) { emit('metadataUpdated',value); emit('changed'); }
const dialog = ref<HTMLDialogElement | null>(null), heading = ref<HTMLElement | null>(null);
let trigger: HTMLElement | null = null;
onMounted(async () => { trigger = document.activeElement instanceof HTMLElement ? document.activeElement : null; dialog.value?.showModal(); await nextTick(); heading.value?.focus(); });
onUnmounted(() => { if (trigger?.isConnected) trigger.focus(); });
</script>
<style scoped>
dialog {
  position: fixed;
  inset: 0;
  margin: auto;
  width: min(92vw, 960px);
  max-height: 88vh;
  overflow: hidden;
  border: 1px solid #cbd5e1;
  border-radius: 16px;
  padding: 0;
  background: #f8fafc;
  box-shadow: 0 25px 60px -12px rgba(15, 23, 42, 0.45);
  color: #1e293b;
  font-family: inherit;
}

dialog.dialog--compare {
  width: min(94vw, 1180px);
}

dialog[open] {
  display: flex;
  flex-direction: column;
}

dialog::backdrop {
  background: rgba(15, 23, 42, 0.65);
  backdrop-filter: blur(3px);
}

.viewer-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
  padding: 0.85rem 1.25rem;
  background: #0f2d59;
  color: #ffffff;
  border-bottom: 1px solid rgba(255, 255, 255, 0.12);
  flex-shrink: 0;
}

.viewer-title-group {
  min-width: 0;
}

.viewer-header h2 {
  margin: 0;
  color: #ffffff;
  font-size: 1.15rem;
  font-weight: 800;
}

.viewer-subtitle {
  margin: 0.2rem 0 0;
  font-size: 0.8rem;
  color: #cbd5e1;
}

.btn-close-viewer {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  height: 34px;
  padding: 0 0.9rem;
  font-size: 0.84rem;
  font-weight: 700;
  border-radius: 8px;
  border: 1px solid rgba(255, 255, 255, 0.28);
  background: rgba(255, 255, 255, 0.12);
  color: #ffffff;
  cursor: pointer;
  flex-shrink: 0;
  transition: all 0.15s ease;
}

.btn-close-viewer:hover {
  background: rgba(255, 255, 255, 0.22);
}

.btn-close-viewer:focus-visible {
  outline: 3px solid rgba(56, 189, 248, 0.5);
  outline-offset: 2px;
}

.viewer-body {
  overflow-y: auto;
  padding: 1rem 1.15rem 1.25rem;
  flex: 1;
  min-height: 0;
}

.image-panes {
  display: grid;
  gap: 1rem;
}

.compare {
  grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
}

.image-detail {
  display: grid;
  grid-template-columns: minmax(0, 1.5fr) minmax(17rem, 1fr);
  gap: 1rem;
  min-width: 0;
  align-items: start;
}

.compare .image-detail {
  grid-template-columns: minmax(0, 1fr);
}

.image-records {
  display: grid;
  gap: 0.85rem;
  align-content: start;
  min-width: 0;
}

@media (max-width: 960px) {
  .image-detail,
  .compare {
    grid-template-columns: minmax(0, 1fr);
  }
}

@media (max-width: 640px) {
  dialog,
  dialog.dialog--compare {
    width: 96vw;
    max-height: 92vh;
  }
  .viewer-body {
    padding: 0.75rem;
  }
}
</style>
