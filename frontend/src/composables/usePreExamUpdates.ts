import { onMounted, watch } from 'vue';
import { patientsService } from '@/services/patients';
import { getApiErrorStatus } from '@/utils/apiError';

export function usePreExamUpdates(
  patientId: () => number | undefined,
  refresh: (patientId: number, signal: AbortSignal) => Promise<void>
) {
  onMounted(() => {
    watch(patientId, (id, _, onCleanup) => {
      if (!id) return;
      const controller = new AbortController();
      onCleanup(() => controller.abort());
      void listen(id, controller.signal);
    }, { immediate: true });
  });

  async function listen(id: number, signal: AbortSignal) {
    let after: string | undefined;
    while (!signal.aborted) {
      try {
        after = await patientsService.waitForPreExamChanges(id, after, signal);
        if (!after) throw new Error('Missing revision');
      } catch (error) {
        if (signal.aborted || [401, 403].includes(getApiErrorStatus(error) ?? 0)) return;
        await new Promise(resolve => setTimeout(resolve, 2_500));
      }
      if (!signal.aborted) await refresh(id, signal);
    }
  }
}
