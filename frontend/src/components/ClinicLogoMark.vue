<script setup lang="ts">
withDefaults(
  defineProps<{
    size?: number | string;
    label?: string;
  }>(),
  {
    size: 36,
    label: 'Logo Nha khoa Hoàng Gia'
  }
);
</script>

<template>
  <svg
    xmlns="http://www.w3.org/2000/svg"
    :width="size"
    :height="size"
    viewBox="0 0 128 128"
    role="img"
    :aria-label="label"
  >
    <g transform="translate(4 0) scale(1.2)">
      <path
        fill="#1857B6"
        d="M20 34 C27 27 36 27 49 31 C62 27 72 26 80 34 C93 46 82 69 77 81 C71 98 66 104 59 96 C55 91 57 73 50 73 C43 73 45 91 41 96 C34 104 29 96 23 81 C18 67 7 47 20 34 Z"
      />
      <path fill="#E5B95E" d="M24 24 L21 9 L39 16 L50 5 L61 16 L79 9 L76 24 Z" />
      <path d="M30 28 H70" stroke="#E5B95E" stroke-width="4" stroke-linecap="round" />
      <path d="M37 49 Q50 60 63 49" fill="none" stroke="#FFFFFF" stroke-width="5.6" stroke-linecap="round" />
    </g>
  </svg>
</template>
