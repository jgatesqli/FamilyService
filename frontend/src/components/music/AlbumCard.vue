<script setup>
import { ref } from 'vue'

// A square album (or artist) tile that opens its page.
defineProps({
  to: { type: Object, required: true },
  title: { type: String, required: true },
  subtitle: { type: String, default: '' },
  imageUrl: { type: String, default: null },
  icon: { type: String, default: 'fa-compact-disc' },
  round: { type: Boolean, default: false },
  badge: { type: String, default: null },
})
const failed = ref(false)
</script>

<template>
  <RouterLink :to="to" class="album-card">
    <div class="album-art" :class="{ round }">
      <img v-if="imageUrl && !failed" :src="imageUrl" :alt="title" loading="lazy" @error="failed = true" />
      <i v-else class="fa-solid" :class="icon" />
      <span v-if="badge" class="badge text-bg-primary album-badge">{{ badge }}</span>
    </div>
    <div class="fw-semibold text-truncate mt-1" :class="{ 'text-center': round }">{{ title }}</div>
    <div class="small text-body-secondary text-truncate" :class="{ 'text-center': round }">{{ subtitle || ' ' }}</div>
  </RouterLink>
</template>

<style scoped>
.album-card {
  display: block;
  width: 160px;
  flex: 0 0 auto;
  color: var(--bs-body-color);
  text-decoration: none;
  min-width: 0;
}
.album-art {
  position: relative;
  aspect-ratio: 1;
  border-radius: 0.6rem;
  overflow: hidden;
  background: var(--bs-tertiary-bg);
  border: 2px solid var(--fo-ink);
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 2.5rem;
  color: var(--bs-secondary-color);
}
.album-art.round {
  border-radius: 50%;
}
.album-art img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  transition: transform 0.2s ease;
}
.album-card:hover img {
  transform: scale(1.04);
}
.album-badge {
  position: absolute;
  top: 0.4rem;
  right: 0.4rem;
  font-size: 0.7rem;
}
</style>
