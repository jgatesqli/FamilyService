<script setup>
// A titled, horizontally scrolling row of posters or channels on the Watch home page.
defineProps({
  title: { type: String, required: true },
  icon: { type: String, default: null },
  to: { type: Object, default: null },
})
</script>

<template>
  <section class="mb-4">
    <div class="d-flex align-items-baseline justify-content-between mb-2">
      <h2 class="h5 mb-0"><i v-if="icon" class="fa-solid text-primary me-2" :class="icon" />{{ title }}</h2>
      <RouterLink v-if="to" :to="to" class="small">See all <i class="fa-solid fa-chevron-right" /></RouterLink>
    </div>
    <div class="media-row">
      <slot />
    </div>
  </section>
</template>

<style scoped>
.media-row {
  display: flex;
  gap: 0.9rem;
  overflow-x: auto;
  padding-bottom: 0.5rem;
  scroll-snap-type: x proximity;
  -webkit-overflow-scrolling: touch;
}
.media-row > :deep(*) {
  scroll-snap-align: start;
}
</style>
