<script setup>
// Dims a family display at night. Never blocks touches (pointer-events: none); dims less for a
// minute after someone touches the screen so it stays usable.
defineProps({
  recentlyActive: { type: Boolean, default: false },
})
</script>

<template>
  <div class="night-overlay" :class="{ lifted: recentlyActive }" aria-hidden="true" />
</template>

<style scoped>
.night-overlay {
  position: fixed;
  inset: 0;
  background: #000;
  opacity: 0.7;
  pointer-events: none;
  z-index: 1990;
  transition: opacity 1.5s ease;
}
.night-overlay.lifted {
  opacity: 0.35;
}
</style>
