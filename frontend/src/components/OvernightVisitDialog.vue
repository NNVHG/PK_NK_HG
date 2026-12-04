<template>
  <p v-if="notice" role="status" class="notice">{{ notice }}</p>
  <dialog ref="dialog" class="overnight-dialog" aria-labelledby="overnight-title" @cancel.prevent>
    <template v-if="entry">
      <h2 id="overnight-title">Ca khám từ ngày trước</h2>
      <fieldset v-if="entries.length > 1" :disabled="busy">
        <legend>Chọn ca cần xử lý ({{ entries.length }})</legend>
        <label v-for="v in entries" :key="v.queueEntryId" class="visit-option">
          <input v-model="selectedId" type="radio" :value="v.queueEntryId" />
          {{ v.patientName }} · #{{ v.visitId }} · {{ v.queueDate.split('-').reverse().join('/') }}
        </label>
      </fieldset>
      <p><strong>{{ entry.patientName }}</strong> · Lần khám #{{ entry.visitId }}</p>
      <p>Ca ngày {{ entry.queueDate.split('-').reverse().join('/') }} vẫn đang khám. Bạn muốn tiếp tục hay hủy ca này?</p>
      <p v-if="error" role="alert">{{ error }}</p>
      <footer>
        <button :disabled="busy" @click="resolve(true)">Hủy khám</button>
        <button class="primary" :disabled="busy" @click="resolve(false)">Khám tiếp</button>
      </footer>
    </template>
  </dialog>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import { apiClient } from '../services/api';

interface OvernightVisit { queueEntryId: number; visitId: number; patientName: string; queueDate: string }
const router = useRouter();
const entries = ref<OvernightVisit[]>([]);
const selectedId = ref<number>();
const entry = computed(() => entries.value.find(v => v.queueEntryId === selectedId.value));
const dialog = ref<HTMLDialogElement>();
const error = ref('');
const notice = ref('');
const busy = ref(false);
let timer: number;
let fetching = false;
let mounted = true;
let revision = 0;

async function refresh() {
  if (fetching || busy.value || document.hidden) return;
  fetching = true;
  const requestedAt = revision;
  try {
    const { data } = await apiClient.get<OvernightVisit[]>('/queue/overnight-in-progress');
    if (!mounted || busy.value || requestedAt !== revision) return;
    entries.value = data;
    if (!entry.value) { selectedId.value = data[0]?.queueEntryId; error.value = ''; }
    if (entry.value && !dialog.value?.open) dialog.value?.showModal();
    if (!entry.value) dialog.value?.close();
  } catch { /* Retry when focus returns or on the next poll. */ }
  finally { fetching = false; }
}

async function resolve(cancel: boolean) {
  const current = entry.value;
  if (!current || busy.value) return;
  busy.value = true;
  revision++;
  error.value = '';
  notice.value = '';
  try {
    await apiClient.post('/queue/' + current.queueEntryId + (cancel ? '/overnight-cancel' : '/overnight-continue'));
    if (!mounted) return;
    dialog.value?.close();
    window.dispatchEvent(new Event('overnight-visit-resolved'));
    entries.value = entries.value.filter(v => v.queueEntryId !== current.queueEntryId);
    if (cancel) notice.value = 'Đã hủy lần khám #' + current.visitId + '.';
    await router.push(cancel ? '/management/queue/today' : {
      path: '/management/clinical/diagnosis', query: { queueEntryId: current.queueEntryId, visitId: current.visitId }
    });
  } catch (e) {
    error.value = (e as {response?: {data?: {message?: string}}}).response?.data?.message || 'Chưa xác nhận được kết quả. Vui lòng thử lại.';
  } finally {
    busy.value = false;
    if (mounted) void refresh();
  }
}
onMounted(() => {
  void refresh();
  timer = window.setInterval(refresh, 30000);
  document.addEventListener('visibilitychange', refresh);
});
onBeforeUnmount(() => {
  mounted = false;
  clearInterval(timer);
  document.removeEventListener('visibilitychange', refresh);
});
</script>

<style scoped>
.overnight-dialog { position: fixed; inset: 0; margin: auto; width: min(29rem, calc(100% - 2rem)); max-width: calc(100vw - 2rem); max-height: min(85dvh, 42rem); overflow: auto; box-sizing: border-box; padding: 1.5rem; border: 0; border-radius: 14px; color: #183448; box-shadow: 0 24px 70px rgb(13 32 51 / 28%); }
.overnight-dialog::backdrop { background: rgb(12 27 42 / 60%); }
h2 { margin-top: 0; }
.visit-option { display: block; padding: .4rem 0; }
footer { display: flex; justify-content: flex-end; gap: .75rem; }
button { padding: .65rem 1rem; border: 1px solid #9faeba; border-radius: .5rem; cursor: pointer; background: white; color: #882c30; }
.primary { background: #1857a3; border-color: #1857a3; color: white; }
[role=alert] { color: #982727; }
.notice { position: fixed; bottom: 1rem; right: 1rem; z-index: 100; padding: .75rem 1rem; color: #184832; background: #e5f5ec; border-radius: .5rem; }
@media (max-width: 36rem) {
  .overnight-dialog { padding: 1.15rem; }
  footer { flex-wrap: wrap; }
  footer button { flex: 1 1 auto; }
}
</style>
