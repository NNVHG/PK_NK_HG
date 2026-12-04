<template>
  <section v-if="alerts.length" class="safety-banner" aria-labelledby="safety-banner-title">
    <div class="banner-heading">
      <div>
        <p class="eyebrow">AN TOÀN NGƯỜI BỆNH</p>
        <h2 id="safety-banner-title">Cảnh báo cần lưu ý</h2>
        <p v-if="alerts.length >= 2" class="alert-count">{{ alerts.length }} cảnh báo</p>
      </div>
      <button class="refresh-button" type="button" :disabled="loading" @click="loadAlerts">
        {{ loading ? 'Đang tải...' : 'Làm mới' }}
      </button>
    </div>
    <ul
      class="alert-list"
      :class="{ 'alert-list--scroll': alerts.length >= 2 }"
      :tabindex="alerts.length >= 2 ? 0 : undefined"
      aria-label="Danh sách cảnh báo an toàn"
    >
      <li v-for="(alert, index) in alerts" :key="`${alert.visitId}-${alert.type}-${alert.name}-${index}`">
        <span class="alert-kind">{{ alert.type === 'Allergy' ? 'Dị ứng' : alert.type === 'Condition' ? 'Tình trạng' : alert.type }}</span>
        <div class="alert-content">
          <strong>{{ alert.name }}</strong>
          <p v-if="alert.detail">{{ alert.detail }}</p>
          <small>Ghi nhận {{ formatDate(alert.recordedAt) }} · Lần khám #{{ alert.visitId }}</small>
        </div>
      </li>
    </ul>
    <p class="disclaimer">Cảnh báo chỉ nhắc lại thông tin đã ghi nhận, không thay thế quyết định chuyên môn</p>
  </section>
  <p v-if="loading && !data && !error" class="banner-message">Đang tải thông tin cảnh báo...</p>
  <div v-if="error" class="banner-error" role="alert">
    <span>{{ error }}</span>
    <button v-if="!alerts.length" class="refresh-button" type="button" @click="loadAlerts">Thử lại</button>
  </div>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { patientsService, type PatientSafetyAlerts } from '@/services/patients';

const props = defineProps<{ patientId: number; refreshKey?: number; live?: boolean }>();
const data = ref<PatientSafetyAlerts | null>(null);
const loading = ref(false);
const error = ref('');
const alerts = computed(() => data.value?.alerts ?? []);

let activeSequence = 0;
let disposed = false;

const refreshIntervalMs = 5000;
let refreshTimer: number | undefined;

function refreshVisibleAlerts() {
  if (disposed || loading.value || document.visibilityState !== 'visible') return;
  void loadAlerts();
}

onMounted(() => {
  void loadAlerts();
  if (props.live && typeof window !== 'undefined') {
    refreshTimer = window.setInterval(refreshVisibleAlerts, refreshIntervalMs);
    document.addEventListener('visibilitychange', refreshVisibleAlerts);
  }
});
watch(() => props.patientId, () => {
  data.value = null;
  error.value = '';
  void loadAlerts();
});
watch(() => props.refreshKey, () => void loadAlerts());
onBeforeUnmount(() => {
  disposed = true;
  activeSequence++;
  if (refreshTimer !== undefined) {
    window.clearInterval(refreshTimer);
    document.removeEventListener('visibilitychange', refreshVisibleAlerts);
  }
});

async function loadAlerts() {
  const targetPatientId = props.patientId;
  const sequence = ++activeSequence;
  loading.value = true;
  try {
    const result = await patientsService.getSafetyAlerts(targetPatientId);
    if (disposed || sequence !== activeSequence || props.patientId !== targetPatientId) return;
    data.value = result;
    error.value = '';
  } catch {
    if (disposed || sequence !== activeSequence || props.patientId !== targetPatientId) return;
    error.value = 'Không tải được cảnh báo an toàn. Vui lòng thử tải lại.';
  } finally {
    if (!disposed && sequence === activeSequence && props.patientId === targetPatientId) {
      loading.value = false;
    }
  }
}

function formatDate(value: string): string {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return 'thời điểm không xác định';
  return new Intl.DateTimeFormat('vi-VN', {
    dateStyle: 'short',
    timeStyle: 'short',
    timeZone: 'Asia/Ho_Chi_Minh'
  }).format(date);
}
</script>

<style scoped>
.safety-banner { container: safety-alerts / inline-size; display: grid; gap: 0.8rem; padding: 1rem 1.15rem; border: 1px solid #f2c36b; border-left: 5px solid #dc941c; border-radius: 14px; background: #fff8e9; color: #5a4219; }
.banner-heading { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 0.5rem 1rem; }
.alert-count { margin: 0.2rem 0 0; font-size: 0.8rem; font-weight: 600; }
.eyebrow { margin: 0 0 0.2rem; color: #9b6814; font-size: 0.68rem; font-weight: 800; letter-spacing: 0.09em; }
h2, p { margin-top: 0; }
h2 { margin-bottom: 0; font-size: 1.05rem; }
.refresh-button { border: 1px solid #e1bb73; border-radius: 8px; padding: 0.45rem 0.7rem; background: #fff; color: #674a18; cursor: pointer; }
.refresh-button:disabled { opacity: 0.65; cursor: wait; }
.banner-message, .banner-error { margin: 0; }
.banner-error { color: #9e2e28; }
.alert-list { display: grid; gap: 0.6rem; margin: 0; padding: 0; list-style: none; }
.alert-list--scroll {
  max-block-size: clamp(5.5rem, 21vh, 8rem);
  overflow-y: auto;
  overscroll-behavior-y: contain;
  scrollbar-gutter: stable;
  padding-inline-end: 0.35rem;
}
@container safety-alerts (min-width: 30rem) {
  .alert-list--scroll {
    grid-template-columns: repeat(2, minmax(0, 1fr));
    align-content: start;
  }
  .alert-list--scroll li {
    grid-template-columns: minmax(0, 1fr);
    gap: 0.4rem;
  }
  .alert-list--scroll .alert-kind { justify-self: start; }
}
.alert-list--scroll:focus-visible { outline: 2px solid #9b6814; outline-offset: 2px; }
.alert-list li { display: grid; grid-template-columns: auto minmax(0, 1fr); align-items: start; gap: 0.8rem; padding: 0.7rem; border-radius: 10px; background: #fff; }
.alert-kind { display: inline-block; border-radius: 99px; padding: 0.25rem 0.55rem; background: #ffe5ac; color: #754a00; font-size: 0.75rem; font-weight: 700; }
.alert-content { display: grid; gap: 0.25rem; min-inline-size: 0; }
.alert-list strong { color: #422f10; overflow-wrap: anywhere; }
.alert-list p { margin: 0; white-space: pre-wrap; overflow-wrap: anywhere; }
.alert-list small { color: #786744; overflow-wrap: anywhere; }
.disclaimer { margin: 0; color: #746346; font-size: 0.76rem; }
</style>
