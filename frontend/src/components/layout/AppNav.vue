<script setup>
import { computed, watch } from 'vue'
import { useRoute } from 'vue-router'
import { usePets } from '@/stores/pets'
import { useSession } from '@/stores/session'
import { useUi } from '@/stores/ui'
import { useModalGuard } from '@/composables/useUiGuards'
import { appOf } from '@/apps'

// Slide-out navigation menu. Each app (src/apps.js) has its own menu; the app switcher is in the top bar.
const session = useSession()
const ui = useUi()
const route = useRoute()

useModalGuard(computed(() => ui.navOpen))

// A badge on My Pets when a pet is very sad or ran away: your own, or anyone's for parents.
const pets = usePets()
const petAlerts = computed(
  () => pets.pets.filter((p) => (p.mood === 'VerySad' || p.status === 'RanAway') && (session.isParent || p.ownerUserId === session.user?.id)).length,
)
watch(
  () => ui.navOpen,
  (open) => open && session.canRead && pets.load(),
)

const app = computed(() => appOf(route))

const items = computed(() => (app.value.id === 'watch' ? watchItems() : app.value.id === 'music' ? musicItems() : familyItems()))

function musicItems() {
  return [
    { to: 'music', icon: 'fa-house', label: 'Home' },
    { to: 'music-library', icon: 'fa-compact-disc', label: 'Library' },
    { to: 'music-radio', icon: 'fa-tower-broadcast', label: 'Radio' },
    { to: 'music-free', icon: 'fa-landmark', label: 'Free Music' },
    { to: 'music-now', icon: 'fa-circle-play', label: 'Now Playing' },
    { divider: true },
    { to: 'music-settings', icon: 'fa-sliders', label: 'Music Settings' },
  ]
}

function watchItems() {
  return [
    { to: 'watch', icon: 'fa-house', label: 'Home' },
    { to: 'watch-live', icon: 'fa-tower-broadcast', label: 'Live TV' },
    { to: 'watch-movies', icon: 'fa-film', label: 'Movies' },
    { to: 'watch-shows', icon: 'fa-tv', label: 'Shows' },
    { to: 'watch-free', icon: 'fa-landmark', label: 'Free Classics' },
    { divider: true },
    { to: 'watch-settings', icon: 'fa-sliders', label: 'TV Settings' },
  ]
}

function familyItems() {
  const list = [
    { to: 'home', icon: 'fa-house', label: 'Home' },
    { to: 'calendar', icon: 'fa-calendar-days', label: 'Calendar' },
    { to: 'chores', icon: 'fa-broom', label: 'Chores' },
    { to: 'meals', icon: 'fa-utensils', label: 'Meals' },
    { to: 'recipes', icon: 'fa-book-open', label: 'Recipes' },
    { to: 'shopping', icon: 'fa-cart-shopping', label: 'Shopping' },
    { to: 'photos', icon: 'fa-images', label: 'Photos' },
    { to: 'pet', icon: 'fa-paw', label: 'My Pets', badge: petAlerts.value },
    { to: 'store', icon: 'fa-store', label: 'Pet Store' },
    { divider: true },
    { to: 'getting-started', icon: 'fa-circle-question', label: 'Getting Started' },
    { to: 'settings', icon: 'fa-gear', label: 'Settings' },
  ]
  if (session.isAdmin) {
    list.push({ to: 'users', icon: 'fa-users', label: 'Users' })
    list.push({ to: 'audit', icon: 'fa-clock-rotate-left', label: 'Audit Log' })
  }
  return list
}

watch(
  () => route.fullPath,
  () => (ui.navOpen = false),
)
</script>

<template>
  <Teleport to="body">
    <Transition name="fade">
      <div v-if="ui.navOpen" class="nav-backdrop" @click="ui.navOpen = false" />
    </Transition>
    <aside class="app-nav" :class="{ open: ui.navOpen }" aria-label="Main menu">
      <div class="d-flex align-items-center justify-content-between px-3 py-3 border-bottom">
        <span class="fs-5 fw-semibold text-truncate">
          <i class="fa-solid text-primary me-2" :class="app.icon" />{{ app.name }}
        </span>
        <button type="button" class="btn btn-lg btn-link text-body p-1" aria-label="Close menu" @click="ui.navOpen = false">
          <i class="fa-solid fa-xmark" />
        </button>
      </div>
      <nav class="nav flex-column py-2">
        <template v-for="(item, i) in items" :key="i">
          <hr v-if="item.divider" class="my-2 mx-3" />
          <RouterLink v-else :to="{ name: item.to }" class="nav-link app-nav-link" active-class="active">
            <i class="fa-solid fa-fw me-3" :class="item.icon" />{{ item.label }}
            <span v-if="item.badge" class="badge rounded-pill text-bg-danger ms-2" :title="`${item.badge} pet${item.badge === 1 ? '' : 's'} need help`">{{ item.badge }}</span>
          </RouterLink>
        </template>
      </nav>
    </aside>
  </Teleport>
</template>

<style scoped>
.app-nav {
  position: fixed;
  top: 0;
  bottom: 0;
  left: 0;
  width: 290px;
  max-width: 85vw;
  background: var(--bs-body-bg);
  border-right: 1px solid var(--bs-border-color);
  z-index: 1045;
  transform: translateX(-100%);
  transition: transform 0.25s ease;
  overflow-y: auto;
  padding-bottom: env(safe-area-inset-bottom);
}
.app-nav.open {
  transform: translateX(0);
  box-shadow: 0 0 40px rgba(0, 0, 0, 0.3);
}
.nav-backdrop {
  position: fixed;
  inset: 0;
  background: rgba(0, 0, 0, 0.4);
  z-index: 1040;
}
.app-nav-link {
  font-size: 1.15rem;
  padding: 0.85rem 1.25rem;
  color: var(--bs-body-color);
  border-left: 4px solid transparent;
}
.app-nav-link:hover {
  background: var(--bs-tertiary-bg);
}
.app-nav-link.active {
  border-left-color: var(--bs-primary);
  background: var(--bs-primary-bg-subtle);
  color: var(--bs-primary-text-emphasis);
  font-weight: 600;
}
</style>
