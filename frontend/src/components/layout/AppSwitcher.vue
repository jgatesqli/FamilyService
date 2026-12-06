<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { APPS, appOf } from '@/apps'

// Top-bar button that switches between the hub's apps (Family, Watch, ...).
const route = useRoute()
const open = ref(false)
const current = computed(() => appOf(route))

watch(
  () => route.fullPath,
  () => (open.value = false),
)
</script>

<template>
  <div class="position-relative">
    <button
      type="button"
      class="btn btn-lg btn-link text-body px-2"
      :aria-expanded="open"
      aria-label="Switch app"
      :title="`Switch app (${current.name})`"
      @click="open = !open"
    >
      <i class="fa-solid fa-grip" />
    </button>
    <div v-if="open" class="switcher shadow fo-card p-2">
      <div class="fo-section-title px-2 pt-1">Apps</div>
      <div class="switcher-grid">
        <RouterLink
          v-for="app in APPS"
          :key="app.id"
          :to="{ name: app.home }"
          class="switcher-app"
          :class="{ active: app.id === current.id }"
          @click="open = false"
        >
          <span class="switcher-icon"><i class="fa-solid" :class="app.icon" /></span>
          <span class="fw-semibold">{{ app.name }}</span>
          <span class="small text-body-secondary">{{ app.blurb }}</span>
        </RouterLink>
      </div>
    </div>
    <div v-if="open" class="switcher-catcher" @click="open = false" />
  </div>
</template>

<style scoped>
.switcher {
  position: absolute;
  left: 0;
  top: 100%;
  z-index: 1030;
  width: min(360px, calc(100vw - 1.5rem));
}
.switcher-grid {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  gap: 0.5rem;
}
.switcher-app {
  display: flex;
  flex-direction: column;
  align-items: center;
  text-align: center;
  gap: 0.15rem;
  padding: 0.85rem 0.5rem;
  border-radius: 0.75rem;
  color: var(--bs-body-color);
  text-decoration: none;
  line-height: 1.2;
}
.switcher-app:hover {
  background: var(--bs-tertiary-bg);
}
.switcher-app.active {
  background: var(--bs-primary-bg-subtle);
}
.switcher-icon {
  font-size: 1.75rem;
  color: var(--bs-primary);
  margin-bottom: 0.25rem;
}
.switcher-catcher {
  position: fixed;
  inset: 0;
  z-index: 1025;
}
</style>
