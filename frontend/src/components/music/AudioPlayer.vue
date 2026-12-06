<script setup>
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { usePlayer } from '@/stores/player'
import { formatDuration } from './format'

// The one <audio> element for the whole hub, plus the player bar shown at the bottom of every page while something
// is queued. Mounted once by App.vue, outside the router, so music keeps playing between pages and apps.
const player = usePlayer()
const route = useRoute()
const audioEl = ref(null)
const failed = ref(false)

onMounted(() => {
  player.attach(audioEl.value)
  window.addEventListener('pagehide', player.stopOnUnload)
})
onUnmounted(() => window.removeEventListener('pagehide', player.stopOnUnload))

// Hidden on full-screen pages (the TV player) and on Now Playing, which has its own controls.
const showBar = computed(() => player.active && !route.meta.bare && route.name !== 'music-now')
const progress = computed(() => (player.duration ? (player.position / player.duration) * 100 : 0))

function seekFromBar(e) {
  if (player.isRadio || !player.duration) return
  const rect = e.currentTarget.getBoundingClientRect()
  player.seek(((e.clientX - rect.left) / rect.width) * player.duration)
}
</script>

<template>
  <audio ref="audioEl" preload="auto" />
  <Transition name="slide">
    <div v-if="showBar" class="player-bar" role="region" aria-label="Music player">
      <div class="bar-progress" :class="{ live: player.isRadio }" @click="seekFromBar">
        <div :style="{ width: player.isRadio ? '100%' : `${progress}%` }" />
      </div>
      <div class="d-flex align-items-center gap-2 gap-md-3 px-2 px-md-3 py-2">
        <RouterLink :to="{ name: 'music-now' }" class="d-flex align-items-center gap-2 min-w-0 flex-grow-1 text-reset text-decoration-none">
          <div class="art">
            <img v-if="player.current.imageUrl && !failed" :src="player.current.imageUrl" alt="" @error="failed = true" @load="failed = false" />
            <i v-else class="fa-solid" :class="player.isRadio ? 'fa-tower-broadcast' : 'fa-music'" />
          </div>
          <div class="min-w-0">
            <div class="fw-semibold text-truncate">
              <span v-if="player.isRadio" class="badge text-bg-danger me-1">LIVE</span>{{ player.current.title }}
            </div>
            <div class="small text-body-secondary text-truncate">
              <span v-if="player.error" class="text-danger">{{ player.error }}</span>
              <template v-else>{{ player.current.artist }}</template>
            </div>
          </div>
        </RouterLink>

        <span v-if="!player.isRadio" class="small text-body-secondary d-none d-lg-inline text-nowrap">
          {{ formatDuration(player.position) }} / {{ formatDuration(player.duration) }}
        </span>
        <button v-if="!player.isRadio" type="button" class="btn btn-link text-body d-none d-sm-inline" aria-label="Previous" @click="player.previous()">
          <i class="fa-solid fa-backward-step fa-lg" />
        </button>
        <button type="button" class="btn btn-primary rounded-circle play-btn" :aria-label="player.playing ? 'Pause' : 'Play'" @click="player.toggle()">
          <i class="fa-solid" :class="player.loading && player.playing ? 'fa-spinner fa-spin' : player.playing ? 'fa-pause' : 'fa-play'" />
        </button>
        <button v-if="!player.isRadio" type="button" class="btn btn-link text-body" :disabled="!player.hasNext" aria-label="Next" @click="player.next()">
          <i class="fa-solid fa-forward-step fa-lg" />
        </button>
        <button type="button" class="btn btn-link text-body-secondary d-none d-md-inline" aria-label="Stop and close the player" title="Close" @click="player.close()">
          <i class="fa-solid fa-xmark" />
        </button>
      </div>
    </div>
  </Transition>
</template>

<style scoped>
.player-bar {
  position: fixed;
  left: 0;
  right: 0;
  bottom: 0;
  z-index: 1030;
  background: var(--bs-body-bg);
  border-top: 2px solid var(--fo-ink);
  box-shadow: 0 -4px 18px rgba(0, 0, 0, 0.12);
  padding-bottom: env(safe-area-inset-bottom);
}
.bar-progress {
  height: 5px;
  background: var(--bs-secondary-bg);
  cursor: pointer;
}
.bar-progress > div {
  height: 100%;
  background: var(--bs-primary);
  transition: width 0.25s linear;
}
.bar-progress.live {
  cursor: default;
}
.bar-progress.live > div {
  background: var(--bs-danger);
  opacity: 0.6;
}
.art {
  width: 48px;
  height: 48px;
  flex: 0 0 auto;
  border-radius: 0.4rem;
  overflow: hidden;
  background: var(--bs-tertiary-bg);
  display: flex;
  align-items: center;
  justify-content: center;
  color: var(--bs-secondary-color);
}
.art img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}
.play-btn {
  width: 46px;
  height: 46px;
  flex: 0 0 auto;
}
.min-w-0 {
  min-width: 0;
}
.slide-enter-active,
.slide-leave-active {
  transition: transform 0.25s ease;
}
.slide-enter-from,
.slide-leave-to {
  transform: translateY(100%);
}
</style>
