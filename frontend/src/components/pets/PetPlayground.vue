<script setup>
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import PetDecoration from './PetDecoration.vue'
import PetScenery from './PetScenery.vue'
import PetSprite from './PetSprite.vue'
import { TRICK_MS, growthScale, tricksAt } from './catalog'

// A strip of grass the pets wander back and forth on: they walk a while, stop to look around,
// sometimes turn back or show off a trick, and do a trick (with hearts) when tapped.
// pets: [{ key, species, skin?, name?, owner?, level?, mood?, verySad?, hungry?, thirsty? }]; a name shows a tag
// with how the pet is doing. A level makes the pet bigger as it grows and limits it to the tricks it has learned.
//
// With rotate (a number), at most that many pets are out at once and they take turns: one walks in from an edge,
// wanders for 20-40 seconds and walks off the other side, then the next comes in. Turns go round the owners fairly,
// shuffled each round, and sad pets get an extra turn.
const props = defineProps({
  pets: { type: Array, required: true },
  mood: { type: String, default: 'happy' },
  size: { type: Number, default: 110 },
  height: { type: Number, default: 170 },
  // No sky and grass, for laying the pets over something else (the screensaver).
  transparent: { type: Boolean, default: false },
  interactive: { type: Boolean, default: true },
  // A habitat background id ('auto', 'sunny', ...); without one it's a plain sky and grass.
  background: { type: String, default: null },
  // Placed decorations: [{ id, itemId, x (0-100 %), lane ('back' | 'front'), flipped }]
  decorations: { type: Array, default: () => [] },
  rotate: { type: Number, default: 0 },
})

const info = computed(() => new Map(props.pets.map((p) => [p.key, p])))
const moodOf = (pet) => info.value.get(pet.key)?.mood || props.mood
const levelOf = (pet) => info.value.get(pet.key)?.level
const sizeOf = (pet) => Math.round(petSize.value * growthScale(levelOf(pet)))

// Walking speed in px per second (sad pets go at half speed).
const SPEED = { cat: 55, dog: 70, monkey: 60, fuzzling: 45, dragon: 50, truck: 85, frog: 50, spider: 65, snake: 40 }
const STAY_MS = [20_000, 40_000]
const GAP_MS = 2000

const stage = ref(null)
const walkers = ref([])
// Shrink the pets on narrow screens (phones) so they aren't shoulder to shoulder.
const petSize = ref(props.size)
const reduceMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
let width = 0
let frame = 0
let last = 0
let heartId = 0
let resizeObserver
let queue = []
let nextSpawnAt = 0

const rand = (min, max) => min + Math.random() * (max - min)
const shuffle = (list) => {
  const a = [...list]
  for (let i = a.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1))
    ;[a[i], a[j]] = [a[j], a[i]]
  }
  return a
}

/** Taking turns only matters when there are more pets than room. */
const rotating = computed(() => props.rotate > 0 && props.pets.length > props.rotate)
const onScreenCount = computed(() => (rotating.value ? props.rotate : props.pets.length))

// Decorations scale with the pets but the tallest (trees, about 1.9x a pet) must still fit under the sky.
const decoSize = computed(() => Math.round(Math.min(petSize.value, (props.height - 30) / 1.9)))
const backDecorations = computed(() => props.decorations.filter((d) => d.lane !== 'front'))
const frontDecorations = computed(() => props.decorations.filter((d) => d.lane === 'front'))

function measure() {
  width = stage.value?.clientWidth || 0
  petSize.value = Math.round(Math.min(props.size, Math.max(60, width / Math.max(onScreenCount.value, 6))))
}

/** One round of turns: owners take turns (in a shuffled order), each owner's pets shuffled; sad pets go twice. */
function buildRound() {
  const byOwner = new Map()
  for (const p of shuffle(props.pets)) {
    const owner = p.owner ?? p.key
    if (!byOwner.has(owner)) byOwner.set(owner, [])
    byOwner.get(owner).push(p.key)
  }
  const lines = shuffle([...byOwner.values()])
  const round = []
  for (let i = 0; lines.some((l) => i < l.length); i++) for (const l of lines) if (i < l.length) round.push(l[i])
  const extra = shuffle(props.pets.filter((p) => p.mood === 'sad').map((p) => p.key))
  return [...round, ...extra]
}

function nextKey() {
  const out = new Set(walkers.value.map((w) => w.key))
  for (let tries = 0; tries < 2; tries++) {
    while (queue.length) {
      const key = queue.shift()
      if (info.value.has(key) && !out.has(key)) return key
    }
    queue = buildRound()
  }
  return null
}

// Keeps pets that are already wandering where they are; new ones are spread out so they don't start in a pile.
function sync() {
  measure()
  const span = Math.max(width - petSize.value, 0)
  if (!rotating.value) {
    const existing = new Map(walkers.value.map((w) => [w.key, w]))
    const count = props.pets.length
    walkers.value = props.pets.map((p, i) => {
      const w = existing.get(p.key)
      if (w) w.phase = 'stay'
      return w || newWalker(p, count > 1 ? (span * i) / (count - 1) : span / 2)
    })
    return
  }
  walkers.value = walkers.value.filter((w) => info.value.has(w.key))
  if (!walkers.value.length) {
    // Start with a full screen (rather than an empty one), leaving at different times.
    queue = buildRound()
    const count = onScreenCount.value
    for (let i = 0; i < count; i++) {
      const key = nextKey()
      if (!key) break
      const w = newWalker(info.value.get(key), count > 1 ? (span * i) / (count - 1) : span / 2)
      w.leaveAt = performance.now() + rand(8000, STAY_MS[1])
      walkers.value.push(w)
    }
  }
  for (const w of walkers.value.slice(onScreenCount.value)) w.leaveAt = 0
}

function newWalker(p, x) {
  return {
    key: p.key,
    species: p.species,
    x,
    dir: Math.random() < 0.5 ? 1 : -1,
    walking: !reduceMotion && Math.random() < 0.7,
    until: performance.now() + rand(500, 3000),
    phase: 'stay', // 'enter' | 'stay' | 'exit'
    leaveAt: Infinity,
    hearts: [],
    trick: null,
    trickCount: 0,
  }
}

/** Brings the next pet in from a random edge. */
function spawn(now) {
  const key = nextKey()
  if (!key) return
  const fromLeft = Math.random() < 0.5
  const w = newWalker(info.value.get(key), 0)
  const size = sizeOf(w)
  Object.assign(w, { x: fromLeft ? -size : width, dir: fromLeft ? 1 : -1, walking: true, phase: 'enter', until: Infinity })
  walkers.value.push(w)
  nextSpawnAt = now + GAP_MS
}

function tick(now) {
  const dt = Math.min((now - last) / 1000, 0.1)
  last = now
  for (const pet of walkers.value) {
    const size = sizeOf(pet)
    const max = Math.max(width - size, 0)
    const speed = (SPEED[pet.species] || 55) * (moodOf(pet) === 'sad' ? 0.5 : 1)

    if (pet.phase === 'enter') {
      pet.x += pet.dir * speed * dt
      if (pet.x >= 0 && pet.x <= max) {
        Object.assign(pet, { phase: 'stay', leaveAt: now + rand(...STAY_MS), until: now + rand(1500, 4000) })
      }
      continue
    }
    if (pet.phase === 'exit') {
      pet.x += pet.dir * speed * dt
      continue
    }

    if (now >= pet.leaveAt && !pet.trick) {
      // Walk off the side it's facing away from the middle.
      Object.assign(pet, { phase: 'exit', walking: true, dir: pet.x + size / 2 < width / 2 ? -1 : 1 })
      continue
    }
    if (now >= pet.until) {
      if (pet.walking) {
        // Stop for a look around, and sometimes show off.
        pet.walking = false
        pet.until = now + rand(1000, 3500)
        if (Math.random() < 0.3) doTrick(pet)
      } else {
        pet.walking = true
        if (Math.random() < 0.35) pet.dir = -pet.dir
        pet.until = now + rand(2500, 7000)
      }
    }
    if (pet.walking) {
      pet.x += pet.dir * speed * dt
      if (pet.x <= 0 || pet.x >= max) {
        pet.x = Math.min(Math.max(pet.x, 0), max)
        pet.dir = -pet.dir
      }
    }
  }

  if (rotating.value) {
    const gone = walkers.value.filter((w) => w.phase === 'exit' && (w.x < -sizeOf(w) - 10 || w.x > width + 10))
    if (gone.length) {
      walkers.value = walkers.value.filter((w) => !gone.includes(w))
      nextSpawnAt = Math.max(nextSpawnAt, now + GAP_MS)
    }
    if (walkers.value.length < onScreenCount.value && now >= nextSpawnAt) spawn(now)
  }
  frame = requestAnimationFrame(tick)
}

function doTrick(pet) {
  const tricks = tricksAt(pet.species, levelOf(pet))
  if (!tricks.length || pet.trick) return
  pet.trick = tricks[Math.floor(Math.random() * tricks.length)].id
  pet.trickCount++
  pet.until = Math.max(pet.until, performance.now() + TRICK_MS + 300)
  setTimeout(() => (pet.trick = null), TRICK_MS)
}

function pat(pet, force = false) {
  if ((!props.interactive && !force) || pet.phase !== 'stay') return
  pet.walking = false
  pet.until = performance.now() + 1800
  doTrick(pet)
  const id = ++heartId
  pet.hearts.push(id)
  setTimeout(() => (pet.hearts = pet.hearts.filter((h) => h !== id)), 1200)
}

/** Makes one pet stop and do a trick with hearts (the Play button). */
function perform(key) {
  const pet = walkers.value.find((w) => w.key === key)
  if (pet) {
    pet.trick = null
    pat(pet, true)
  }
}
defineExpose({ perform, decoSize })

onMounted(() => {
  sync()
  resizeObserver = new ResizeObserver(measure)
  resizeObserver.observe(stage.value)
  if (!reduceMotion) {
    last = performance.now()
    frame = requestAnimationFrame(tick)
  }
})

onBeforeUnmount(() => {
  cancelAnimationFrame(frame)
  resizeObserver?.disconnect()
})

watch(() => `${props.rotate}|` + props.pets.map((p) => `${p.key}:${p.species}`).join(), sync)
</script>

<template>
  <div
    ref="stage"
    class="playground"
    :class="{ transparent, passive: !interactive, scenic: background && !transparent }"
    :style="{ height: `${height}px` }"
  >
    <PetScenery v-if="background && !transparent" :background="background" />
    <div
      v-for="d in backDecorations"
      :key="d.id"
      class="deco-slot back"
      :style="{ left: `${d.x}%` }"
    >
      <PetDecoration :item="d.itemId" :size="decoSize" :flipped="d.flipped" />
    </div>
    <div
      v-for="(pet, i) in walkers"
      :key="pet.key"
      class="walker"
      :style="{ transform: `translateX(${pet.x}px)`, zIndex: i + 2 }"
      @click="pat(pet)"
    >
      <div v-if="info.get(pet.key)?.name" class="tag">
        <span class="text-truncate">{{ info.get(pet.key).name }}</span>
        <i v-if="info.get(pet.key).verySad" class="fa-solid fa-face-sad-cry text-danger" title="Very sad" />
        <i v-else-if="moodOf(pet) === 'sad'" class="fa-regular fa-face-sad-tear" title="Sad" />
        <i v-else class="fa-solid fa-heart text-danger" title="Happy" />
        <i v-if="info.get(pet.key).hungry" class="fa-solid fa-bowl-food" title="Hungry" />
        <i v-if="info.get(pet.key).thirsty" class="fa-solid fa-droplet text-info" title="Thirsty" />
      </div>
      <PetSprite
        :key="pet.trickCount"
        :species="pet.species"
        :skin="info.get(pet.key)?.skin"
        :walking="pet.walking"
        :trick="pet.trick"
        :flip="pet.dir < 0"
        :mood="moodOf(pet)"
        :size="sizeOf(pet)"
      />
      <i v-for="h in pet.hearts" :key="h" class="fa-solid fa-heart heart" />
    </div>
    <div
      v-for="d in frontDecorations"
      :key="d.id"
      class="deco-slot front"
      :style="{ left: `${d.x}%` }"
    >
      <PetDecoration :item="d.itemId" :size="decoSize" :flipped="d.flipped" />
    </div>
    <slot />
  </div>
</template>

<style scoped>
.playground {
  position: relative;
  overflow: hidden;
  border-radius: 0.75rem;
  background:
    linear-gradient(to bottom, transparent 62%, #8ce99a 62%, #69db7c 100%),
    linear-gradient(to bottom, #d0ebff, #e7f5ff);
}
.playground.scenic {
  background: none;
}
.playground.transparent {
  background: none !important;
}
.walker {
  position: absolute;
  left: 0;
  bottom: 6px;
  cursor: pointer;
  -webkit-tap-highlight-color: transparent;
}
.passive .walker {
  cursor: default;
  pointer-events: none;
}
/* Decorations stand on the ground: the back lane a little further up (further away), the front lane over the pets. */
.deco-slot {
  position: absolute;
  transform: translateX(-50%);
  pointer-events: none;
}
.deco-slot.back {
  bottom: 22px;
  z-index: 1;
}
.deco-slot.front {
  bottom: 0;
  z-index: 1000;
}
/* Name tag floating above the pet. */
.tag {
  position: absolute;
  left: 50%;
  bottom: 100%;
  transform: translateX(-50%);
  display: flex;
  align-items: center;
  gap: 0.3em;
  max-width: 160px;
  padding: 0.1em 0.55em;
  border-radius: 999px;
  background: rgba(255, 255, 255, 0.92);
  color: #212529;
  font-size: 0.8rem;
  font-weight: 600;
  white-space: nowrap;
  box-shadow: 0 1px 3px rgba(0, 0, 0, 0.25);
}
.heart {
  position: absolute;
  left: 50%;
  top: 10%;
  color: #f06595;
  font-size: 1.3rem;
  pointer-events: none;
  animation: float-up 1.2s ease-out forwards;
}
@keyframes float-up {
  from {
    opacity: 1;
    transform: translate(-50%, 0) scale(0.6);
  }
  to {
    opacity: 0;
    transform: translate(-50%, -50px) scale(1.2);
  }
}
[data-bs-theme='dark'] .playground:not(.scenic) {
  background:
    linear-gradient(to bottom, transparent 62%, #2b8a3e 62%, #237032 100%),
    linear-gradient(to bottom, #1c2c44, #26395a);
}
</style>
