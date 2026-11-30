<script setup>
// A cartoon swirl of poop with wavy stink lines.
defineProps({ size: { type: Number, default: 40 } })
</script>

<template>
  <svg class="poop" viewBox="0 0 40 40" :width="size" :height="size" aria-hidden="true">
    <path class="stink" d="M9 12 q-2 -3 0 -6 q2 -3 0 -6" />
    <path class="stink late" d="M31 12 q-2 -3 0 -6 q2 -3 0 -6" />
    <ellipse cx="20" cy="35" rx="16" ry="4.5" fill="#6f4520" />
    <ellipse cx="20" cy="28" rx="13" ry="6" fill="#7f5127" />
    <ellipse cx="20" cy="20.5" rx="9" ry="5" fill="#93602f" />
    <path d="M20 16 q5 -3 2 -8 q-1 -2 -3 -2" stroke="#93602f" stroke-width="4" fill="none" stroke-linecap="round" />
    <ellipse cx="14" cy="26" rx="3.5" ry="1.4" fill="#fff" opacity="0.3" />
    <ellipse cx="16.5" cy="19" rx="2.2" ry="1" fill="#fff" opacity="0.3" />
  </svg>
</template>

<style scoped>
.poop {
  display: block;
  overflow: visible;
}
.stink {
  fill: none;
  stroke: #adb5bd;
  stroke-width: 1.5;
  stroke-linecap: round;
  animation: stink 2s ease-in-out infinite;
}
.stink.late {
  animation-delay: 1s;
}
@keyframes stink {
  0% {
    opacity: 0;
    transform: translateY(4px);
  }
  50% {
    opacity: 0.9;
  }
  100% {
    opacity: 0;
    transform: translateY(-6px);
  }
}
@media (prefers-reduced-motion: reduce) {
  .stink {
    animation: none;
    opacity: 0.6;
  }
}
</style>
