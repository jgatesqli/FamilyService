<script setup>
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import NightModeOverlay from './NightModeOverlay.vue'
import PetPlayground from '@/components/pets/PetPlayground.vue'
import { isWithinWindow, startRequest } from './useScreensaver'
import { weatherIcon } from './weatherIcon'
import { photoUrl } from '@/api/photos'
import { usePets } from '@/stores/pets'
import { usePlayer } from '@/stores/player'
import { useSession } from '@/stores/session'
import { useUi } from '@/stores/ui'
import { useRealtime } from '@/composables/useRealtime'

/**
 * Photo slideshow + clock shown after inactivity on family displays (never automatically on personal
 * devices; there it only runs when started from the Photos page). Waits while a dialog is open or a
 * form has unsaved changes. Also renders the night-mode dimming overlay.
 */
const session = useSession()
const ui = useUi()
const router = useRouter()
const pets = usePets()
const player = usePlayer()

const active = ref(false)
const manual = ref(false)
const exiting = ref(false)
const photos = ref([])
const index = ref(0)
const weather = ref(null)
const now = ref(new Date())

const household = computed(() => session.household || {})
const slideSeconds = computed(() => Math.max(3, household.value.screensaverSlideSeconds || 10))

const isNight = computed(
  () =>
    session.isDisplayDevice &&
    household.value.nightModeEnabled &&
    isWithinWindow(now.value, household.value.nightModeStart, household.value.nightModeEnd),
)

const autoEnabled = computed(() => session.isDisplayDevice && (household.value.screensaverMinutes || 0) > 0)
const recentlyActive = computed(() => now.value.getTime() - ui.lastActivity < 60000)

// Clock-only at night or when there are no photos.
const showPhotos = computed(() => !isNight.value && photos.value.length > 0)
const current = computed(() => (showPhotos.value ? photos.value[index.value % photos.value.length] : null))

const time = computed(() => now.value.toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' }))
const date = computed(() => now.value.toLocaleDateString(undefined, { weekday: 'long', month: 'long', day: 'numeric' }))

// Move the clock-only screen slowly so nothing burns into the display.
const drift = computed(() => {
  const m = now.value.getHours() * 60 + now.value.getMinutes()
  return { transform: `translate(${Math.sin(m / 7) * 12}vw, ${Math.cos(m / 5) * 10}vh)` }
})

const weatherText = computed(() => {
  const w = weather.value
  if (!w || !w.current || !['ok', 'stale'].includes(w.status)) return null
  const unit = String(w.unit || '').toUpperCase().startsWith('C') ? 'C' : 'F'
  return {
    temp: `${Math.round(w.current.temperature)}°${unit}`,
    description: w.current.description || '',
    icon: weatherIcon(w.current.weatherCode, w.current.isDay !== false),
  }
})

// The screensaver fetches with plain fetch() so a failure never pops a login prompt.
async function fetchJson(url) {
  const res = await fetch(url, { credentials: 'same-origin', headers: { Accept: 'application/json' } })
  if (!res.ok) throw new Error(String(res.status))
  return res.json()
}

async function loadPhotos() {
  try {
    photos.value = await fetchJson('/api/photos/screensaver')
    index.value = 0
    preload(1)
  } catch {
    photos.value = []
  }
}

// The family's pets walk along the bottom of the screen (not at night).
const showPets = computed(() => !isNight.value && pets.walkers.length > 0)
async function loadPets() {
  try {
    pets.$patch(await fetchJson('/api/pets'))
  } catch {
    /* keep what we had */
  }
}

async function loadWeather() {
  try {
    weather.value = await fetchJson('/api/weather')
  } catch {
    weather.value = null
  }
}

function preload(offset) {
  if (!photos.value.length) return
  const next = photos.value[(index.value + offset) % photos.value.length]
  if (next) new Image().src = photoUrl(next.id)
}

let slideTimer
let weatherTimer
let exitTimer

function startSlides() {
  clearInterval(slideTimer)
  slideTimer = setInterval(() => {
    if (!photos.value.length) return
    index.value = (index.value + 1) % photos.value.length
    preload(1)
  }, slideSeconds.value * 1000)
}

function activate(isManual) {
  if (active.value) return
  manual.value = isManual
  exiting.value = false
  active.value = true
  ui.screensaverActive = true
  loadPhotos()
  loadPets()
  loadWeather()
  weatherTimer = setInterval(loadWeather, 10 * 60000)
  startSlides()
  document.addEventListener('keydown', onKey, true)
}

function deactivate() {
  if (!active.value) return
  clearInterval(slideTimer)
  clearInterval(weatherTimer)
  clearTimeout(exitTimer)
  document.removeEventListener('keydown', onKey, true)
  active.value = false
  exiting.value = false
  ui.screensaverActive = false
  ui.touch()
  if (!manual.value && router.currentRoute.value.name !== 'home') router.push({ name: 'home' })
}

// The touch that wakes the screen must not "click" whatever is underneath. The overlay swallows the
// pointerdown and stays mounted until the matching click arrives (or briefly, for long presses).
function beginExit() {
  if (exiting.value) return
  exiting.value = true
  exitTimer = setTimeout(deactivate, 500)
}

function onKey(e) {
  e.preventDefault()
  e.stopPropagation()
  deactivate()
}

watch(slideSeconds, () => active.value && startSlides())
watch(startRequest, () => activate(true))

let tick
onMounted(() => {
  tick = setInterval(() => {
    now.value = new Date()
    const minutes = household.value.screensaverMinutes || 0
    if (
      !active.value &&
      autoEnabled.value &&
      document.visibilityState === 'visible' &&
      ui.canStartScreensaver &&
      Date.now() - ui.lastActivity >= minutes * 60000
    )
      activate(false)
  }, 5000)
})

onUnmounted(() => {
  clearInterval(tick)
  deactivate()
})

useRealtime('photos', () => active.value && loadPhotos())
useRealtime('pets', () => active.value && loadPets())
</script>

<template>
  <Teleport to="body">
    <NightModeOverlay v-if="isNight && !active" :recently-active="recentlyActive" />

    <Transition name="ss">
      <div
        v-if="active"
        class="screensaver"
        :class="{ exiting, night: isNight }"
        role="dialog"
        aria-label="Screensaver — touch to return"
        @pointerdown.prevent.stop="beginExit"
        @click.prevent.stop="deactivate"
        @wheel.prevent.stop="beginExit"
        @contextmenu.prevent
      >
        <!-- Music keeps playing under the screensaver; show what it is. -->
        <div v-if="player.active && player.playing" class="ss-now-playing">
          <i class="fa-solid me-2" :class="player.isRadio ? 'fa-tower-broadcast' : 'fa-music'" />
          <span class="fw-semibold">{{ player.current.title }}</span>
          <span v-if="player.current.artist" class="opacity-75"> · {{ player.current.artist }}</span>
        </div>

        <!-- Photo slideshow -->
        <template v-if="current">
          <TransitionGroup name="slide">
            <div :key="current.id + '-' + index" class="slide">
              <div class="slide-bg" :style="{ backgroundImage: `url(${photoUrl(current.id)})` }" />
              <img
                class="slide-img"
                :class="index % 2 ? 'kb-left' : 'kb-right'"
                :style="{ animationDuration: slideSeconds + 2 + 's' }"
                :src="photoUrl(current.id)"
                alt=""
                draggable="false"
              />
            </div>
          </TransitionGroup>
          <div class="overlay-bar" :class="{ 'with-pets': showPets }">
            <div>
              <div class="ss-time">{{ time }}</div>
              <div class="ss-date">{{ date }}</div>
            </div>
            <div v-if="current.caption" class="ss-caption d-none d-md-block">{{ current.caption }}</div>
            <div v-if="weatherText" class="ss-weather text-end">
              <i class="fa-solid" :class="weatherText.icon" />
              <span class="ms-2">{{ weatherText.temp }}</span>
              <div class="ss-date">{{ weatherText.description }}</div>
            </div>
          </div>
        </template>

        <div v-if="showPets" class="ss-pets" :class="{ plain: !current }">
          <PetPlayground :pets="pets.walkers" transparent :interactive="false" :size="130" :height="210" :rotate="3" />
        </div>

        <!-- Clock only (night, or no photos yet) -->
        <div v-else class="clock-only">
          <div class="text-center" :style="drift">
            <div class="ss-time big">{{ time }}</div>
            <div class="ss-date big">{{ date }}</div>
            <div v-if="weatherText" class="ss-weather mt-3">
              <i class="fa-solid" :class="weatherText.icon" />
              <span class="ms-2">{{ weatherText.temp }}</span>
              <span class="ms-3 ss-date">{{ weatherText.description }}</span>
            </div>
          </div>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<style scoped>
.screensaver {
  position: fixed;
  inset: 0;
  z-index: 2000;
  background: #000;
  color: #fff;
  overflow: hidden;
  cursor: none;
  user-select: none;
  touch-action: none;
  transition: opacity 0.4s ease;
}
.screensaver.exiting {
  opacity: 0;
}
.slide {
  position: absolute;
  inset: 0;
}
.slide-bg {
  position: absolute;
  inset: -40px;
  background-size: cover;
  background-position: center;
  filter: blur(36px) brightness(0.45);
}
.slide-img {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  object-fit: contain;
  animation-timing-function: linear;
  animation-fill-mode: forwards;
}
/* Slow Ken Burns zoom, alternating direction. */
.kb-right {
  animation-name: kb-right;
}
.kb-left {
  animation-name: kb-left;
}
@keyframes kb-right {
  from {
    transform: scale(1) translate(0, 0);
  }
  to {
    transform: scale(1.08) translate(1.5%, 1%);
  }
}
@keyframes kb-left {
  from {
    transform: scale(1.08) translate(-1.5%, -1%);
  }
  to {
    transform: scale(1) translate(0, 0);
  }
}
.slide-enter-active,
.slide-leave-active {
  transition: opacity 1.6s ease;
}
.slide-enter-from,
.slide-leave-to {
  opacity: 0;
}
.overlay-bar {
  position: absolute;
  left: 0;
  right: 0;
  bottom: 0;
  display: flex;
  justify-content: space-between;
  align-items: flex-end;
  gap: 2rem;
  padding: 3rem 3rem 2.5rem;
  background: linear-gradient(transparent, rgba(0, 0, 0, 0.65));
  text-shadow: 0 2px 8px rgba(0, 0, 0, 0.6);
}
/* Pets get the bottom strip; the time and weather sit just above them. */
.overlay-bar.with-pets {
  bottom: 200px;
  padding-bottom: 0.5rem;
}
.ss-pets {
  position: absolute;
  left: 0;
  right: 0;
  bottom: 0;
  z-index: 1;
  padding: 0 1rem;
  /* Continues the overlay bar's gradient (which ends at 0.65) so there's no visible band. */
  background: rgba(0, 0, 0, 0.65);
  pointer-events: none;
}
/* Over the clock-only screen there's no photo to darken. */
.ss-pets.plain {
  background: none;
}
.ss-time {
  font-size: clamp(2.5rem, 7vw, 6rem);
  font-weight: 200;
  line-height: 1;
}
.ss-time.big {
  font-size: clamp(4rem, 14vw, 11rem);
}
.ss-date {
  font-size: clamp(1rem, 2vw, 1.6rem);
  opacity: 0.85;
}
.ss-date.big {
  font-size: clamp(1.25rem, 3vw, 2.4rem);
}
.ss-weather {
  font-size: clamp(1.5rem, 3.5vw, 3rem);
  font-weight: 300;
}
.ss-now-playing {
  position: absolute;
  top: max(1.25rem, env(safe-area-inset-top));
  left: 1.5rem;
  z-index: 3;
  max-width: calc(100% - 3rem);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  padding: 0.5rem 1rem;
  border-radius: 999px;
  background: rgba(0, 0, 0, 0.45);
  color: #fff;
  font-size: clamp(1rem, 1.8vw, 1.4rem);
}
.ss-caption {
  flex: 1;
  text-align: center;
  font-size: clamp(1rem, 1.8vw, 1.5rem);
  opacity: 0.9;
}
.clock-only {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  background: radial-gradient(circle at 30% 20%, #1d2b44, #05070b 70%);
}
.screensaver.night .clock-only {
  background: #000;
  color: #8a8f98;
}
.ss-enter-active,
.ss-leave-active {
  transition: opacity 0.8s ease;
}
.ss-enter-from,
.ss-leave-to {
  opacity: 0;
}
@media (prefers-reduced-motion: reduce) {
  .slide-img {
    animation: none;
  }
}
</style>
