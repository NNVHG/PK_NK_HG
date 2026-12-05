<template>
  <BookingDatePicker v-model="model" :input-id="inputId" :compact-label="label"
    :min="min" :max="max" :today="today" :disabled="disabled" :required="required"
    compact editable-month-year @change="emit('change', $event)" />
</template>

<script setup lang="ts">
import BookingDatePicker from '@/components/BookingDatePicker.vue';

const model = defineModel<string>({ required: true });
withDefaults(defineProps<{
  inputId: string;
  label: string;
  min?: string;
  max?: string;
  today?: string;
  disabled?: boolean;
  required?: boolean;
}>(), {
  min: '0001-01-02',
  max: '9999-12-30'
});
const emit = defineEmits<{ change: [value: string] }>();
</script>
