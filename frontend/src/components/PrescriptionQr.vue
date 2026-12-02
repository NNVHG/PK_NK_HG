<template>
 <section class="qr-card" aria-label="Mã QR tra cứu đơn đã lưu">
  <h2 class="qr-title">Mã QR tra cứu đơn</h2>
  <p class="qr-desc">Tạo mã QR chính thức để quét và tra cứu đơn thuốc đã lưu bằng CCCD chủ đơn.</p>
  <button type="button" class="qr-btn" :disabled="busy || !canRead" @click="generate">{{ busy ? 'Đang tạo QR…' : 'Hiện mã QR tra cứu đơn đã lưu' }}</button>
  <p v-if="error" role="alert">{{ error }}</p>
  <figure v-if="qr">
   <img :src="qr.image" width="228" height="228" :alt="'QR tra cứu đơn ' + code" />
   <figcaption>{{ code }} · Quét rồi nhập CCCD của chủ đơn để xem.</figcaption>
   <a :href="qr.url" class="qr-lookup-link">Mở trang tra cứu →</a>
  </figure>
 </section>
</template>
<script setup lang="ts">
import { computed, onUnmounted, ref, watch } from 'vue';
import { useAuthStore } from '@/stores/auth';
import { MOD_RX_lookupQr, prescriptionQrService } from '@/services/prescriptionQr';
const props = defineProps<{ visitId: number; prescriptionVersion: number }>(), auth = useAuthStore();
const qr = ref<{ image: string; url: string } | null>(null), code = ref(''), busy = ref(false), error = ref('');
let generation = 0, disposed = false;
const identity = () => props.visitId + '/' + props.prescriptionVersion + '/' + auth.user?.userId + '/' + auth.role;
const canRead = computed(() => ['ADMIN', 'RECEPTIONIST', 'DENTIST', 'ASSISTANT', 'PATIENT'].includes(auth.role));
function clear() { qr.value = null; code.value = ''; error.value = ''; }
async function generate() {
 if (disposed || busy.value || !canRead.value || !Number.isInteger(props.visitId) || props.visitId <= 0) return;
 const ticket = ++generation, actor = identity(); clear(); busy.value = true;
 try {
  const link = await prescriptionQrService.link(props.visitId);
  if (disposed || ticket !== generation || actor !== identity()) return;
  if (link.version !== props.prescriptionVersion || link.relativePath !== '/portal/prescriptions/' + link.prescriptionCode) throw Error('Changed order');
  const result = await MOD_RX_lookupQr(link.relativePath, window.location.origin);
  if (disposed || ticket !== generation || actor !== identity()) return;
  qr.value = result; code.value = link.prescriptionCode;
 } catch { if (!disposed && ticket === generation && actor === identity()) error.value = 'Không tạo được mã QR hoặc đơn vừa thay đổi. Tải lại đơn để đối chiếu.'; }
 finally { if (!disposed && ticket === generation && actor === identity()) busy.value = false; }
}
watch(identity, () => { generation++; busy.value = false; clear(); });
onUnmounted(() => { disposed = true; generation++; clear(); });
</script>
<style scoped>
.qr-card {
  margin: 0;
  padding: 1.25rem;
  background: #ffffff;
  border: 1px solid #dce7f0;
  border-radius: 14px;
  box-shadow: 0 2px 10px rgba(15, 45, 89, 0.04);
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 0.75rem;
}

.qr-title {
  margin: 0;
  color: #0f2d59;
  font-size: 1.05rem;
  font-weight: 800;
}

.qr-desc {
  margin: 0;
  font-size: 0.84rem;
  color: #64748b;
  line-height: 1.45;
}

.qr-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-height: 40px;
  padding: 0.55rem 1.05rem;
  border-radius: 10px;
  border: 1px solid #bfdbfe;
  background: #f0f7ff;
  color: #1857b6;
  font-family: inherit;
  font-size: 0.875rem;
  font-weight: 700;
  cursor: pointer;
  transition: background-color 0.15s ease, border-color 0.15s ease, color 0.15s ease;
}

.qr-btn:hover:not(:disabled) {
  background: #e0f0fe;
  border-color: #60a5fa;
  color: #102e56;
}

.qr-btn:disabled {
  opacity: 0.55;
  cursor: not-allowed;
}

figure {
  margin: 0.25rem auto 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  text-align: center;
  gap: 0.5rem;
}

img {
  display: block;
  max-width: 196px;
  height: auto;
  image-rendering: pixelated;
  border: 1px solid #dce7f0;
  border-radius: 10px;
  padding: 0.5rem;
  background: #ffffff;
}

figcaption {
  font-size: 0.84rem;
  color: #475569;
}

.qr-lookup-link {
  display: inline-flex;
  align-items: center;
  padding: 0.35rem 0.8rem;
  border-radius: 8px;
  background: #eef5fd;
  border: 1px solid #cde2f5;
  color: #1857b6;
  font-size: 0.84rem;
  font-weight: 700;
  text-decoration: none;
}

.qr-lookup-link:hover {
  background: #1857b6;
  color: #ffffff;
  text-decoration: none;
}

[role="alert"] {
  width: 100%;
  box-sizing: border-box;
  color: #b91c1c;
  background: #fef2f2;
  border: 1px solid #fecaca;
  padding: 0.65rem 0.9rem;
  border-radius: 8px;
  font-size: 0.84rem;
  font-weight: 600;
  margin: 0;
}
</style>
