<script setup>
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
// The light build: no alternate audio, in-stream subtitles or DRM, none of which the app uses.
import Hls from 'hls.js/dist/hls.light.mjs'
import { TICKS_PER_SECOND, watchApi } from '@/api/watch'
import { usePlayer } from '@/stores/player'
import { useUi } from '@/stores/ui'

// Full-screen player for movies, episodes and live channels. Video always comes through the app's media proxy.
// Plays files directly when the browser can, otherwise HLS (hls.js, or Safari's built-in HLS). Reports progress
// so "continue watching" works, and stops the server's conversion when you leave.
const props = defineProps({ id: { type: String, required: true } })

const route = useRoute()
const router = useRouter()
const ui = useUi()

const video = ref(null)
const info = ref(null)
const error = ref('')
const loading = ref(true)
const chromeVisible = ref(true)
let hls = null
let progressTimer = null
let chromeTimer = null
let started = false

const isLive = computed(() => info.value?.isLive)

function report() {
  const v = video.value
  const i = info.value
  if (!v || !i) return null
  return {
    itemId: i.itemId,
    mediaSourceId: i.mediaSourceId,
    playSessionId: i.playSessionId,
    liveStreamId: i.liveStreamId,
    positionTicks: Math.round((v.currentTime || 0) * TICKS_PER_SECOND),
    isPaused: v.paused,
    playMethod: i.playMethod,
  }
}

async function start() {
  started = false
  error.value = ''
  loading.value = true
  try {
    info.value = await watchApi.play(props.id, route.query.resume)
  } catch (e) {
    error.value = e.message
    loading.value = false
    return
  }
  const i = info.value
  const v = video.value
  const startSeconds = i.startTicks / TICKS_PER_SECOND

  if (i.isHls && Hls.isSupported()) {
    hls = new Hls({ startPosition: startSeconds > 0 ? startSeconds : -1, maxBufferLength: 30 })
    hls.on(Hls.Events.ERROR, (_, data) => {
      if (!data.fatal) return
      if (data.type === Hls.ErrorTypes.MEDIA_ERROR) {
        hls.recoverMediaError()
      } else {
        error.value = isLive.value ? "This channel isn't playing right now. It may be offline." : "The video stopped loading."
        loading.value = false
      }
    })
    hls.loadSource(i.url)
    hls.attachMedia(v)
  } else {
    // Direct files, and HLS on Safari/iOS which plays it natively.
    v.src = i.url
    if (startSeconds > 0) v.addEventListener('loadedmetadata', () => (v.currentTime = startSeconds), { once: true })
  }

  try {
    await v.play()
  } catch {
    // Autoplay may be blocked (e.g. with sound on phones); the controls are there to press play.
  }

  progressTimer = setInterval(() => {
    const r = report()
    if (r && started) watchApi.progress(r).catch(() => {})
    // Watching counts as activity: no screensaver or family-display logout mid-movie.
    if (v && !v.paused) ui.touch()
  }, 10000)
}

function onPlaying() {
  started = true
  loading.value = false
}

function onVideoError() {
  if (hls) return // hls.js reports its own errors
  error.value = "This video can't be played here."
  loading.value = false
}

function showChrome() {
  chromeVisible.value = true
  clearTimeout(chromeTimer)
  chromeTimer = setTimeout(() => {
    if (video.value && !video.value.paused) chromeVisible.value = false
  }, 3000)
}

function back() {
  if (window.history.state?.back) router.back()
  else router.push({ name: 'watch' })
}

function stop(onUnload = false) {
  clearInterval(progressTimer)
  progressTimer = null
  const r = report()
  if (r && info.value) {
    if (onUnload) watchApi.stoppedOnUnload(r)
    else watchApi.stopped(r).catch(() => {})
  }
  info.value = null
  if (hls) {
    hls.destroy()
    hls = null
  }
}

const onPageHide = () => stop(true)

onMounted(() => {
  // Music would play over the video.
  usePlayer().pause()
  window.addEventListener('pagehide', onPageHide)
  showChrome()
  start()
})
onUnmounted(() => {
  window.removeEventListener('pagehide', onPageHide)
  clearTimeout(chromeTimer)
  stop()
})
</script>

<template>
  <div class="player" @pointermove="showChrome" @pointerdown="showChrome">
    <video
      ref="video"
      class="player-video"
      controls
      playsinline
      autoplay
      @playing="onPlaying"
      @waiting="loading = true"
      @canplay="loading = false"
      @error="onVideoError"
      @pause="chromeVisible = true"
    >
      <track v-for="s in info?.subtitles || []" :key="s.url" kind="subtitles" :src="s.url" :srclang="s.language || 'und'" :label="s.label" />
    </video>

    <Transition name="fade">
      <div v-show="chromeVisible || error" class="player-top">
        <button type="button" class="btn btn-lg btn-link text-white" aria-label="Back" @click="back">
          <i class="fa-solid fa-arrow-left" />
        </button>
        <div class="min-w-0 flex-grow-1">
          <div class="fs-5 fw-semibold text-truncate">
            <span v-if="isLive" class="badge text-bg-danger me-2">LIVE</span>{{ info?.title }}
          </div>
          <div v-if="info?.subtitle" class="small opacity-75 text-truncate">{{ info.subtitle }}</div>
        </div>
      </div>
    </Transition>

    <div v-if="loading && !error" class="player-center"><i class="fa-solid fa-spinner fa-spin fa-3x" /></div>
    <div v-if="error" class="player-center flex-column text-center px-3">
      <i class="fa-solid fa-triangle-exclamation fa-2x mb-2" />
      <p class="mb-3">{{ error }}</p>
      <div class="d-flex gap-2">
        <button type="button" class="btn btn-light" @click="stop(), start()"><i class="fa-solid fa-rotate me-2" />Try again</button>
        <button type="button" class="btn btn-outline-light" @click="back">Back</button>
      </div>
    </div>
  </div>
</template>

<style scoped>
.player {
  position: fixed;
  inset: 0;
  background: #000;
  color: #fff;
  z-index: 1050;
}
.player-video {
  width: 100%;
  height: 100%;
  object-fit: contain;
  background: #000;
}
.player-top {
  position: absolute;
  top: 0;
  left: 0;
  right: 0;
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0.5rem 1rem calc(1.5rem) 0.5rem;
  padding-top: max(0.5rem, env(safe-area-inset-top));
  background: linear-gradient(rgba(0, 0, 0, 0.75), transparent);
}
.player-center {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  pointer-events: none;
}
.player-center button {
  pointer-events: auto;
}
.min-w-0 {
  min-width: 0;
}
.fade-enter-active,
.fade-leave-active {
  transition: opacity 0.3s;
}
.fade-enter-from,
.fade-leave-to {
  opacity: 0;
}
</style>
