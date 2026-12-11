<template>
  <dialog ref="dialog" class="otp-unavailable" :aria-labelledby="titleId" :aria-describedby="descriptionId" @close="$emit('dismiss')">
    <h2 :id="titleId">Chưa thể gửi mã OTP</h2>
    <template v-if="validOtpCode">
      <p :id="descriptionId">Có vấn đề với gửi mã OTP qua SĐT, hãy dùng mã OTP sau:</p>
      <div class="otp-unavailable-code" role="region" aria-label="Mã OTP dùng thử">{{ validOtpCode }}</div>
    </template>
    <p v-else :id="descriptionId">Hãy kiểm tra kết nối mạng rồi thử lại. Nếu vẫn chưa nhận được mã, vui lòng liên hệ phòng khám.</p>
    <form method="dialog">
      <button type="submit" autofocus>Đóng</button>
    </form>
  </dialog>
</template>

<script setup lang="ts">
import { computed, onMounted, ref, useId } from 'vue';

const props = defineProps<{ otpCode?: string | null }>();
defineEmits<{ dismiss: [] }>();
const titleId = useId();
const descriptionId = useId();
const dialog = ref<HTMLDialogElement | null>(null);
const validOtpCode = computed(() =>
  typeof props.otpCode === 'string' && /^[0-9]{6}$/.test(props.otpCode) ? props.otpCode : null
);
onMounted(() => dialog.value?.showModal());
</script>

<style scoped>
.otp-unavailable {
  position: fixed;
  inset: 0;
  margin: auto;
  box-sizing: border-box;
  inline-size: min(26rem, calc(100% - 2rem));
  max-block-size: calc(100% - 2rem);
  overflow: auto;
  padding: 1.5rem;
  border: 1px solid #cbd5e1;
  border-radius: 1rem;
  background: #fff;
  color: #1e293b;
  box-shadow: 0 16px 40px rgb(15 23 42 / 22%);
}
.otp-unavailable:modal { overscroll-behavior: contain; }
.otp-unavailable::backdrop {
  background: rgb(15 23 42 / 55%);
  overflow: hidden;
  overscroll-behavior: contain;
}
h2 { margin: 0; font-size: 1.25rem; }
p { margin: 0.75rem 0 1rem; line-height: 1.5; }
.otp-unavailable-code {
  margin: 0 0 1.25rem;
  padding: 0.85rem 1rem;
  border: 1.5px dashed #93c5fd;
  border-radius: 0.75rem;
  background: #eff6ff;
  color: #1857b6;
  text-align: center;
  font-size: 2rem;
  font-weight: 800;
  font-variant-numeric: tabular-nums;
  letter-spacing: 0.35rem;
  user-select: all;
}
form { display: flex; justify-content: flex-end; }
button {
  padding: 0.55rem 1rem;
  border: 0;
  border-radius: 0.5rem;
  background: #1e40af;
  color: #fff;
  font: inherit;
  cursor: pointer;
}
</style>
