<script setup>
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import PetSprite from './PetSprite.vue'
import { TRICK_MS, growthScale, tricksAt } from './catalog'

// A strip of grass the pets wander back and forth on: they walk a while, stop to look around,
// sometimes turn back or show off a trick, and do a trick (with hearts) when tapped.
// pets: [{ key, species, skin?, name?, level?, mood?, hungry?, thirsty? }]; a name shows a tag with how the pet is doing.
// A level makes the pet bigger as it grows and limits it to the tricks it has learned.
const props = defineProps({
  pets: { type: Array, required: true },
  mood: { type: String, default: 'happy' },
  size: { type: Number, default: 110 },
  height: { type: Number, default: 170 },
  // No sky and grass, for laying the pets over something else (the screensaver).
  transparent: { type: Boolean, default: false },
  interactive: { type: Boolean, default: true },
})

const info = computed(() => new Map(props.pets.map((p) => [p.key, p])))
const moodOf = (pet) => info.value.get(pet.key)?.mood || props.mood
const levelOf = (pet) => info.value.get(pet.key)?.level
const sizeOf = (pet) => Math.round(petSize.value * growthScale(levelOf(pet)))

// Walking speed in px per second (sad pets go at half speed).
const SPEED = { cat: 55, dog: 70, monkey: 60, fuzzling: 45, dragon: 50, truck: 85, frog: 50, spider: 65, snake: 40 }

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

const rand = (min, max) => min + Math.random() * (max - min)

function measure() {
  width = stage.value?.clientWidth || 0
  petSize.value = Math.round(Math.min(props.size, Math.max(60, width / Math.max(props.pets.length, 6))))
}

// Keeps pets that are already wandering where they are; new ones are spread out so they don't start in a pile.
function sync() {
  measure()
  const span = Math.max(width - petSize.value, 0)
  const existing = new Map(walkers.value.map((w) => [w.key, w]))
  const count = props.pets.length
  walkers.value = props.pets.map((p, i) => existing.get(p.key) || newWalker(p, count > 1 ? (span * i) / (count - 1) : span / 2))
}

function newWalker(p, x) {
  return {
    key: p.key,
    species: p.species,
    x,
    dir: Math.random() < 0.5 ? 1 : -1,
    walking: !reduceMotion && Math.random() < 0.7,
    until: performance.now() + rand(500, 3000),
    hearts: [],
    trick: null,
    trickCount: 0,
  }
}

function tick(now) {
  const dt = Math.min((now - last) / 1000, 0.1)
  last = now
  for (const pet of walkers.value) {
    const max = Math.max(width - sizeOf(pet), 0)
    const slow = moodOf(pet) === 'sad' ? 0.5 : 1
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
      pet.x += pet.dir * (SPEED[pet.species] || 55) * slow * dt
      if (pet.x <= 0 || pet.x >= max) {
        pet.x = Math.min(Math.max(pet.x, 0), max)
        pet.dir = -pet.dir
      }
    }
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
  if (!props.interactive && !force) return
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
defineExpose({ perform })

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

watch(() => props.pets.map((p) => `${p.key}:${p.species}`).join(), sync)
</script>

<template>
  <div ref="stage" class="playground" :class="{ transparent, passive: !interactive }" :style="{ height: `${height}px` }">
    <div
      v-for="(pet, i) in walkers"
      :key="pet.key"
      class="walker"
      :style="{ transform: `translateX(${pet.x}px)`, zIndex: i }"
      @click="pat(pet)"
    >
      <div v-if="info.get(pet.key)?.name" class="tag">
        <span class="text-truncate">{{ info.get(pet.key).name }}</span>
        <i v-if="moodOf(pet) === 'sad'" class="fa-regular fa-face-sad-tear" title="Sad" />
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
[data-bs-theme='dark'] .playground {
  background:
    linear-gradient(to bottom, transparent 62%, #2b8a3e 62%, #237032 100%),
    linear-gradient(to bottom, #1c2c44, #26395a);
}
</style>
