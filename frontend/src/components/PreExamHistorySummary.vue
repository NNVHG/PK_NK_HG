<template>
  <section>
    <h3>Tiền sử bệnh &amp; dị ứng</h3>
    <p v-if="error" class="history-note" role="status">{{ error }}</p>
    <p v-else-if="!history" class="history-note">Chưa có tiền sử bệnh hoặc dị ứng được ghi nhận.</p>
    <template v-else>
      <p v-if="history.note" class="history-note">{{ history.note }}</p>
      <ul v-if="history.items.length" class="history-list">
        <li v-for="item in history.items" :key="item.itemId">
          <span>{{ item.type === 'Allergy' ? 'Dị ứng' : item.type === 'Condition' ? 'Bệnh nền' : item.type }}</span>
          <strong>{{ item.name }}</strong>
          <p v-if="item.detail">{{ item.detail }}</p>
        </li>
      </ul>
      <p v-else class="history-note">Bản ghi mới nhất không có mục bệnh nền hoặc dị ứng.</p>
    </template>
  </section>
</template>

<script setup lang="ts">
import type { MedicalHistoryRecord } from '@/services/patients';

defineProps<{ history: MedicalHistoryRecord | null; error: string }>();
</script>

<style scoped>
h3 { margin: 0 0 .5rem; }
.history-note { margin: .3rem 0; color: #486175; white-space: pre-wrap; overflow-wrap: anywhere; }
.history-list { display: grid; gap: .4rem; list-style: none; padding: 0; margin: 0; }
.history-list li { padding: .5rem .65rem; background: #f2f6fa; border-radius: .4rem; overflow-wrap: anywhere; }
.history-list span { margin-inline-end: .4rem; font-size: .8rem; color: #486175; }
.history-list p { margin: .25rem 0 0; white-space: pre-wrap; }
</style>
