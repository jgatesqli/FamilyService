<script setup>
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import AppModal from '@/components/common/AppModal.vue'
import PetPlayground from '@/components/pets/PetPlayground.vue'
import PetCard from '@/components/pets/PetCard.vue'
import PetDecoration from '@/components/pets/PetDecoration.vue'
import PetShowcaseModal from '@/components/pets/PetShowcaseModal.vue'
import PetSprite from '@/components/pets/PetSprite.vue'
import { DECORATION_BLURBS, PETS, STORE_PETS, SUPPLIES, petName } from '@/components/pets/catalog'
import { petsApi } from '@/api/pets'
import { useAuthPrompt } from '@/stores/authPrompt'
import { useCoins } from '@/stores/coins'
import { usePets } from '@/stores/pets'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'

// The pet store: adopt pets with coins into your habitats, and buy decorations for them. Food and water are given
// on the My Pets page; treats and toys are shown but can't be bought yet.
const session = useSession()
const coins = useCoins()
const pets = usePets()
const prompt = useAuthPrompt()
const router = useRouter()
const route = useRoute()
onMounted(() => Promise.all([coins.load(), pets.load()]))
useRealtime('coins', coins.load)
useRealtime('pets', pets.load)
const mood = ref('happy')
const showcase = PETS.map((p) => ({ key: p.species, species: p.species }))

// The logged-in member's habitats (for choosing where a new pet lives).
const mine = ref(null)
async function loadMine() {
  mine.value = session.user ? await petsApi.habitats(session.user.id).catch(() => null) : null
}
onMounted(loadMine)
useRealtime('pets', loadMine)

// Every species comes in several colors; each is its own card. Filter by species to narrow it down.
const speciesFilter = ref(null)
const storePets = computed(() => STORE_PETS.filter((p) => !speciesFilter.value || p.species === speciesFilter.value))

// Tapping a card opens the showcase, which plays the pet's tricks.
const showing = ref(null)
const showOpen = computed({ get: () => !!showing.value, set: (v) => !v && (showing.value = null) })
function onShowcaseAdopt(pet) {
  showing.value = null
  startAdopt(pet)
}
const balance = computed(() => (session.user ? coins.balanceOf(session.user.id) : 0))

function supplyPrice(s) {
  if (s.id === 'food') return pets.foodPrice
  if (s.id === 'special') return pets.specialFoodPrice
  if (s.id === 'water') return pets.waterPrice
  return s.price
}

// ---- Adopting --------------------------------------------------------------------
const adopting = ref(null)
const petNameInput = ref('')
const adoptError = ref('')
const adoptBusy = ref(false)
const adoptOpen = computed({ get: () => !!adopting.value, set: (v) => !v && (adopting.value = null) })
const adoptPrice = computed(() => (adopting.value ? pets.prices[adopting.value.species] : 0))

// Which habitat the new pet goes to. A member without one gets their first (free) habitat on adoption.
const adoptHabitatId = ref(null)
const habitatChoices = computed(() => (mine.value?.habitats || []).map((h) => ({ ...h, full: h.pets.length >= h.capacity })))
const allFull = computed(() => habitatChoices.value.length > 0 && habitatChoices.value.every((h) => h.full))
const expandable = computed(() => habitatChoices.value.find((h) => h.expandPrice != null) || null)
const newHabitatName = ref('')
const roomBusy = ref(false)

function pickHabitat() {
  const open = habitatChoices.value.filter((h) => !h.full)
  adoptHabitatId.value = open.find((h) => h.id === route.query.habitat)?.id || open[0]?.id || null
}

async function startAdopt(pet) {
  // On the family display nobody may be logged in yet: ask who's adopting first.
  if (!session.user && !(await prompt.request('login', 'Who is adopting?'))) return
  await Promise.all([coins.load(), pets.load(), loadMine()])
  adopting.value = pet
  petNameInput.value = ''
  adoptError.value = ''
  newHabitatName.value = `Habitat ${habitatChoices.value.length + 1}`
  pickHabitat()
}

/** All habitats are full: make room in one, or buy a new one, then the pet can go there. */
async function makeRoom(kind) {
  adoptError.value = ''
  if (kind === 'new' && !newHabitatName.value.trim()) return (adoptError.value = 'Name the new habitat.')
  roomBusy.value = true
  try {
    mine.value = kind === 'expand' ? await petsApi.expand(expandable.value.id) : await petsApi.createHabitat(newHabitatName.value.trim())
    coins.load()
    pickHabitat()
  } catch (e) {
    if (!e.cancelled) adoptError.value = e.message
  } finally {
    roomBusy.value = false
  }
}

async function confirmAdopt() {
  adoptError.value = ''
  if (!petNameInput.value.trim()) return (adoptError.value = 'Give your pet a name.')
  if (allFull.value) return (adoptError.value = 'Make room first.')
  adoptBusy.value = true
  try {
    const pet = await petsApi.adopt(adopting.value.species, adopting.value.skin, petNameInput.value.trim(), adoptHabitatId.value)
    pets.update(pet)
    coins.load()
    adopting.value = null
    router.push({ name: 'pet', query: { owner: pet.ownerUserId, habitat: pet.habitatId } })
  } catch (e) {
    if (!e.cancelled) adoptError.value = e.message
  } finally {
    adoptBusy.value = false
  }
}

// ---- Habitat section: decorations ---------------------------------------------------------
const buying = ref(null)
const bought = ref('')
const buyError = ref('')
async function buyDecoration(item) {
  if (!session.user && !(await prompt.request('login', 'Who is buying?'))) return
  buying.value = item.id
  bought.value = ''
  buyError.value = ''
  try {
    mine.value = await petsApi.buyDecoration(item.id)
    coins.load()
    bought.value = `${item.name} is in your tray. Place it with Customize on My Pets.`
  } catch (e) {
    if (!e.cancelled) buyError.value = e.message
  } finally {
    buying.value = null
  }
}
function owned(itemId) {
  const m = mine.value
  if (!m) return 0
  return [...m.tray, ...m.habitats.flatMap((h) => h.decorations)].filter((d) => d.itemId === itemId).length
}

const supplyGroups = computed(() => {
  const groups = {}
  for (const s of SUPPLIES) (groups[s.group] ||= []).push(s)
  return Object.entries(groups)
})
</script>

<template>
  <div class="container-fluid py-3">
    <div class="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-3">
      <div>
        <h1 class="h3 mb-0"><i class="fa-solid fa-store me-2" />Pet Store</h1>
        <div class="text-body-secondary">Spend coins from chores on a pet and its supplies.</div>
      </div>
      <span v-if="session.user" class="coin-balance" title="Your coins">
        <i class="fa-solid fa-coins me-1" />{{ coins.balanceOf(session.user.id).toLocaleString() }} coins
      </span>
    </div>

    <div class="alert alert-info py-2">
      <i class="fa-solid fa-circle-info me-1" /> Earn coins by finishing chores, then adopt a pet! Feed and water it every day on the
      <RouterLink :to="{ name: 'pet' }">My Pets</RouterLink> page. Treats and toys are coming soon.
    </div>

    <section class="fo-card mb-3">
      <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-2">
        <div class="fo-section-title mb-0"><i class="fa-solid fa-paw me-1" /> Playground</div>
        <div class="btn-group btn-group-sm" role="group" aria-label="Pet mood">
          <button type="button" class="btn" :class="mood === 'happy' ? 'btn-primary' : 'btn-outline-primary'" @click="mood = 'happy'">
            <i class="fa-regular fa-face-smile me-1" />Happy
          </button>
          <button type="button" class="btn" :class="mood === 'sad' ? 'btn-primary' : 'btn-outline-primary'" @click="mood = 'sad'">
            <i class="fa-regular fa-face-frown me-1" />Needs care
          </button>
        </div>
      </div>
      <PetPlayground :pets="showcase" :mood="mood" />
    </section>

    <section class="mb-3">
      <div class="fo-section-title"><i class="fa-solid fa-heart me-1" /> Adopt a pet</div>
      <div class="small text-body-secondary mb-2">
        Pets live in your habitats: the first one is free and has room for one pet. Make room or buy more habitats to
        adopt more. Tap a pet to see its tricks and colors.
      </div>
      <div class="species-chips mb-3">
        <button type="button" class="btn chip" :class="{ active: !speciesFilter }" @click="speciesFilter = null">All</button>
        <button
          v-for="p in PETS"
          :key="p.species"
          type="button"
          class="btn chip"
          :class="{ active: speciesFilter === p.species }"
          @click="speciesFilter = speciesFilter === p.species ? null : p.species"
        >
          {{ p.name }}
        </button>
      </div>
      <div class="pet-grid">
        <PetCard
          v-for="p in storePets"
          :key="`${p.species}-${p.skin}`"
          :pet="p"
          :price="pets.prices[p.species] ?? null"
          @show="showing = $event"
          @adopt="startAdopt"
        />
      </div>
    </section>

    <section id="habitat" class="mb-3">
      <div class="fo-section-title"><i class="fa-solid fa-tree me-1" /> Habitat</div>
      <div class="row g-3 mb-3">
        <div class="col-md-6">
          <div class="fo-card h-100">
            <div class="fw-semibold"><i class="fa-solid fa-house-chimney me-1" />New habitats</div>
            <div class="small text-body-secondary mb-2">Up to {{ pets.habitatPrices.length }} habitats, each with its own name and background.</div>
            <div class="d-flex flex-wrap gap-2">
              <span v-for="(price, i) in pets.habitatPrices" :key="i" class="badge rounded-pill text-bg-light border fw-normal">
                #{{ i + 1 }}: {{ price ? `${price} coins` : 'free' }}
              </span>
            </div>
          </div>
        </div>
        <div class="col-md-6">
          <div class="fo-card h-100">
            <div class="fw-semibold"><i class="fa-solid fa-up-right-and-down-left-from-center me-1" />Make room</div>
            <div class="small text-body-secondary mb-2">
              Room for one more pet (and two more decorations) in a habitat for {{ pets.slotPrice }} coins, up to {{ pets.maxCapacity }} pets.
            </div>
            <RouterLink :to="{ name: 'pet' }" class="small">Buy habitats and make room on My Pets</RouterLink>
          </div>
        </div>
      </div>
      <div class="fw-semibold mb-2">Decorations</div>
      <div v-if="bought" class="alert alert-success py-2">{{ bought }}</div>
      <div v-if="buyError" class="alert alert-danger py-2">{{ buyError }}</div>
      <div class="deco-grid">
        <div v-for="d in pets.decorations" :key="d.id" class="fo-card deco-card">
          <div class="deco-art"><PetDecoration :item="d.id" :size="d.small ? 90 : 60" /></div>
          <div class="fw-semibold">{{ d.name }}</div>
          <div class="small text-body-secondary flex-grow-1">{{ DECORATION_BLURBS[d.id] }}</div>
          <div v-if="owned(d.id)" class="small text-success">You have {{ owned(d.id) }}</div>
          <div class="d-flex justify-content-between align-items-center mt-2">
            <span class="price"><i class="fa-solid fa-coins me-1" />{{ d.price }}</span>
            <button type="button" class="btn btn-sm btn-primary" :disabled="buying === d.id" @click="buyDecoration(d)">
              <span v-if="buying === d.id" class="spinner-border spinner-border-sm me-1" />Buy
            </button>
          </div>
        </div>
      </div>
    </section>

    <section class="mb-3">
      <div class="fo-section-title"><i class="fa-solid fa-basket-shopping me-1" /> Supplies</div>
      <div class="row g-3">
        <div v-for="[group, items] in supplyGroups" :key="group" class="col-12 col-lg-4">
          <div class="fo-card h-100">
            <div class="fw-semibold mb-2">{{ group }}</div>
            <ul class="list-unstyled mb-0">
              <li v-for="s in items" :key="s.name" class="d-flex align-items-center gap-2 py-2 border-bottom supply">
                <span class="supply-icon"><i class="fa-solid" :class="s.icon" /></span>
                <div class="flex-grow-1 min-w-0">
                  <div class="fw-semibold">
                    {{ s.name }}
                    <span v-if="s.species" class="badge bg-body-tertiary text-body border fw-normal ms-1">{{ petName(s.species) }}</span>
                  </div>
                  <div class="small text-body-secondary">{{ s.effect }}</div>
                </div>
                <span v-if="supplyPrice(s) === 0" class="price text-nowrap">Free</span>
                <span v-else class="price text-nowrap"><i class="fa-solid fa-coins me-1" />{{ supplyPrice(s) }}</span>
              </li>
            </ul>
          </div>
        </div>
      </div>
    </section>
    <PetShowcaseModal v-model="showOpen" :pet="showing" :prices="pets.prices" @adopt="onShowcaseAdopt" />

    <AppModal v-model="adoptOpen" :title="`Adopt a ${adopting?.skinName}`" size="sm" :fullscreen-mobile="false">
      <div v-if="adopting" class="text-center">
        <div class="d-flex justify-content-center pt-4 pb-2">
          <PetSprite :species="adopting.species" :skin="adopting.skin" :size="140" />
        </div>
        <form id="adopt-form" @submit.prevent="confirmAdopt">
          <label class="form-label fw-semibold" for="adopt-name">What's their name?</label>
          <input id="adopt-name" v-model="petNameInput" class="form-control form-control-lg text-center" maxlength="30" placeholder="e.g. Sparky" autocomplete="off" />
        </form>
        <div class="mt-3">
          Costs <strong><i class="fa-solid fa-coins text-warning" /> {{ adoptPrice }}</strong>. You have
          <strong>{{ balance.toLocaleString() }}</strong>.
        </div>
        <div v-if="balance < adoptPrice" class="text-danger small mt-1">You need {{ adoptPrice - balance }} more coins. Keep doing chores!</div>
        <div class="text-start mt-3">
          <div v-if="!habitatChoices.length" class="small text-body-secondary text-center">They'll live in your first habitat, Home (free).</div>
          <template v-else-if="!allFull">
            <label class="form-label fw-semibold" for="adopt-habitat">Where will they live?</label>
            <select id="adopt-habitat" v-model="adoptHabitatId" class="form-select">
              <option v-for="h in habitatChoices" :key="h.id" :value="h.id" :disabled="h.full">
                {{ h.name }} ({{ h.pets.length }}/{{ h.capacity }}{{ h.full ? ', full' : '' }})
              </option>
            </select>
          </template>
          <div v-else class="room">
            <div class="fw-semibold mb-2">All your habitats are full.</div>
            <button v-if="expandable" type="button" class="btn btn-outline-primary w-100 mb-2" :disabled="roomBusy" @click="makeRoom('expand')">
              Make room in {{ expandable.name }} <span class="small">({{ expandable.expandPrice }} coins)</span>
            </button>
            <div v-if="mine?.newHabitatPrice != null" class="input-group">
              <input v-model="newHabitatName" class="form-control" maxlength="30" aria-label="New habitat name" />
              <button type="button" class="btn btn-outline-primary" :disabled="roomBusy" @click="makeRoom('new')">
                New habitat ({{ mine.newHabitatPrice }})
              </button>
            </div>
          </div>
        </div>
        <div v-if="adoptError" class="text-danger small mt-2">{{ adoptError }}</div>
      </div>
      <template #footer>
        <button type="button" class="btn btn-outline-secondary" @click="adopting = null">Cancel</button>
        <button type="submit" form="adopt-form" class="btn btn-primary" :disabled="adoptBusy || balance < adoptPrice">
          <span v-if="adoptBusy" class="spinner-border spinner-border-sm me-1" />Adopt
        </button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.coin-balance {
  font-size: 1.2rem;
  font-weight: 600;
  padding: 0.35rem 0.9rem;
  border-radius: 2rem;
  background: var(--bs-warning-bg-subtle);
  color: var(--bs-warning-text-emphasis);
}
.price {
  font-weight: 600;
  color: var(--bs-warning-text-emphasis);
}
.species-chips {
  display: flex;
  gap: 0.5rem;
  overflow-x: auto;
  padding-bottom: 2px;
}
.chip {
  border-radius: 999px;
  border: 1px solid var(--bs-border-color);
  white-space: nowrap;
}
.chip.active {
  border-color: var(--bs-primary);
  background: var(--bs-primary-bg-subtle);
  color: var(--bs-primary-text-emphasis);
  font-weight: 600;
}
.pet-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(200px, 100%), 1fr));
  gap: 1rem;
}
.deco-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(160px, 100%), 1fr));
  gap: 1rem;
}
.deco-card {
  display: flex;
  flex-direction: column;
}
.deco-art {
  display: flex;
  align-items: flex-end;
  justify-content: center;
  height: 120px;
  margin-bottom: 0.5rem;
  border-radius: 0.5rem;
  background: linear-gradient(to bottom, var(--bs-tertiary-bg) 75%, #b2f2bb 75%);
}
.room {
  padding: 0.75rem;
  border-radius: 0.5rem;
  background: var(--bs-tertiary-bg);
}
.supply:last-child {
  border-bottom: 0 !important;
}
.supply-icon {
  width: 38px;
  height: 38px;
  flex-shrink: 0;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  border-radius: 50%;
  background: var(--bs-secondary-bg);
  color: var(--bs-emphasis-color);
}
.min-w-0 {
  min-width: 0;
}
</style>
