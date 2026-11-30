<script setup>
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import PetSprite from './PetSprite.vue'
import { TRICKS } from './catalog'
import { skinOf } from './skins'
import { usePets } from '@/stores/pets'
import { formatDate, formatTime } from '@/utils/format'

// One pet in a habitat: level and XP, how it's doing, and its care buttons. The "⋯" menu renames, moves,
// shows tricks and releases. A pet that ran away shows a faded outline with "Call back" and "Release".
const props = defineProps({
  pet: { type: Object, required: true },
  busy: { type: String, default: '' }, // the action in progress, if any
  error: { type: String, default: '' },
  canMove: { type: Boolean, default: false },
  now: { type: Number, default: () => Date.now() },
})
const emit = defineEmits(['feed', 'water', 'play', 'call-back', 'rename', 'move', 'release'])
const pets = usePets()

const ranAway = computed(() => props.pet.status === 'RanAway')
const xpPercent = computed(() => {
  const p = props.pet
  return p.nextLevelXp == null ? 100 : Math.round((100 * (p.xp - p.levelXp)) / (p.nextLevelXp - p.levelXp))
})
const tricks = computed(() => TRICKS[props.pet.species] || [])

const play = computed(() => {
  const p = props.pet
  const count = `${p.playsToday}/${pets.playsPerDay}`
  if (p.nextPlayXpAtUtc == null) return { xp: false, label: `Played ${count}`, hint: 'No more XP from playing today, but they still love it!' }
  const next = new Date(p.nextPlayXpAtUtc)
  if (next > props.now) return { xp: false, label: `Played ${count}`, hint: `More XP from playing at ${formatTime(next)}` }
  return { xp: true, label: `Play ${count}`, hint: `+${pets.playXp} XP` }
})

const mood = computed(() => {
  const p = props.pet
  if (p.mood === 'VerySad') return { cls: 'text-danger fw-semibold', icon: 'fa-face-sad-cry', text: `${p.name} might run away tomorrow!` }
  if (p.mood === 'Sad') return { cls: 'text-danger', icon: 'fa-face-sad-tear', text: 'Sad' }
  return { cls: 'text-success', icon: 'fa-heart', text: 'Happy' }
})

// ---- "⋯" menu ----
const menuOpen = ref(false)
const showTricks = ref(false)
const root = ref(null)
function onDocClick(e) {
  if (!root.value?.contains(e.target)) menuOpen.value = false
}
watch(menuOpen, (open) => (open ? document.addEventListener('click', onDocClick) : document.removeEventListener('click', onDocClick)))
onBeforeUnmount(() => document.removeEventListener('click', onDocClick))
function choose(event) {
  menuOpen.value = false
  if (event === 'tricks') showTricks.value = !showTricks.value
  else emit(event, props.pet)
}
</script>

<template>
  <div ref="root" class="fo-card pet-card" :class="{ 'ran-away': ranAway, 'very-sad': pet.mood === 'VerySad' && !ranAway }">
    <div class="d-flex align-items-start gap-2">
      <div class="portrait">
        <PetSprite :species="pet.species" :skin="pet.skin" :mood="pet.mood === 'Happy' ? 'happy' : 'sad'" :size="72" />
      </div>
      <div class="flex-grow-1 min-w-0">
        <div class="d-flex align-items-center gap-1">
          <span class="fw-semibold fs-5 text-truncate">{{ pet.name }}</span>
          <span class="level-badge">Lv {{ pet.level }}</span>
        </div>
        <div class="small text-body-secondary text-truncate">{{ skinOf(pet.species, pet.skin).name }}</div>
        <template v-if="!ranAway">
          <div class="progress xp mt-1" role="progressbar" :aria-valuenow="xpPercent" aria-valuemin="0" aria-valuemax="100" aria-label="XP to the next level">
            <div class="progress-bar xp-bar" :style="{ width: `${xpPercent}%` }" />
          </div>
          <div class="tiny text-body-secondary">
            <template v-if="pet.nextLevelXp != null">{{ pet.xp - pet.levelXp }} / {{ pet.nextLevelXp - pet.levelXp }} XP</template>
            <template v-else>Top level!</template>
          </div>
        </template>
      </div>
      <div class="position-relative">
        <button type="button" class="btn btn-sm btn-link text-body-secondary px-1" aria-label="More" @click.stop="menuOpen = !menuOpen">
          <i class="fa-solid fa-ellipsis" />
        </button>
        <div v-if="menuOpen" class="menu fo-card p-1">
          <button v-if="pet.canCare" type="button" class="menu-item" @click="choose('rename')"><i class="fa-solid fa-pen" />Rename</button>
          <button v-if="pet.canCare && canMove" type="button" class="menu-item" @click="choose('move')"><i class="fa-solid fa-right-left" />Move</button>
          <button type="button" class="menu-item" @click="choose('tricks')"><i class="fa-solid fa-wand-magic-sparkles" />Tricks</button>
          <button v-if="pet.canCare" type="button" class="menu-item text-danger" @click="choose('release')">
            <i class="fa-solid fa-dove" />Release
          </button>
        </div>
      </div>
    </div>

    <!-- Ran away -->
    <template v-if="ranAway">
      <div class="mt-2 text-danger fw-semibold"><i class="fa-solid fa-person-running me-1" />{{ pet.name }} ran away</div>
      <div class="small text-body-secondary">{{ pet.ranAwayAtUtc ? `on ${formatDate(pet.ranAwayAtUtc)}` : '' }}. Call them back with a come-back treat.</div>
      <div v-if="pet.canCare" class="d-flex gap-2 mt-2">
        <button type="button" class="btn btn-sm btn-primary flex-grow-1" :disabled="!!busy" @click="emit('call-back', pet)">
          <span v-if="busy === 'call-back'" class="spinner-border spinner-border-sm me-1" />Call {{ pet.name }} back
          <span class="cost"><i class="fa-solid fa-coins" /> {{ pet.callBackPrice }}</span>
        </button>
        <button type="button" class="btn btn-sm btn-outline-danger" @click="emit('release', pet)">Release</button>
      </div>
    </template>

    <!-- At home -->
    <template v-else>
      <div class="small mt-2" :class="mood.cls">
        <i class="fa-solid me-1" :class="mood.icon" />{{ mood.text }}
        <span v-if="pet.hungry" class="ms-2 text-body"><i class="fa-solid fa-bowl-food me-1" />Hungry</span>
        <span v-if="pet.thirsty" class="ms-2 text-body"><i class="fa-solid fa-droplet text-info me-1" />Thirsty</span>
      </div>
      <div v-if="pet.canCare" class="care mt-2">
        <button type="button" class="btn btn-sm btn-success" :disabled="!pet.hungry || !!busy" :title="pet.hungry ? 'Basic food (free)' : 'Fed today'" @click="emit('feed', pet, 'basic')">
          <i class="fa-solid" :class="pet.hungry ? 'fa-bowl-food' : 'fa-check'" /> Feed
        </button>
        <button
          type="button"
          class="btn btn-sm btn-warning"
          :disabled="pet.hadSpecialFood || !!busy"
          :title="pet.hadSpecialFood ? 'Had special food today' : `Special food: ${pets.specialFoodPrice} coins, +${pets.specialFoodXp} XP`"
          @click="emit('feed', pet, 'special')"
        >
          <i class="fa-solid" :class="pet.hadSpecialFood ? 'fa-check' : 'fa-drumstick-bite'" /> Special
          <span v-if="!pet.hadSpecialFood" class="cost"><i class="fa-solid fa-coins" /> {{ pets.specialFoodPrice }}</span>
        </button>
        <button type="button" class="btn btn-sm btn-info" :disabled="!pet.thirsty || !!busy" :title="pet.thirsty ? `Water (free), +${pets.waterXp} XP` : 'Had water today'" @click="emit('water', pet)">
          <i class="fa-solid" :class="pet.thirsty ? 'fa-droplet' : 'fa-check'" /> Water
        </button>
        <button type="button" class="btn btn-sm btn-primary" :disabled="!!busy" :title="play.hint" @click="emit('play', pet)">
          <i class="fa-solid fa-baseball" /> {{ play.label }}
        </button>
      </div>
      <div v-if="pet.canCare" class="tiny text-body-secondary mt-1">{{ play.hint }}</div>
    </template>

    <div v-if="showTricks" class="d-flex flex-wrap gap-1 mt-2">
      <span v-for="t in tricks" :key="t.id" class="badge rounded-pill fw-normal" :class="t.level <= pet.level ? 'text-bg-success' : 'text-bg-secondary'">
        <i class="fa-solid me-1" :class="t.level <= pet.level ? 'fa-star' : 'fa-lock'" />{{ t.name }}<template v-if="t.level > pet.level"> · Lv {{ t.level }}</template>
      </span>
    </div>
    <div v-if="error" class="text-danger small mt-1">{{ error }}</div>
  </div>
</template>

<style scoped>
.pet-card {
  display: flex;
  flex-direction: column;
}
.pet-card.very-sad {
  border-color: var(--bs-danger);
  box-shadow: 0 0 0 2px rgba(var(--bs-danger-rgb), 0.25);
}
.portrait {
  flex: none;
  padding: 2px;
  border-radius: 0.5rem;
  background: var(--bs-tertiary-bg);
}
.ran-away .portrait {
  opacity: 0.35;
  filter: grayscale(1);
}
.level-badge {
  flex: none;
  padding: 0.05em 0.45em;
  border-radius: 999px;
  background: #7048e8;
  color: #fff;
  font-size: 0.75rem;
  font-weight: 700;
}
.xp {
  height: 0.45rem;
}
.xp-bar {
  background: linear-gradient(90deg, #845ef7, #cc5de8);
  transition: width 0.6s ease;
}
.tiny {
  font-size: 0.72rem;
}
.care {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 0.35rem;
}
.cost {
  margin-left: 0.2em;
  font-size: 0.85em;
  opacity: 0.85;
}
.menu {
  position: absolute;
  right: 0;
  top: 100%;
  z-index: 20;
  min-width: 150px;
  box-shadow: 0 4px 16px rgba(0, 0, 0, 0.2);
}
.menu-item {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  width: 100%;
  padding: 0.4rem 0.6rem;
  border: 0;
  border-radius: 0.35rem;
  background: none;
  color: inherit;
  text-align: left;
}
.menu-item:hover {
  background: var(--bs-tertiary-bg);
}
.menu-item i {
  width: 1rem;
}
</style>
