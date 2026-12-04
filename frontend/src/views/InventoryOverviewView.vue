<script setup lang="ts">
import { onMounted, reactive } from 'vue';
import { medicinesService } from '@/services/medicines';
import { stockReceiptsService } from '@/services/stockReceipts';
import type { PagedResult } from '@/services/patients';

interface StockRow {
  code: string;
  name: string;
  onHand: number;
  unit: string;
  minimumStockThreshold?: number;
}

type LoadStock = (keyword: string, page: number) => Promise<PagedResult<StockRow>>;

function stockCard(id: string, title: string, searchLabel: string, load: LoadStock) {
  return {
    id, title, searchLabel, load,
    search: '',
    keyword: '',
    result: null as PagedResult<StockRow> | null,
    loading: true,
    error: false
  };
}

const cards = reactive([
  stockCard('supplies', 'Kho vật tư', 'Tìm vật tư', stockReceiptsService.stock),
  stockCard('medicines', 'Kho thuốc', 'Tìm thuốc', (keyword, page) => medicinesService.list(keyword, page, false))
]);

async function loadPage(card: (typeof cards)[number], page: number) {
  card.loading = true;
  card.error = false;
  try {
    card.result = await card.load(card.keyword, page);
  } catch {
    card.result = null;
    card.error = true;
  } finally {
    card.loading = false;
  }
}

function searchStock(card: (typeof cards)[number]) {
  card.keyword = card.search.trim();
  void loadPage(card, 1);
}

onMounted(() => cards.forEach(card => void loadPage(card, 1)));
</script>

<template>
  <main class="inventory-overview">
    <h1>Xem kho</h1>
    <div class="inventory-grid">
      <section v-for="card in cards" :key="card.id" class="card workspace-main" :aria-labelledby="card.id + '-title'">
        <h2 :id="card.id + '-title'">{{ card.title }}</h2>
        <form class="inventory-search" role="search" :aria-label="card.searchLabel" @submit.prevent="searchStock(card)">
          <input v-model="card.search" type="search" :aria-label="card.searchLabel" :placeholder="card.searchLabel" :disabled="card.loading" />
          <button type="submit" :disabled="card.loading">Tìm</button>
        </form>
        <p v-if="card.loading" role="status">Đang tải tồn kho…</p>
        <div v-else-if="card.error" class="inventory-error">
          <p role="alert">Không tải được dữ liệu kho.</p>
          <button type="button" @click="loadPage(card, 1)">Thử lại</button>
        </div>
        <p v-else-if="!card.result?.items.length">Không tìm thấy mặt hàng.</p>
        <template v-else>
          <table>
            <thead>
              <tr><th scope="col">Mặt hàng</th><th scope="col">Số lượng tồn</th></tr>
            </thead>
            <tbody>
              <tr v-for="item in card.result.items" :key="item.code">
                <td><strong>{{ item.name }}</strong><small>{{ item.code }}</small></td>
                <td>
                  {{ item.onHand.toLocaleString('vi-VN') }} {{ item.unit }}
                  <small v-if="item.minimumStockThreshold !== undefined && item.onHand <= item.minimumStockThreshold" class="low-stock">Tồn thấp</small>
                </td>
              </tr>
            </tbody>
          </table>
          <nav v-if="card.result.totalPages > 1" class="inventory-pages" :aria-label="card.title">
            <button type="button" :disabled="!card.result.hasPreviousPage" @click="loadPage(card, card.result.page - 1)">Trước</button>
            <span>{{ card.result.page }} / {{ card.result.totalPages }}</span>
            <button type="button" :disabled="!card.result.hasNextPage" @click="loadPage(card, card.result.page + 1)">Sau</button>
          </nav>
        </template>
      </section>
    </div>
  </main>
</template>

<style scoped>
.inventory-overview { container-type: inline-size; }
.inventory-overview h1 { margin-block: 0 1rem; }
.inventory-grid { display: grid; grid-template-columns: minmax(0, 1fr); gap: 1rem; align-items: start; }
.workspace-main { display: grid; min-width: 0; gap: 0.85rem; padding: 1rem; }
.workspace-main :is(h2, p) { margin: 0; }
.inventory-search, .inventory-pages { display: flex; align-items: center; gap: 0.5rem; }
.inventory-search input { flex: 1; min-width: 0; padding: 0.5rem; border: 1px solid #cbd5e1; border-radius: 6px; font: inherit; }
.workspace-main button { padding: 0.5rem 0.75rem; border: 1px solid #cbd5e1; border-radius: 6px; background: #fff; color: #0f2d59; font: inherit; cursor: pointer; }
.workspace-main button:disabled { opacity: 0.55; cursor: default; }
.workspace-main table { width: 100%; border-collapse: collapse; }
.workspace-main :is(th, td) { text-align: left; padding: 0.55rem 0.3rem; border-bottom: 1px solid #e2e8f0; overflow-wrap: anywhere; }
.workspace-main :is(th, td):last-child { text-align: right; }
.workspace-main small { display: block; color: #475569; }
.workspace-main .low-stock { color: #92400e; }
.inventory-error { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; }
.inventory-pages { justify-content: flex-end; }
@container (min-width: 40rem) {
  .inventory-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
</style>
