<script setup>
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { APPS, appOf } from '@/apps'

// Tabs in the top bar that switch between the hub's apps (Planner, TV, Music). Names show from tablet width up;
// phones show just the icons.
const route = useRoute()
const current = computed(() => appOf(route))
</script>

<template>
  <nav class="app-tabs" aria-label="Apps">
    <template v-for="app in APPS" :key="app.id">
      <span v-if="app.soon" class="app-tab soon" :title="`${app.name} (coming soon)`" aria-disabled="true">
        <i class="fa-solid fa-fw" :class="app.icon" /><span class="app-tab-name">{{ app.name }}</span>
      </span>
      <RouterLink
        v-else
        :to="{ name: app.home }"
        class="app-tab"
        :class="{ active: app.id === current.id }"
        :aria-current="app.id === current.id ? 'page' : undefined"
        :title="app.name"
      >
        <i class="fa-solid fa-fw" :class="app.icon" /><span class="app-tab-name">{{ app.name }}</span>
      </RouterLink>
    </template>
  </nav>
</template>

<style scoped>
.app-tabs {
  display: flex;
  gap: 0.25rem;
  padding: 0.2rem;
  border-radius: 999px;
  background: var(--bs-tertiary-bg);
  flex: 0 0 auto;
}
.app-tab {
  display: inline-flex;
  align-items: center;
  gap: 0.4rem;
  padding: 0.4rem 0.8rem;
  border-radius: 999px;
  color: var(--bs-body-color);
  text-decoration: none;
  font-weight: 600;
  white-space: nowrap;
}
.app-tab:hover {
  background: var(--bs-secondary-bg);
}
.app-tab.active {
  background: var(--bs-primary);
  color: #fff;
}
.app-tab.soon {
  opacity: 0.45;
  cursor: default;
}
.app-tab.soon:hover {
  background: none;
}
@media (max-width: 767px) {
  .app-tab {
    padding: 0.4rem 0.6rem;
  }
  .app-tab-name {
    display: none;
  }
}
</style>
