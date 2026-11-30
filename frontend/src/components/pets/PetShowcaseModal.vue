<script setup>
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import PetSprite from './PetSprite.vue'
import { TRICKS, TRICK_MS } from './catalog'
import { SKINS } from './skins'

// Shows off one store pet: it performs its tricks one after another (tap a trick to see it now), can walk
// in place, and can be tried in its other colors. Adopting happens from here or from the card.
const props = defineProps({
  modelValue: { type: Boolean, default: false },
  pet: { type: Object, default: null }, // a STORE_PETS entry
  prices: { type: Object, default: () => ({}) },
  blockedReason: { type: String, default: '' },
})
const emit = defineEmits(['update:modelValue', 'adopt'])

const skin = ref(null)
const tricks = computed(() => (props.pet && TRICKS[props.pet.species]) || [])
const skins = computed(() => (props.pet && SKINS[props.pet.species]) || [])
const skinName = computed(() => skins.value.find((s) => s.id === skin.value)?.name || props.pet?.name)
const index = ref(-1)
const playing = ref(null)
const playCount = ref(0)
const walking = ref(false)
const reduceMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
let timer

function play(i) {
  clearTimeout(timer)
  walking.value = false
  index.value = i
  playing.value = tricks.value[i].id
  playCount.value++ // remounts the sprite so the animation starts over
  timer = setTimeout(() => {
    playing.value = null
    if (!reduceMotion) timer = setTimeout(() => play((index.value + 1) % tricks.value.length), 1200)
  }, TRICK_MS)
}

function toggleWalk() {
  clearTimeout(timer)
  playing.value = null
  index.value = -1
  walking.value = !walking.value
}

function stop() {
  clearTimeout(timer)
  playing.value = null
  index.value = -1
  walking.value = false
}

watch(
  () => props.modelValue && props.pet,
  (pet) => {
    stop()
    if (!pet) return
    skin.value = pet.skin
    if (!reduceMotion && tricks.value.length) timer = setTimeout(() => play(0), 500)
  },
)
onBeforeUnmount(stop)
</script>

<template>
  <AppModal :model-value="modelValue" :title="skinName || ''" @update:model-value="emit('update:modelValue', $event)">
    <template v-if="pet">
      <div class="stage">
        <PetSprite :key="playCount" :species="pet.species" :skin="skin" :trick="playing" :walking="walking" :size="220" />
        <div class="stage-caption" :class="{ blank: !playing && !walking }">
          <template v-if="playing">{{ tricks[index].name }} <span class="opacity-75">· learned at Lv {{ tricks[index].level }}</span></template>
          <template v-else-if="walking">Out for a walk</template>
        </div>
      </div>

      <p class="text-body-secondary mt-3 mb-2">{{ pet.blurb }}</p>

      <div class="fw-semibold small mb-1">Tricks</div>
      <div class="d-flex flex-wrap gap-2 mb-3">
        <button
          v-for="(t, i) in tricks"
          :key="t.id"
          type="button"
          class="btn btn-sm"
          :class="index === i && playing ? 'btn-primary' : 'btn-outline-secondary'"
          @click="play(i)"
        >
          {{ t.name }} <span class="level">Lv {{ t.level }}</span>
        </button>
        <button type="button" class="btn btn-sm" :class="walking ? 'btn-primary' : 'btn-outline-secondary'" @click="toggleWalk">
          <i class="fa-solid fa-shoe-prints me-1" />Walk
        </button>
      </div>

      <div v-if="skins.length > 1">
        <div class="fw-semibold small mb-1">Colors</div>
        <div class="d-flex flex-wrap gap-2">
          <button
            v-for="s in skins"
            :key="s.id"
            type="button"
            class="btn skin-option"
            :class="{ active: s.id === skin }"
            :title="s.name"
            @click="skin = s.id"
          >
            <PetSprite :species="pet.species" :skin="s.id" :size="64" />
            <span class="small">{{ s.name }}</span>
          </button>
        </div>
      </div>
    </template>
    <template #footer>
      <span class="price me-auto"><i class="fa-solid fa-coins me-1" />{{ pet ? (prices[pet.species] ?? '—') : '' }}</span>
      <span v-if="blockedReason" class="small text-body-secondary">{{ blockedReason }}</span>
      <button
        v-else
        type="button"
        class="btn btn-primary"
        :disabled="!pet || prices[pet.species] == null"
        @click="emit('adopt', { ...pet, skin, skinName })"
      >
        Adopt {{ skinName }}
      </button>
    </template>
  </AppModal>
</template>

<style scoped>
.stage {
  display: flex;
  flex-direction: column;
  align-items: center;
  /* Headroom for jumps, flips, web swings and speech bubbles. */
  padding: 4rem 0 0.5rem;
  border-radius: 0.75rem;
  background:
    linear-gradient(to bottom, transparent 70%, #8ce99a 70%, #69db7c 100%),
    linear-gradient(to bottom, #d0ebff, #e7f5ff);
  overflow: hidden;
}
[data-bs-theme='dark'] .stage {
  background:
    linear-gradient(to bottom, transparent 70%, #2b8a3e 70%, #237032 100%),
    linear-gradient(to bottom, #1c2c44, #26395a);
}
.stage-caption {
  margin-top: 0.25rem;
  padding: 0.1rem 0.75rem;
  border-radius: 999px;
  background: rgba(255, 255, 255, 0.85);
  color: #212529;
  font-weight: 600;
  min-height: 1.5rem;
}
.stage-caption.blank {
  background: none;
}
.level {
  opacity: 0.7;
  font-size: 0.75em;
  margin-left: 0.15rem;
}
.skin-option {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 0.15rem;
  padding: 0.35rem 0.6rem;
  border: 2px solid var(--bs-border-color);
  border-radius: 0.75rem;
  background: var(--bs-tertiary-bg);
}
.skin-option.active {
  border-color: var(--bs-primary);
  background: var(--bs-primary-bg-subtle);
}
.price {
  font-weight: 600;
  color: var(--bs-warning-text-emphasis);
}
</style>
