<script setup>
import { computed, onMounted, onUnmounted, watch } from 'vue'
import { RouterView, useRoute, useRouter } from 'vue-router'
import TopBar from '@/components/layout/TopBar.vue'
import AppNav from '@/components/layout/AppNav.vue'
import AuthPromptModal from '@/components/common/AuthPromptModal.vue'
import ScreenSaver from '@/components/screensaver/ScreenSaver.vue'
import AudioPlayer from '@/components/music/AudioPlayer.vue'
import { usePlayer } from '@/stores/player'
import { useSession } from '@/stores/session'
import { useUi } from '@/stores/ui'
import { startRealtime, useRealtime } from '@/composables/useRealtime'

const session = useSession()
const ui = useUi()
const player = usePlayer()
const route = useRoute()
const router = useRouter()

const bare = computed(() => route.meta.bare)

// Track activity for the screensaver and for auto-logout on family displays.
const ACTIVITY_EVENTS = ['pointerdown', 'keydown', 'touchstart', 'wheel']
const onActivity = () => ui.touch()

// On a family display, a personal session ends after a few idle minutes and the screen
// returns to the family view. Unsaved forms postpone this.
let idleTimer
function checkDisplayIdle() {
  if (!session.isDisplayDevice || !session.user || ui.dirtyForms.size > 0) return
  const minutes = session.household?.displaySessionMinutes || 2
  if (Date.now() - ui.lastActivity > minutes * 60000) {
    session.logout().then(() => {
      startRealtime()
      router.push({ name: 'home' })
    })
  }
}

onMounted(() => {
  ACTIVITY_EVENTS.forEach((e) => window.addEventListener(e, onActivity, { passive: true }))
  idleTimer = setInterval(checkDisplayIdle, 15000)
})
onUnmounted(() => {
  ACTIVITY_EVENTS.forEach((e) => window.removeEventListener(e, onActivity))
  clearInterval(idleTimer)
})

// Connect live updates once this browser may read family data.
watch(
  () => session.canRead,
  (can, was) => {
    if (can && !was) startRealtime()
  },
  { immediate: true },
)

useRealtime(['household', 'users'], () => session.load())
</script>

<template>
  <RouterView v-if="bare" />
  <template v-else>
    <TopBar />
    <AppNav />
    <main class="app-main container-fluid py-3 px-2 px-md-3" :class="{ 'with-player': player.active }">
      <RouterView />
    </main>
    <ScreenSaver />
  </template>
  <AuthPromptModal />
  <!-- Outside the router so music keeps playing between pages and apps. -->
  <AudioPlayer />
</template>

<style scoped>
/* Room for the music player bar. */
.app-main.with-player {
  padding-bottom: calc(6rem + env(safe-area-inset-bottom)) !important;
}
</style>
