<script setup>
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import AppModal from '@/components/common/AppModal.vue'
import CoinAmount from '@/components/common/CoinAmount.vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import HabitatEditor from '@/components/pets/HabitatEditor.vue'
import HabitatPetCard from '@/components/pets/HabitatPetCard.vue'
import LevelUpCelebration from '@/components/pets/LevelUpCelebration.vue'
import PetPlayground from '@/components/pets/PetPlayground.vue'
import PetPoop from '@/components/pets/PetPoop.vue'
import PetSprite from '@/components/pets/PetSprite.vue'
import ReleasePetModal from '@/components/pets/ReleasePetModal.vue'
import { BACKGROUNDS, TRICKS } from '@/components/pets/catalog'
import { petsApi } from '@/api/pets'
import { useCoins } from '@/stores/coins'
import { toWalker, usePets } from '@/stores/pets'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'

// A member's pets, living in habitats (one tab each). Kids see their own by default; anyone can look at the rest
// of the family's, and parents can look after (and pay from) any kid's habitats. The owner pays for everything.
const session = useSession()
const pets = usePets()
const coins = useCoins()
const route = useRoute()
const router = useRouter()

const ownerId = ref(route.query.owner || session.user?.id || null)
const data = ref(null) // { ownerUserId, canManage, habitats, tray, newHabitatPrice }
const loading = ref(false)
const loadError = ref('')
const activeId = ref(route.query.habitat || null)

async function load() {
  if (!ownerId.value) return
  loading.value = !data.value
  try {
    data.value = await petsApi.habitats(ownerId.value)
    loadError.value = ''
    if (!data.value.habitats.some((h) => h.id === activeId.value)) activeId.value = data.value.habitats[0]?.id || null
  } catch (e) {
    loadError.value = e.message
  } finally {
    loading.value = false
  }
}

onMounted(() => Promise.all([load(), pets.load(), coins.load()]))
useRealtime('pets', () => Promise.all([load(), pets.load()]))
useRealtime('coins', coins.load)
watch(ownerId, (id) => {
  data.value = null
  activeId.value = null
  router.replace({ query: { ...route.query, owner: id, habitat: undefined } })
  load()
})
watch(activeId, (id) => id && router.replace({ query: { ...route.query, habitat: id } }))
watch(
  () => session.user?.id,
  (id) => !ownerId.value && id && (ownerId.value = id),
)

const owner = computed(() => session.memberById(ownerId.value))
const isMine = computed(() => ownerId.value === session.user?.id)
const canManage = computed(() => !!data.value?.canManage)
const habitats = computed(() => data.value?.habitats || [])
const habitat = computed(() => habitats.value.find((h) => h.id === activeId.value) || null)
const homePets = computed(() => habitat.value?.pets.filter((p) => p.status !== 'RanAway') || [])
const walkers = computed(() => homePets.value.map(toWalker))
const emptySlots = computed(() => (habitat.value ? Math.max(habitat.value.capacity - habitat.value.pets.length, 0) : 0))
const needsCare = computed(() => {
  const all = habitats.value.flatMap((h) => h.pets)
  return all.filter((p) => p.mood === 'VerySad' || p.status === 'RanAway').length
})

const busy = reactive({})
const errors = reactive({})
const actionError = ref('')

// Ticks so "more XP from playing at ..." switches on when the hour is up.
const now = ref(Date.now())
const nowTimer = setInterval(() => (now.value = Date.now()), 30_000)
onBeforeUnmount(() => clearInterval(nowTimer))

/** Swaps updated pets into the loaded habitats (and the family list) so the page reacts right away. */
function applyPets(updated) {
  for (const pet of updated) {
    pets.update(pet)
    for (const h of habitats.value) {
      const i = h.pets.findIndex((p) => p.id === pet.id)
      if (i >= 0) h.pets[i] = pet
    }
  }
}

// ---- XP bursts and level-ups ----------------------------------------------------------
const playground = ref(null)
const bursts = ref([]) // { id, x, text, kind }
let burstId = 0
function burst(x, text, kind = 'xp') {
  const id = ++burstId
  bursts.value.push({ id, x, text, kind })
  setTimeout(() => (bursts.value = bursts.value.filter((b) => b.id !== id)), 1300)
}

const celebration = ref(null)
let celebrationTimer
function celebrate(before, after) {
  if (!before || after.level <= before.level) return
  const learned = (TRICKS[after.species] || []).filter((t) => t.level > before.level && t.level <= after.level)
  celebration.value = { name: after.name, level: after.level, tricks: learned }
  clearTimeout(celebrationTimer)
  celebrationTimer = setTimeout(() => (celebration.value = null), learned.length ? 5000 : 3500)
}
onBeforeUnmount(() => clearTimeout(celebrationTimer))

// ---- Care for one pet -----------------------------------------------------------------
async function act(pet, kind, call) {
  busy[pet.id] = kind
  errors[pet.id] = ''
  try {
    const result = await call()
    const after = result.pet || result
    applyPets([after])
    coins.load()
    if (result.xpGained) burst(50, `+${result.xpGained} XP`)
    celebrate(pet, after)
    return result
  } catch (e) {
    if (!e.cancelled) errors[pet.id] = e.message
  } finally {
    busy[pet.id] = ''
  }
}

const feed = (pet, kind) => act(pet, kind, () => petsApi.feed(pet.id, kind))
const water = (pet) => act(pet, 'water', () => petsApi.water(pet.id))
async function play(pet) {
  playground.value?.perform(pet.id)
  await act(pet, 'play', () => petsApi.play(pet.id))
}
async function callBack(pet) {
  if (await act(pet, 'call-back', () => petsApi.callBack(pet.id))) load()
}

// ---- Whole habitat ----------------------------------------------------------------------
const feedMenu = ref(false)
async function careAll(kind) {
  feedMenu.value = false
  actionError.value = ''
  busy.all = kind
  try {
    const before = new Map(habitat.value.pets.map((p) => [p.id, p]))
    const result = kind === 'water' ? await petsApi.waterAll(habitat.value.id) : await petsApi.feedAll(habitat.value.id, kind)
    applyPets(result.results.map((r) => r.pet))
    coins.load()
    const xp = result.results.reduce((sum, r) => sum + r.xpGained, 0)
    if (xp) burst(50, `+${xp} XP`)
    for (const r of result.results) celebrate(before.get(r.pet.id), r.pet)
  } catch (e) {
    if (!e.cancelled) actionError.value = e.message
  } finally {
    busy.all = ''
  }
}
const specialCost = computed(() => homePets.value.filter((p) => !p.hadSpecialFood).length * pets.specialFoodPrice)

async function habitatAction(call) {
  actionError.value = ''
  try {
    data.value = await call()
    coins.load()
    return true
  } catch (e) {
    if (!e.cancelled) actionError.value = e.message
    return false
  }
}
const expand = () => habitatAction(() => petsApi.expand(habitat.value.id))
const setBackground = (background) => habitatAction(() => petsApi.updateHabitat(habitat.value.id, { background }))

// ---- Poops -------------------------------------------------------------------------------
async function scoop(poop) {
  if (busy[poop.id]) return
  busy[poop.id] = true
  actionError.value = ''
  try {
    const before = habitat.value.pets.find((p) => p.id === poop.petId)
    const result = await petsApi.scoop(poop.id)
    habitat.value.poops = habitat.value.poops.filter((p) => p.id !== poop.id)
    applyPets([result.pet])
    coins.load()
    burst(poop.x, `+${pets.poopReward}`, 'coins')
    if (result.xpGained) setTimeout(() => burst(poop.x, `+${result.xpGained} XP`), 250)
    celebrate(before, result.pet)
  } catch (e) {
    if (!e.cancelled) actionError.value = e.message
    load()
  } finally {
    busy[poop.id] = false
  }
}

// ---- Customize mode ------------------------------------------------------------------------
const customizing = ref(false)
const savingLayout = ref(false)
async function saveLayout(layout) {
  savingLayout.value = true
  if (await habitatAction(() => petsApi.saveLayout(habitat.value.id, layout))) customizing.value = false
  savingLayout.value = false
}
watch(activeId, () => (customizing.value = false))

// ---- Modals ----------------------------------------------------------------------------------
// New habitat
const newHabitatOpen = ref(false)
const newHabitatName = ref('')
const newHabitatError = ref('')
const newHabitatBusy = ref(false)
function startNewHabitat() {
  newHabitatName.value = ''
  newHabitatError.value = ''
  newHabitatOpen.value = true
}
async function createHabitat() {
  if (!newHabitatName.value.trim()) return (newHabitatError.value = 'Give it a name.')
  newHabitatBusy.value = true
  try {
    const before = new Set(habitats.value.map((h) => h.id))
    data.value = await petsApi.createHabitat(newHabitatName.value.trim(), ownerId.value)
    activeId.value = data.value.habitats.find((h) => !before.has(h.id))?.id || activeId.value
    coins.load()
    newHabitatOpen.value = false
  } catch (e) {
    if (!e.cancelled) newHabitatError.value = e.message
  } finally {
    newHabitatBusy.value = false
  }
}

// Rename (a pet or the habitat)
const renaming = ref(null) // { kind: 'pet' | 'habitat', id, name }
const renameError = ref('')
function startRename(kind, target) {
  renaming.value = { kind, id: target.id, name: target.name }
  renameError.value = ''
}
async function saveRename() {
  const r = renaming.value
  if (!r.name.trim()) return (renameError.value = 'Enter a name.')
  try {
    if (r.kind === 'pet') applyPets([await petsApi.rename(r.id, r.name.trim())])
    else data.value = await petsApi.updateHabitat(r.id, { name: r.name.trim() })
    renaming.value = null
  } catch (e) {
    if (!e.cancelled) renameError.value = e.message
  }
}

// Move
const moving = ref(null)
const moveError = ref('')
const moveTargets = computed(() =>
  habitats.value.filter((h) => h.id !== moving.value?.habitatId).map((h) => ({ ...h, full: h.pets.length >= h.capacity })),
)
async function moveTo(target) {
  moveError.value = ''
  try {
    await petsApi.move(moving.value.id, target.id)
    moving.value = null
    await load()
  } catch (e) {
    if (!e.cancelled) moveError.value = e.message
  }
}

// Release
const releasing = ref(null)
const releaseOpen = computed({ get: () => !!releasing.value, set: (v) => !v && (releasing.value = null) })
function onReleased(pet) {
  pets.remove(pet.id)
  load()
}

function adoptHere() {
  router.push({ name: 'store', query: { habitat: habitat.value.id } })
}

function stinky(h) {
  return h.poops.length >= 5
}
</script>

<template>
  <div class="container-fluid py-3 pets-page">
    <div class="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-2">
      <div>
        <h1 class="h3 mb-0">
          <i class="fa-solid fa-paw me-2" />{{ isMine ? 'My Pets' : owner ? `${owner.name}'s Pets` : 'Pets' }}
          <span v-if="needsCare" class="badge text-bg-danger align-middle fs-6 ms-1" title="Pets that need help">{{ needsCare }}</span>
        </h1>
        <div class="text-body-secondary small">Feed and water every day. Special food, water, playing and cleaning up earn XP.</div>
      </div>
      <CoinAmount v-if="ownerId" :amount="coins.balanceOf(ownerId)" pill class="fs-5" :title="`${owner?.name || ''}'s coins`" />
    </div>

    <!-- Whose pets -->
    <div class="member-row mb-3" role="tablist" aria-label="Whose pets">
      <button
        v-for="m in session.members"
        :key="m.id"
        type="button"
        class="member-chip"
        :class="{ active: m.id === ownerId }"
        :aria-selected="m.id === ownerId"
        @click="ownerId = m.id"
      >
        <MemberAvatar :member="m" :size="28" />
        <span>{{ m.id === session.user?.id ? 'Me' : m.name }}</span>
      </button>
    </div>

    <div v-if="!ownerId" class="fo-card text-center py-4 text-body-secondary">Pick someone to see their pets.</div>
    <div v-else-if="loading" class="text-center py-5"><span class="spinner-border" /></div>
    <div v-else-if="loadError" class="alert alert-danger">{{ loadError }}</div>

    <!-- No habitats yet -->
    <section v-else-if="!habitats.length" class="fo-card text-center py-4">
      <div class="d-flex justify-content-center gap-2 mb-2 opacity-75">
        <PetSprite species="dog" :size="90" />
        <PetSprite species="fuzzling" :size="90" />
        <PetSprite species="truck" :size="90" />
      </div>
      <h2 class="h4">{{ isMine ? "You don't have a pet yet" : `${owner?.name} doesn't have a pet yet` }}</h2>
      <p class="text-body-secondary mb-3">Earn coins by finishing chores, then adopt one in the store. The first habitat is free.</p>
      <RouterLink :to="{ name: 'store' }" class="btn btn-primary btn-lg"><i class="fa-solid fa-store me-1" />Visit the Pet Store</RouterLink>
    </section>

    <template v-else>
      <!-- Habitat tabs -->
      <div class="habitat-tabs mb-2" role="tablist">
        <button
          v-for="h in habitats"
          :key="h.id"
          type="button"
          role="tab"
          class="habitat-tab"
          :class="{ active: h.id === activeId }"
          :aria-selected="h.id === activeId"
          @click="activeId = h.id"
        >
          {{ h.name }} <span class="opacity-75">({{ h.pets.length }}/{{ h.capacity }})</span>
          <i v-if="h.pets.some((p) => p.mood === 'VerySad' || p.status === 'RanAway')" class="fa-solid fa-circle-exclamation text-danger ms-1" />
        </button>
        <button v-if="canManage && data.newHabitatPrice != null" type="button" class="habitat-tab new" @click="startNewHabitat">
          <i class="fa-solid fa-plus me-1" />New habitat
          <span class="cost">{{ data.newHabitatPrice ? `${data.newHabitatPrice}` : 'free' }}<i v-if="data.newHabitatPrice" class="fa-solid fa-coins ms-1" /></span>
        </button>
      </div>

      <section v-if="habitat" class="fo-card mb-3">
        <HabitatEditor
          v-if="customizing"
          :habitat="habitat"
          :tray="data.tray"
          :walkers="walkers"
          :busy="savingLayout"
          @save="saveLayout"
          @cancel="customizing = false"
        />
        <template v-else>
          <div class="scene">
            <PetPlayground ref="playground" :pets="walkers" :size="140" :height="250" :background="habitat.background" :decorations="habitat.decorations">
              <button
                v-for="p in habitat.poops"
                :key="p.id"
                type="button"
                class="poop-btn"
                :style="{ left: `${p.x}%` }"
                :aria-label="`Clean up (earn ${pets.poopReward} coins)`"
                title="Tap to clean up"
                :disabled="!canManage"
                @click="scoop(p)"
              >
                <PetPoop :size="38" />
              </button>
              <div v-if="stinky(habitat)" class="stink-cloud" title="It's getting stinky in here!"><i class="fa-solid fa-wind" /> Stinky!</div>
              <div v-for="b in bursts" :key="b.id" class="burst" :class="b.kind" :style="{ left: `${b.x}%` }">
                <i class="fa-solid" :class="b.kind === 'coins' ? 'fa-coins' : 'fa-star'" /> {{ b.text }}
              </div>
            </PetPlayground>
          </div>
          <div v-if="habitat.poops.length" class="small text-body-secondary mt-1">
            <i class="fa-solid fa-hand-sparkles me-1" />Tap a mess to clean it up: {{ pets.poopReward }} coins for you and {{ pets.scoopXp }} XP for the pet.
            <span v-if="stinky(habitat)" class="text-danger ms-1">It's getting stinky in here!</span>
          </div>

          <!-- Habitat actions -->
          <div v-if="canManage" class="d-flex flex-wrap gap-2 mt-3">
            <div class="position-relative">
              <button type="button" class="btn btn-success" :disabled="!homePets.length || !!busy.all" @click="feedMenu = !feedMenu">
                <span v-if="busy.all === 'basic' || busy.all === 'special'" class="spinner-border spinner-border-sm me-1" />
                <i v-else class="fa-solid fa-bowl-food me-1" />Feed all <i class="fa-solid fa-caret-down ms-1" />
              </button>
              <div v-if="feedMenu" class="menu fo-card p-1">
                <button type="button" class="menu-item" @click="careAll('basic')"><i class="fa-solid fa-bowl-food" />Basic food (free)</button>
                <button type="button" class="menu-item" :disabled="!specialCost" @click="careAll('special')">
                  <i class="fa-solid fa-drumstick-bite" />Special food
                  <span class="ms-auto small text-body-secondary">{{ specialCost ? `${specialCost} coins` : 'all done' }}</span>
                </button>
              </div>
            </div>
            <button type="button" class="btn btn-info" :disabled="!homePets.length || !!busy.all" @click="careAll('water')">
              <span v-if="busy.all === 'water'" class="spinner-border spinner-border-sm me-1" /><i v-else class="fa-solid fa-droplet me-1" />Water all
            </button>
            <button type="button" class="btn btn-outline-primary" @click="customizing = true"><i class="fa-solid fa-paintbrush me-1" />Customize</button>
            <button v-if="habitat.expandPrice != null" type="button" class="btn btn-outline-secondary" @click="expand">
              <i class="fa-solid fa-up-right-and-down-left-from-center me-1" />Make room
              <span class="cost">+1 slot · {{ habitat.expandPrice }} <i class="fa-solid fa-coins" /></span>
            </button>
            <select class="form-select w-auto" :value="habitat.background" aria-label="Background" @change="setBackground($event.target.value)">
              <option v-for="b in BACKGROUNDS" :key="b.id" :value="b.id">{{ b.name }}</option>
            </select>
            <button type="button" class="btn btn-link px-1" @click="startRename('habitat', habitat)"><i class="fa-solid fa-pen me-1" />Rename</button>
          </div>
          <div v-if="actionError" class="text-danger small mt-2">{{ actionError }}</div>
        </template>
      </section>

      <!-- Pets in this habitat -->
      <section v-if="habitat && !customizing">
        <div class="fo-section-title">Pets in {{ habitat.name }} ({{ habitat.pets.length }} of {{ habitat.capacity }})</div>
        <div class="pet-grid">
          <HabitatPetCard
            v-for="p in habitat.pets"
            :key="p.id"
            :pet="p"
            :busy="busy[p.id] || ''"
            :error="errors[p.id] || ''"
            :can-move="habitats.length > 1"
            :now="now"
            @feed="feed"
            @water="water"
            @play="play"
            @call-back="callBack"
            @rename="startRename('pet', $event)"
            @move="moving = $event"
            @release="releasing = $event"
          />
          <div v-for="n in emptySlots" :key="`empty-${n}`" class="fo-card empty-slot">
            <i class="fa-solid fa-paw fs-2 opacity-25" />
            <div class="text-body-secondary small my-2">Empty slot</div>
            <button v-if="canManage" type="button" class="btn btn-sm btn-primary" @click="adoptHere">Adopt a pet</button>
          </div>
        </div>
        <div v-if="canManage && !emptySlots && habitat.expandPrice != null" class="small text-body-secondary mt-2">
          {{ habitat.name }} is full. Make room for another pet for {{ habitat.expandPrice }} coins.
        </div>
      </section>
    </template>

    <!-- New habitat -->
    <AppModal v-model="newHabitatOpen" title="New habitat" size="sm" :dismissible="!newHabitatBusy">
      <form id="new-habitat-form" @submit.prevent="createHabitat">
        <label class="form-label" for="habitat-name">Name it</label>
        <input id="habitat-name" v-model="newHabitatName" class="form-control form-control-lg" maxlength="30" placeholder="Backyard, Dragon Cave, ..." autofocus />
        <div class="small text-body-secondary mt-2">
          Costs <strong>{{ data?.newHabitatPrice ? `${data.newHabitatPrice} coins` : 'nothing' }}</strong>. It starts with room for 1 pet.
        </div>
        <div v-if="newHabitatError" class="text-danger small mt-1">{{ newHabitatError }}</div>
      </form>
      <template #footer>
        <button type="button" class="btn btn-outline-secondary" @click="newHabitatOpen = false">Cancel</button>
        <button type="submit" form="new-habitat-form" class="btn btn-primary" :disabled="newHabitatBusy">Buy</button>
      </template>
    </AppModal>

    <!-- Rename -->
    <AppModal :model-value="!!renaming" :title="renaming?.kind === 'pet' ? 'Rename pet' : 'Rename habitat'" size="sm" @update:model-value="!$event && (renaming = null)">
      <form v-if="renaming" id="rename-form" @submit.prevent="saveRename">
        <input v-model="renaming.name" class="form-control form-control-lg" maxlength="30" autofocus />
        <div v-if="renameError" class="text-danger small mt-1">{{ renameError }}</div>
      </form>
      <template #footer>
        <button type="button" class="btn btn-outline-secondary" @click="renaming = null">Cancel</button>
        <button type="submit" form="rename-form" class="btn btn-primary">Save</button>
      </template>
    </AppModal>

    <!-- Move -->
    <AppModal :model-value="!!moving" :title="moving ? `Move ${moving.name} to...` : ''" size="sm" @update:model-value="!$event && (moving = null)">
      <div class="d-grid gap-2">
        <button v-for="h in moveTargets" :key="h.id" type="button" class="btn btn-outline-primary text-start" :disabled="h.full" @click="moveTo(h)">
          {{ h.name }} <span class="small opacity-75">({{ h.pets.length }}/{{ h.capacity }}{{ h.full ? ', full' : '' }})</span>
        </button>
      </div>
      <div v-if="moveError" class="text-danger small mt-2">{{ moveError }}</div>
    </AppModal>

    <ReleasePetModal v-model="releaseOpen" :pet="releasing" @released="onReleased" />
    <LevelUpCelebration :celebration="celebration" @close="celebration = null" />
  </div>
</template>

<style scoped>
.pets-page {
  max-width: 1100px;
  margin: 0 auto;
}
.member-row,
.habitat-tabs {
  display: flex;
  gap: 0.5rem;
  overflow-x: auto;
  padding-bottom: 2px;
  scrollbar-width: thin;
}
.member-chip {
  display: flex;
  flex: none;
  align-items: center;
  gap: 0.4rem;
  padding: 0.25rem 0.75rem 0.25rem 0.3rem;
  border: 1px solid var(--bs-border-color);
  border-radius: 999px;
  background: var(--bs-body-bg);
  color: inherit;
  font-weight: 600;
}
.member-chip.active {
  border-color: var(--bs-primary);
  background: var(--bs-primary-bg-subtle);
}
.habitat-tab {
  flex: none;
  padding: 0.45rem 0.9rem;
  border: 1px solid var(--bs-border-color);
  border-radius: 0.6rem 0.6rem 0 0;
  border-bottom-width: 3px;
  background: var(--bs-tertiary-bg);
  color: inherit;
  font-weight: 600;
  white-space: nowrap;
}
.habitat-tab.active {
  border-bottom-color: var(--bs-primary);
  background: var(--bs-body-bg);
}
.habitat-tab.new {
  border-style: dashed;
  color: var(--bs-primary-text-emphasis);
}
.cost {
  margin-left: 0.4em;
  font-size: 0.85em;
  opacity: 0.85;
}
.scene {
  position: relative;
}
.poop-btn {
  position: absolute;
  bottom: 4px;
  z-index: 1001;
  padding: 4px;
  border: 0;
  background: none;
  transform: translateX(-50%);
  cursor: pointer;
  -webkit-tap-highlight-color: transparent;
  animation: plop 0.4s ease-out;
}
.poop-btn:disabled {
  cursor: default;
}
.poop-btn:active:not(:disabled) {
  transform: translateX(-50%) scale(0.85);
}
@keyframes plop {
  from {
    transform: translateX(-50%) scale(0.2);
  }
  to {
    transform: translateX(-50%) scale(1);
  }
}
.stink-cloud {
  position: absolute;
  left: 50%;
  top: 8px;
  z-index: 1001;
  transform: translateX(-50%);
  padding: 0.1em 0.6em;
  border-radius: 999px;
  background: rgba(130, 201, 30, 0.85);
  color: #fff;
  font-weight: 700;
  font-size: 0.85rem;
}
.burst {
  position: absolute;
  bottom: 60px;
  z-index: 1002;
  font-weight: 700;
  font-size: 1.3rem;
  white-space: nowrap;
  color: #b197fc;
  text-shadow: 0 1px 2px rgba(0, 0, 0, 0.4);
  pointer-events: none;
  animation: burst-up 1.3s ease-out forwards;
}
.burst.coins {
  bottom: 40px;
  color: #f59f00;
}
@keyframes burst-up {
  from {
    opacity: 1;
    transform: translate(-50%, 0) scale(0.8);
  }
  to {
    opacity: 0;
    transform: translate(-50%, -60px) scale(1.2);
  }
}
.menu {
  position: absolute;
  left: 0;
  top: 100%;
  z-index: 30;
  min-width: 230px;
  margin-top: 0.25rem;
  box-shadow: 0 4px 16px rgba(0, 0, 0, 0.2);
}
.menu-item {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  width: 100%;
  padding: 0.5rem 0.6rem;
  border: 0;
  border-radius: 0.35rem;
  background: none;
  color: inherit;
  text-align: left;
}
.menu-item:hover:not(:disabled) {
  background: var(--bs-tertiary-bg);
}
.menu-item:disabled {
  opacity: 0.5;
}
.pet-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(260px, 100%), 1fr));
  gap: 1rem;
}
.empty-slot {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  min-height: 160px;
  border-style: dashed;
}
@media (prefers-reduced-motion: reduce) {
  .burst {
    animation: none;
  }
}
</style>
