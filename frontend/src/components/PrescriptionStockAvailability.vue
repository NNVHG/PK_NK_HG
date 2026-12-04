<template>
  <slot :stock-by-id="byId" :loading="loading" :error="error" :reload="load" />
</template>
<script setup lang="ts">
import { onUnmounted, ref, watch } from 'vue';
import { useAuthStore } from '@/stores/auth';
import { medicineStockService, type MedicineAvailability } from '@/services/medicineStock';
const props = defineProps<{ visitId: number; medicineIds: number[] }>();
const auth = useAuthStore(), rows = ref<MedicineAvailability[]>([]), loading = ref(false), error = ref('');
let generation = 0, disposed = false;
const identity = () => `${auth.user?.userId}/${auth.role}/${props.visitId}/${[...new Set(props.medicineIds)].sort((a,b) => a-b).join(',')}`;
function byId(id: number) { return rows.value.find(r => r.medicineId === id); }
async function load() {
  const n = ++generation, actor = identity(); rows.value = []; error.value = ''; loading.value = false;
  const ids = [...new Set(props.medicineIds)];
  if (disposed || auth.role !== 'DENTIST' || !Number.isInteger(props.visitId) || props.visitId <= 0 || ids.length === 0 || ids.some(id => !Number.isInteger(id) || id <= 0)) return;
  loading.value = true;
  try {
    const batches: number[][] = [];
    for (let i = 0; i < ids.length; i += 10) batches.push(ids.slice(i, i + 10));
    const results = await Promise.all(batches.map(async batch => {
      const result = await medicineStockService.availability(props.visitId, batch);
      if (!Array.isArray(result) || result.length > batch.length || new Set(result.map(r => r.medicineId)).size !== result.length ||
          result.some(r => !batch.includes(r.medicineId) || !Number.isInteger(r.onHand) || r.onHand < 0 || r.onHand > 2147483647 ||
            typeof r.isActive !== 'boolean' || typeof r.unit !== 'string' || typeof r.code !== 'string' || typeof r.name !== 'string'))
        throw new Error('Invalid stock response');
      return result;
    }));
    if (disposed || n !== generation || actor !== identity()) return;
    rows.value = results.flat();
  } catch { if (!disposed && n === generation && actor === identity()) error.value = 'Chưa đọc được tồn thuốc. Có thể tiếp tục kê; cần tải lại để đối chiếu trước khi giao.'; }
  finally { if (!disposed && n === generation) loading.value = false; }
}
watch(identity, () => { void load(); }, { immediate: true });
onUnmounted(() => { disposed = true; generation++; rows.value = []; loading.value = false; });
</script>
