<script setup>
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import WeatherBadge from '@/components/weather/WeatherBadge.vue'
import AppSwitcher from '@/components/layout/AppSwitcher.vue'
import { useSession } from '@/stores/session'
import { useUi } from '@/stores/ui'
import { useAuthPrompt } from '@/stores/authPrompt'
import { startRealtime } from '@/composables/useRealtime'
import { appOf } from '@/apps'

const session = useSession()
const ui = useUi()
const prompt = useAuthPrompt()
const route = useRoute()
const router = useRouter()

const now = ref(new Date())
let timer
onMounted(() => (timer = setInterval(() => (now.value = new Date()), 15000)))
onUnmounted(() => clearInterval(timer))

const time = computed(() => now.value.toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' }))
const date = computed(() => now.value.toLocaleDateString(undefined, { weekday: 'long', month: 'long', day: 'numeric' }))
// "the gates family - Planner"; the page name moves to the second line with the date.
const app = computed(() => appOf(route))
const title = computed(() => `${session.householdName || 'Family Organizer'} - ${app.value.name}`)
const subtitle = computed(() => [route.meta.title, date.value].filter(Boolean).join(' · '))

const menuOpen = ref(false)

async function logout() {
  menuOpen.value = false
  await session.logout()
  startRealtime()
  if (!session.canRead) router.push({ name: 'login' })
  else router.push({ name: 'home' })
}

function login() {
  prompt.request('login')
}
</script>

<template>
  <header class="top-bar d-flex align-items-center gap-2 px-2 px-md-3">
    <button type="button" class="btn btn-lg btn-link text-body" aria-label="Open menu" @click="ui.navOpen = true">
      <i class="fa-solid fa-bars" />
    </button>
    <AppSwitcher />
    <div class="flex-grow-1 min-w-0">
      <div class="fw-semibold fs-5 text-truncate lh-sm">{{ title }}</div>
      <div class="small text-body-secondary d-none d-sm-block text-truncate">{{ subtitle }}</div>
    </div>
    <div class="fs-4 fw-light me-2 d-none d-md-block">{{ time }}</div>
    <WeatherBadge class="me-2 d-none d-sm-flex" />

    <div v-if="session.user" class="position-relative">
      <button type="button" class="btn btn-link text-body text-decoration-none d-flex align-items-center gap-2 p-1" @click="menuOpen = !menuOpen">
        <MemberAvatar :member="session.user" :size="40" />
        <span class="d-none d-lg-inline fw-semibold">{{ session.user.name }}</span>
      </button>
      <div v-if="menuOpen" class="dropdown-menu dropdown-menu-end show user-menu shadow">
        <RouterLink class="dropdown-item py-2" :to="{ name: 'chores', query: { view: 'mine' } }" @click="menuOpen = false">
          <i class="fa-solid fa-broom fa-fw me-2" />My chores
        </RouterLink>
        <RouterLink class="dropdown-item py-2" :to="{ name: 'settings' }" @click="menuOpen = false">
          <i class="fa-solid fa-key fa-fw me-2" />Change PIN
        </RouterLink>
        <hr class="dropdown-divider" />
        <button type="button" class="dropdown-item py-2" @click="logout"><i class="fa-solid fa-right-from-bracket fa-fw me-2" />Log out</button>
      </div>
      <div v-if="menuOpen" class="menu-catcher" @click="menuOpen = false" />
    </div>
    <button v-else type="button" class="btn btn-primary" @click="login"><i class="fa-solid fa-user me-1" /> Log in</button>
  </header>
</template>

<style scoped>
.top-bar {
  min-height: 64px;
  border-bottom: 1px solid var(--bs-border-color);
  background: var(--bs-body-bg);
  position: sticky;
  top: 0;
  z-index: 1020;
  padding-top: env(safe-area-inset-top);
}
.min-w-0 {
  min-width: 0;
}
.user-menu {
  position: absolute;
  right: 0;
  top: 100%;
  z-index: 1030;
  min-width: 200px;
}
.menu-catcher {
  position: fixed;
  inset: 0;
  z-index: 1025;
}
</style>
