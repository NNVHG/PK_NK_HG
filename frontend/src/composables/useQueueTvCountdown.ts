import { onMounted, onUnmounted, ref, type Ref } from 'vue';
import { queueService, type QueueEntryResponse } from '@/services/queue';
import { formatQueueNumber } from '@/utils/statusLabels';

const TV_POLL_MS = 2000;

export function useQueueTvCountdown(enabled: Readonly<Ref<boolean>>) {
  const now = ref(Date.now());
  const deadlines = ref(new Map<string, number>());
  let tickTimer: ReturnType<typeof setInterval>;
  let pollTimer: ReturnType<typeof setInterval>;
  let request: AbortController | null = null;

  async function refresh() {
    if (!enabled.value || request) return;
    const pending = new AbortController();
    request = pending;
    try {
      const { inConsultation } = await queueService.getPublicDisplay(pending.signal);
      if (pending.signal.aborted) return;
      deadlines.value = new Map(inConsultation
        .filter(call => call.status === 6)
        .map(call => [call.queueNumberDisplay, Date.parse(call.expiresAtUtc)]));
    } catch {
      // Vẫn dùng thời hạn từ API nội bộ khi TV chưa đồng bộ được.
    } finally {
      if (request === pending) request = null;
    }
  }

  function tvCallSeconds(entry: QueueEntryResponse | null): number {
    if (!entry) return 0;
    const ownDeadline = Date.parse(entry.tvCallExpiresAtUtc ?? '') || 0;
    const tvDeadline = deadlines.value.get(formatQueueNumber(entry.queueNumber)) || 0;
    return Math.max(0, Math.ceil((Math.max(ownDeadline, tvDeadline) - Math.max(now.value, Date.now())) / 1000));
  }

  onMounted(() => {
    void refresh();
    tickTimer = setInterval(() => { if (enabled.value) now.value = Date.now(); }, 200);
    pollTimer = setInterval(refresh, TV_POLL_MS);
  });
  onUnmounted(() => {
    clearInterval(tickTimer);
    clearInterval(pollTimer);
    request?.abort();
  });

  return tvCallSeconds;
}
