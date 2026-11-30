<script setup>
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import CoinAmount from '@/components/common/CoinAmount.vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import PetPlayground from '@/components/pets/PetPlayground.vue'
import PetPoop from '@/components/pets/PetPoop.vue'
import PetSprite from '@/components/pets/PetSprite.vue'
import { TRICKS } from '@/components/pets/catalog'
import { skinOf } from '@/components/pets/skins'
import { petsApi } from '@/api/pets'
import { useCoins } from '@/stores/coins'
import { usePets } from '@/stores/pets'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'
import { formatDate } from '@/utils/format'

// Your pet (feed it and give it water every day) and the rest of the family's pets.
const session = useSession()
const pets = usePets()
const coins = useCoins()
onMounted(() => Promise.all([pets.load(), coins.load()]))
useRealtime('pets', pets.load)
useRealtime('coins', coins.load)

const myPet = computed(() => session.user && pets.petOf(session.user.id))
const myWalker = computed(() => pets.walkers.filter((w) => w.key === myPet.value?.id))
const others = computed(() => pets.pets.filter((p) => p.id !== myPet.value?.id))
const busy = reactive({})
const errors = reactive({})

async function care(pet, kind) {
  busy[pet.id] = kind
  errors[pet.id] = ''
  try {
    pets.update(await (kind === 'feed' ? petsApi.feed(pet.id) : petsApi.water(pet.id)))
    coins.load()
  } catch (e) {
    if (!e.cancelled) errors[pet.id] = e.message
  } finally {
    busy[pet.id] = ''
  }
}

// ---- Poop -------------------------------------------------------------------------
// The server decides when poops appear; reload when the next one is due so it shows up on its own.
const POOP_X = [14, 72, 38, 86, 56] // % across the play area, by poop number
const POOP_REWARD = 2
const rewards = ref([]) // "+2" bursts: { id, x }
let poopTimer
let rewardId = 0
watch(
  () => myPet.value?.nextPoopAtUtc,
  (next) => {
    clearTimeout(poopTimer)
    if (next) poopTimer = setTimeout(pets.load, Math.max(new Date(next) - Date.now(), 0) + 1500)
  },
  { immediate: true },
)
onBeforeUnmount(() => clearTimeout(poopTimer))

async function scoop(pet, index) {
  const key = `${pet.id}-${index}`
  if (busy[key]) return
  busy[key] = true
  errors[pet.id] = ''
  try {
    pets.update(await petsApi.scoop(pet.id, index))
    coins.load()
    const id = ++rewardId
    rewards.value.push({ id, x: POOP_X[index % POOP_X.length] })
    setTimeout(() => (rewards.value = rewards.value.filter((r) => r.id !== id)), 1300)
  } catch (e) {
    if (!e.cancelled) errors[pet.id] = e.message
    pets.load()
  } finally {
    busy[key] = false
  }
}

function moodText(pet) {
  if (pet.mood === 'Sad') return `${pet.name} is sad. They missed their food or water. Take care of them today!`
  if (pet.hungry && pet.thirsty) return `${pet.name} is ready for today's food and water.`
  if (pet.hungry) return `${pet.name} is getting hungry.`
  if (pet.thirsty) return `${pet.name} is thirsty.`
  return `${pet.name} is happy and full. See you tomorrow!`
}
</script>

<template>
  <div class="container-fluid py-3 pet-page">
    <!-- Your pet -->
    <template v-if="session.user">
      <section v-if="myPet" class="fo-card mb-3">
        <div class="d-flex flex-wrap align-items-start justify-content-between gap-2 mb-2">
          <div>
            <h1 class="h3 mb-0">{{ myPet.name }}</h1>
            <div class="text-body-secondary">{{ skinOf(myPet.species, myPet.skin).name }} · adopted {{ formatDate(myPet.adoptedAtUtc) }}</div>
          </div>
          <CoinAmount :amount="coins.balanceOf(session.user.id)" pill class="fs-5" />
        </div>
        <div class="yard">
          <PetPlayground :pets="myWalker" :size="150" :height="230" />
          <button
            v-for="i in myPet.poops"
            :key="i"
            type="button"
            class="poop-btn"
            :style="{ left: `${POOP_X[i % POOP_X.length]}%` }"
            :aria-label="`Clean up (earn ${POOP_REWARD} coins)`"
            title="Tap to clean up"
            @click="scoop(myPet, i)"
          >
            <PetPoop :size="40" />
          </button>
          <div v-for="r in rewards" :key="r.id" class="reward" :style="{ left: `${r.x}%` }">
            <i class="fa-solid fa-coins" /> +{{ POOP_REWARD }}
          </div>
        </div>
        <div v-if="myPet.poops.length" class="small text-body-secondary mt-1">
          <i class="fa-solid fa-hand-sparkles me-1" />{{ myPet.name }} made a mess! Tap each pile to clean it up and earn
          {{ POOP_REWARD }} coins.
        </div>
        <div class="mood-line my-3" :class="{ sad: myPet.mood === 'Sad' }">
          <i class="fa-solid me-2" :class="myPet.mood === 'Sad' ? 'fa-face-sad-tear' : 'fa-heart'" />{{ moodText(myPet) }}
        </div>
        <div class="row g-3">
          <div class="col-sm-6">
            <div class="care-tile" :class="{ done: !myPet.hungry }">
              <i class="fa-solid fa-bowl-food care-icon" />
              <div class="flex-grow-1">
                <div class="fw-semibold">Food</div>
                <div class="small text-body-secondary">{{ myPet.hungry ? 'Not fed today' : 'Fed today' }}</div>
              </div>
              <button v-if="myPet.hungry" type="button" class="btn btn-success btn-touch" :disabled="!!busy[myPet.id]" @click="care(myPet, 'feed')">
                <span v-if="busy[myPet.id] === 'feed'" class="spinner-border spinner-border-sm me-1" />Feed
                <span class="cost"><i class="fa-solid fa-coins" /> {{ pets.foodPrice }}</span>
              </button>
              <i v-else class="fa-solid fa-circle-check text-success fs-3" />
            </div>
          </div>
          <div class="col-sm-6">
            <div class="care-tile" :class="{ done: !myPet.thirsty }">
              <i class="fa-solid fa-droplet care-icon text-info" />
              <div class="flex-grow-1">
                <div class="fw-semibold">Water</div>
                <div class="small text-body-secondary">{{ myPet.thirsty ? 'No water today' : 'Had water today' }}</div>
              </div>
              <button v-if="myPet.thirsty" type="button" class="btn btn-info btn-touch" :disabled="!!busy[myPet.id]" @click="care(myPet, 'water')">
                <span v-if="busy[myPet.id] === 'water'" class="spinner-border spinner-border-sm me-1" />Water
                <span class="cost"><i class="fa-solid fa-coins" /> {{ pets.waterPrice }}</span>
              </button>
              <i v-else class="fa-solid fa-circle-check text-success fs-3" />
            </div>
          </div>
        </div>
        <div v-if="errors[myPet.id]" class="text-danger small mt-2">{{ errors[myPet.id] }}</div>
        <div class="mt-3">
          <div class="small fw-semibold mb-1">Tricks {{ myPet.name }} can learn</div>
          <div class="d-flex flex-wrap gap-2">
            <span v-for="t in TRICKS[myPet.species]" :key="t.id" class="badge rounded-pill text-bg-secondary fw-normal">
              <i class="fa-solid fa-lock me-1" />{{ t.name }} · Lv {{ t.level }}
            </span>
          </div>
          <div class="small text-body-secondary mt-1">Levels are coming soon.</div>
        </div>
      </section>

      <section v-else class="fo-card mb-3 text-center py-4">
        <div class="d-flex justify-content-center gap-2 mb-2 opacity-75">
          <PetSprite species="dog" :size="90" />
          <PetSprite species="fuzzling" :size="90" />
          <PetSprite species="truck" :size="90" />
        </div>
        <h1 class="h4">You don't have a pet yet</h1>
        <p class="text-body-secondary mb-3">
          Earn coins by finishing chores, then adopt one in the store. You have
          <CoinAmount :amount="coins.balanceOf(session.user.id)" />.
        </p>
        <RouterLink :to="{ name: 'store' }" class="btn btn-primary btn-lg"><i class="fa-solid fa-store me-1" />Visit the Pet Store</RouterLink>
      </section>
    </template>

    <!-- The rest of the family -->
    <section v-if="others.length || !session.user">
      <div class="fo-section-title"><i class="fa-solid fa-paw me-1" /> {{ session.user ? 'Family pets' : 'Our pets' }}</div>
      <div v-if="!others.length" class="text-body-secondary">
        No pets yet. <RouterLink :to="{ name: 'store' }">Visit the Pet Store</RouterLink>
      </div>
      <div class="family-grid">
        <div v-for="p in others" :key="p.id" class="fo-card family-pet">
          <div class="d-flex align-items-center gap-2 mb-1">
            <MemberAvatar :member="session.memberById(p.ownerUserId)" :size="28" />
            <span class="small text-body-secondary text-truncate">{{ session.memberById(p.ownerUserId)?.name }}'s {{ skinOf(p.species, p.skin).name }}</span>
          </div>
          <div class="d-flex justify-content-center py-2">
            <PetSprite :species="p.species" :skin="p.skin" :mood="p.mood.toLowerCase()" :size="110" />
          </div>
          <div class="fw-semibold fs-5 text-center">{{ p.name }}</div>
          <div class="text-center small mb-2">
            <span v-if="p.mood === 'Sad'" class="text-danger"><i class="fa-regular fa-face-sad-tear me-1" />Sad</span>
            <span v-else class="text-success"><i class="fa-solid fa-heart me-1" />Happy</span>
            <span v-if="p.hungry" class="ms-2"><i class="fa-solid fa-bowl-food me-1" />Hungry</span>
            <span v-if="p.thirsty" class="ms-2"><i class="fa-solid fa-droplet text-info me-1" />Thirsty</span>
          </div>
          <div v-if="p.canCare && (p.hungry || p.thirsty)" class="d-flex gap-2 mt-auto">
            <button v-if="p.hungry" type="button" class="btn btn-sm btn-success flex-grow-1" :disabled="!!busy[p.id]" @click="care(p, 'feed')">
              Feed <span class="cost"><i class="fa-solid fa-coins" /> {{ pets.foodPrice }}</span>
            </button>
            <button v-if="p.thirsty" type="button" class="btn btn-sm btn-info flex-grow-1" :disabled="!!busy[p.id]" @click="care(p, 'water')">
              Water <span class="cost"><i class="fa-solid fa-coins" /> {{ pets.waterPrice }}</span>
            </button>
          </div>
          <div v-if="errors[p.id]" class="text-danger small mt-1">{{ errors[p.id] }}</div>
        </div>
      </div>
    </section>
  </div>
</template>

<style scoped>
.pet-page {
  max-width: 1100px;
  margin: 0 auto;
}
.yard {
  position: relative;
}
.poop-btn {
  position: absolute;
  bottom: 4px;
  z-index: 10;
  padding: 4px;
  border: 0;
  background: none;
  transform: translateX(-50%);
  cursor: pointer;
  -webkit-tap-highlight-color: transparent;
  animation: plop 0.4s ease-out;
}
.poop-btn:active {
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
.reward {
  position: absolute;
  bottom: 40px;
  z-index: 11;
  font-weight: 700;
  font-size: 1.3rem;
  color: #f59f00;
  text-shadow: 0 1px 2px rgba(0, 0, 0, 0.4);
  pointer-events: none;
  animation: reward-up 1.3s ease-out forwards;
}
@keyframes reward-up {
  from {
    opacity: 1;
    transform: translate(-50%, 0) scale(0.8);
  }
  to {
    opacity: 0;
    transform: translate(-50%, -60px) scale(1.2);
  }
}
.mood-line {
  font-size: 1.15rem;
  font-weight: 600;
  color: var(--bs-success-text-emphasis);
}
.mood-line.sad {
  color: var(--bs-danger-text-emphasis);
}
.care-tile {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  padding: 0.75rem 1rem;
  border: 1px solid var(--bs-border-color);
  border-radius: 0.75rem;
  background: var(--bs-tertiary-bg);
}
.care-tile.done {
  opacity: 0.75;
}
.care-icon {
  font-size: 1.8rem;
  width: 2.2rem;
  text-align: center;
}
.cost {
  margin-left: 0.4em;
  font-size: 0.85em;
  opacity: 0.85;
}
.family-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(220px, 100%), 1fr));
  gap: 1rem;
}
.family-pet {
  display: flex;
  flex-direction: column;
}
</style>
