<template>
  <div ref="host" class="image-thumbnail">
    <button type="button" :aria-label="`Xem ảnh ${image.originalFileName}`" @click="emit('open', image)">
      <img v-if="src" :src="src" :alt="image.originalFileName" loading="lazy" draggable="false" @error="imageFailed" />
      <span v-else>{{ loading ? 'Đang tải ảnh...' : error ? 'Mở để thử tải lại ảnh' : 'Xem ảnh' }}</span>
    </button>
    <p v-if="error" role="status">{{ error }}</p>
  </div>
</template>
<script setup lang="ts">
import { onMounted, onUnmounted, ref, watch } from 'vue';
import type { DentalImage } from '@/services/dentalImages';
import { useDentalImageBlob } from '@/composables/useDentalImageBlob';
const props = defineProps<{ image: DentalImage }>();
const emit = defineEmits<{ open: [image: DentalImage] }>();
const host = ref<HTMLElement | null>(null);
const { src, loading, error, load, release } = useDentalImageBlob(() => props.image.id);
let observer: IntersectionObserver | null = null, visible = false, active = true;
function imageFailed(event?: Event) {
  const image = event?.target as HTMLImageElement | null;
  if (!src.value || image?.currentSrc && image.currentSrc !== src.value) return;
  release(); error.value = 'Không đọc được nội dung ảnh.';
}
onMounted(() => {
  if (typeof IntersectionObserver === 'undefined') { visible = true; void load(); return; }
  observer = new IntersectionObserver(entries => {
    if (!active) return;
    visible = entries.some(entry => entry.isIntersecting);
    if (visible && !src.value && !loading.value && !error.value) void load();
    if (!visible) release();
  }, { rootMargin: '50px' });
  if (host.value) observer.observe(host.value);
});
watch(() => props.image.id, () => { release(); if (visible) void load(); });
onUnmounted(() => { active = false; observer?.disconnect(); });
</script>
<style scoped>
.image-thumbnail {
  width: 100%;
}

.image-thumbnail button {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 100%;
  height: 195px;
  padding: 0;
  border: none;
  background: #0f172a;
  color: #e2e8f0;
  overflow: hidden;
  font: inherit;
  font-size: 0.85rem;
  cursor: pointer;
}

img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  transition: transform 0.25s ease;
}

.image-thumbnail button:hover img {
  transform: scale(1.03);
}

p {
  margin: 0.35rem 0.5rem;
  font-size: 0.82rem;
  color: #b91c1c;
}
</style>
