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
import { formatDate, formatTime } from '@/utils/format'

// Your pet (feed it and give it water every day, play with it to earn XP) and the rest of the family's pets.
const session = useSession()
const pets = usePets()
const coins = useCoins()
onMounted(() => Promise.all([pets.load(), coins.load()]))
useRealtime('pets', pets.load)
useRealtime('coins', coins.load)

const myPet = computed(() => session.user && pets.petOf(session.user.id))
const myWalker = computed(() => pets.walkers.filter((w) => w.key === myPet.value?.id))
const others = computed(() => pets.pets.filter((p) => p.id !== myPet.value?.id))
const playground = ref(null)
const busy = reactive({})
const errors = reactive({})

// Ticks so "next XP play" buttons switch on when the hour is up.
const now = ref(Date.now())
const nowTimer = setInterval(() => (now.value = Date.now()), 30_000)
onBeforeUnmount(() => clearInterval(nowTimer))

// ---- XP and levels ----------------------------------------------------------------
function xpProgress(pet) {
  if (pet.nextLevelXp == null) return 100
  return Math.round((100 * (pet.xp - pet.levelXp)) / (pet.nextLevelXp - pet.levelXp))
}
const tricksOf = (pet) => TRICKS[pet.species] || []

// "+40 XP" / "+2 coins" bursts floating up from the yard: { id, x, text, kind }
const bursts = ref([])
let burstId = 0
function burst(x, text, kind) {
  const id = ++burstId
  bursts.value.push({ id, x, text, kind })
  setTimeout(() => (bursts.value = bursts.value.filter((b) => b.id !== id)), 1300)
}

// Level-up celebration: { name, level, tricks: [newly learned] }
const celebration = ref(null)
let celebrationTimer
function celebrate(before, after) {
  if (after.level <= before.level) return
  const learned = tricksOf(after).filter((t) => t.level > before.level && t.level <= after.level)
  celebration.value = { name: after.name, level: after.level, tricks: learned }
  clearTimeout(celebrationTimer)
  celebrationTimer = setTimeout(() => (celebration.value = null), learned.length ? 5000 : 3500)
}
onBeforeUnmount(() => clearTimeout(celebrationTimer))

/** Runs a care action that returns { pet, xpGained }: updates the pet, shows the XP and any level-up. */
async function act(pet, kind, call) {
  busy[pet.id] = kind
  errors[pet.id] = ''
  try {
    const result = await call()
    pets.update(result.pet)
    coins.load()
    if (pet.id === myPet.value?.id && result.xpGained) burst(50, `+${result.xpGained} XP`, 'xp')
    celebrate(pet, result.pet)
    return result
  } catch (e) {
    if (!e.cancelled) errors[pet.id] = e.message
  } finally {
    busy[pet.id] = ''
  }
}

// The pet's owner pays for special food, whoever does the feeding.
const feed = (pet, kind = 'basic') => act(pet, kind, () => petsApi.feed(pet.id, kind))
const water = (pet) => act(pet, 'water', () => petsApi.water(pet.id))

function playState(pet) {
  if (pet.nextPlayXpAtUtc == null) return { xp: false, text: `Played ${pet.playsToday}/${pets.playsPerDay} today. Just for fun now!` }
  const next = new Date(pet.nextPlayXpAtUtc)
  if (next > now.value) return { xp: false, text: `Played ${pet.playsToday}/${pets.playsPerDay} today. More XP at ${formatTime(next)}.` }
  return { xp: true, text: `Played ${pet.playsToday}/${pets.playsPerDay} today` }
}

async function play(pet) {
  playground.value?.perform(pet.id)
  await act(pet, 'play', () => petsApi.play(pet.id))
}

// ---- Poop -------------------------------------------------------------------------
// Each pet poops once a day; the server decides when and where (poopX, % across the yard). Reload when it's
// due so it shows up on its own.
const POOP_REWARD = 2
let poopTimer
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
    const result = await petsApi.scoop(pet.id, index)
    pets.update(result.pet)
    coins.load()
    const x = pet.poopX
    burst(x, `+${POOP_REWARD}`, 'coins')
    if (result.xpGained) setTimeout(() => burst(x, `+${result.xpGained} XP`, 'xp'), 250)
    celebrate(pet, result.pet)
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
            <h1 class="h3 mb-0">{{ myPet.name }} <span class="level-badge">Lv {{ myPet.level }}</span></h1>
            <div class="text-body-secondary">{{ skinOf(myPet.species, myPet.skin).name }} · adopted {{ formatDate(myPet.adoptedAtUtc) }}</div>
          </div>
          <CoinAmount :amount="coins.balanceOf(session.user.id)" pill class="fs-5" />
        </div>
        <div class="xp mb-2">
          <div class="progress" role="progressbar" :aria-valuenow="xpProgress(myPet)" aria-valuemin="0" aria-valuemax="100" aria-label="XP to the next level">
            <div class="progress-bar xp-bar" :style="{ width: `${xpProgress(myPet)}%` }" />
          </div>
          <div class="small text-body-secondary mt-1">
            <template v-if="myPet.nextLevelXp != null">
              {{ (myPet.xp - myPet.levelXp).toLocaleString() }} / {{ (myPet.nextLevelXp - myPet.levelXp).toLocaleString() }} XP to level
              {{ myPet.level + 1 }}
            </template>
            <template v-else>Top level! {{ myPet.xp.toLocaleString() }} XP</template>
          </div>
        </div>
        <div class="yard">
          <PetPlayground ref="playground" :pets="myWalker" :size="150" :height="240" />
          <button
            v-for="i in myPet.poops"
            :key="i"
            type="button"
            class="poop-btn"
            :style="{ left: `${myPet.poopX}%` }"
            :aria-label="`Clean up (earn ${POOP_REWARD} coins)`"
            title="Tap to clean up"
            @click="scoop(myPet, i)"
          >
            <PetPoop :size="40" />
          </button>
          <div v-for="b in bursts" :key="b.id" class="burst" :class="b.kind" :style="{ left: `${b.x}%` }">
            <i v-if="b.kind === 'coins'" class="fa-solid fa-coins" /><i v-else class="fa-solid fa-star" /> {{ b.text }}
          </div>
        </div>
        <div v-if="myPet.poops.length" class="small text-body-secondary mt-1">
          <i class="fa-solid fa-hand-sparkles me-1" />{{ myPet.name }} made a mess! Tap it to clean it up and earn {{ POOP_REWARD }} coins and
          {{ pets.scoopXp }} XP.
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
              <button v-if="myPet.hungry" type="button" class="btn btn-success btn-touch" :disabled="!!busy[myPet.id]" @click="feed(myPet)">
                <span v-if="busy[myPet.id] === 'basic'" class="spinner-border spinner-border-sm me-1" />Feed <span class="cost">free</span>
              </button>
              <i v-else class="fa-solid fa-circle-check text-success fs-3" />
            </div>
          </div>
          <div class="col-sm-6">
            <div class="care-tile" :class="{ done: myPet.hadSpecialFood }">
              <i class="fa-solid fa-drumstick-bite care-icon text-warning" />
              <div class="flex-grow-1">
                <div class="fw-semibold">Special food <span class="xp-tag">+{{ pets.specialFoodXp }} XP</span></div>
                <div class="small text-body-secondary">{{ myPet.hadSpecialFood ? 'Had a treat meal today' : 'A tasty meal, once a day' }}</div>
              </div>
              <button
                v-if="!myPet.hadSpecialFood"
                type="button"
                class="btn btn-warning btn-touch"
                :disabled="!!busy[myPet.id]"
                @click="feed(myPet, 'special')"
              >
                <span v-if="busy[myPet.id] === 'special'" class="spinner-border spinner-border-sm me-1" />Feed
                <span class="cost"><i class="fa-solid fa-coins" /> {{ pets.specialFoodPrice }}</span>
              </button>
              <i v-else class="fa-solid fa-circle-check text-success fs-3" />
            </div>
          </div>
          <div class="col-sm-6">
            <div class="care-tile" :class="{ done: !myPet.thirsty }">
              <i class="fa-solid fa-droplet care-icon text-info" />
              <div class="flex-grow-1">
                <div class="fw-semibold">Water <span class="xp-tag">+{{ pets.waterXp }} XP</span></div>
                <div class="small text-body-secondary">{{ myPet.thirsty ? 'No water today' : 'Had water today' }}</div>
              </div>
              <button v-if="myPet.thirsty" type="button" class="btn btn-info btn-touch" :disabled="!!busy[myPet.id]" @click="water(myPet)">
                <span v-if="busy[myPet.id] === 'water'" class="spinner-border spinner-border-sm me-1" />Water <span class="cost">free</span>
              </button>
              <i v-else class="fa-solid fa-circle-check text-success fs-3" />
            </div>
          </div>
          <div class="col-sm-6">
            <div class="care-tile" :class="{ done: !playState(myPet).xp }">
              <i class="fa-solid fa-baseball care-icon text-primary" />
              <div class="flex-grow-1">
                <div class="fw-semibold">Play <span v-if="playState(myPet).xp" class="xp-tag">+{{ pets.playXp }} XP</span></div>
                <div class="small text-body-secondary">{{ playState(myPet).text }}</div>
              </div>
              <button type="button" class="btn btn-primary btn-touch" :disabled="!!busy[myPet.id]" @click="play(myPet)">
                <span v-if="busy[myPet.id] === 'play'" class="spinner-border spinner-border-sm me-1" />Play
              </button>
            </div>
          </div>
        </div>
        <div v-if="errors[myPet.id]" class="text-danger small mt-2">{{ errors[myPet.id] }}</div>
        <div class="mt-3">
          <div class="small fw-semibold mb-1">{{ myPet.name }}'s tricks</div>
          <div class="d-flex flex-wrap gap-2">
            <span
              v-for="t in tricksOf(myPet)"
              :key="t.id"
              class="badge rounded-pill fw-normal"
              :class="t.level <= myPet.level ? 'text-bg-success' : 'text-bg-secondary'"
            >
              <template v-if="t.level <= myPet.level"><i class="fa-solid fa-star me-1" />{{ t.name }}</template>
              <template v-else><i class="fa-solid fa-lock me-1" />{{ t.name }} · unlocks at Lv {{ t.level }}</template>
            </span>
          </div>
          <div class="small text-body-secondary mt-1">
            Earn XP with special food, water, playing and cleaning up. {{ myPet.name }} grows a little with every level.
          </div>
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
          <div class="fw-semibold fs-5 text-center">{{ p.name }} <span class="level-badge">Lv {{ p.level }}</span></div>
          <div class="text-center small mb-2">
            <span v-if="p.mood === 'Sad'" class="text-danger"><i class="fa-regular fa-face-sad-tear me-1" />Sad</span>
            <span v-else class="text-success"><i class="fa-solid fa-heart me-1" />Happy</span>
            <span v-if="p.hungry" class="ms-2"><i class="fa-solid fa-bowl-food me-1" />Hungry</span>
            <span v-if="p.thirsty" class="ms-2"><i class="fa-solid fa-droplet text-info me-1" />Thirsty</span>
          </div>
          <div v-if="p.canCare && (p.hungry || p.thirsty)" class="d-flex gap-2 mt-auto">
            <button v-if="p.hungry" type="button" class="btn btn-sm btn-success flex-grow-1" :disabled="!!busy[p.id]" @click="feed(p)">
              Feed <span class="cost">free</span>
            </button>
            <button v-if="p.thirsty" type="button" class="btn btn-sm btn-info flex-grow-1" :disabled="!!busy[p.id]" @click="water(p)">
              Water <span class="cost">free</span>
            </button>
          </div>
          <div v-if="errors[p.id]" class="text-danger small mt-1">{{ errors[p.id] }}</div>
        </div>
      </div>
    </section>

    <!-- Level-up celebration -->
    <Transition name="pop">
      <div v-if="celebration" class="level-up" role="status" @click="celebration = null">
        <div class="level-up-card">
          <div class="stars" aria-hidden="true">
            <i v-for="n in 8" :key="n" class="fa-solid fa-star" :style="{ '--a': `${n * 45}deg` }" />
          </div>
          <div class="level-up-title">Level {{ celebration.level }}!</div>
          <div class="fs-5">{{ celebration.name }} reached level {{ celebration.level }}!</div>
          <div v-for="t in celebration.tricks" :key="t.id" class="mt-2 fw-semibold">
            <i class="fa-solid fa-wand-magic-sparkles me-1" />New trick: {{ t.name }}
          </div>
        </div>
      </div>
    </Transition>
  </div>
</template>

<style scoped>
.pet-page {
  max-width: 1100px;
  margin: 0 auto;
}
.level-badge {
  display: inline-block;
  padding: 0.1em 0.5em;
  border-radius: 999px;
  background: #7048e8;
  color: #fff;
  font-size: 0.6em;
  font-weight: 700;
  vertical-align: middle;
}
.family-pet .level-badge {
  font-size: 0.7em;
}
.xp .progress {
  height: 0.8rem;
}
.xp-bar {
  background: linear-gradient(90deg, #845ef7, #cc5de8);
  transition: width 0.6s ease;
}
.xp-tag {
  margin-left: 0.3em;
  font-size: 0.8em;
  font-weight: 600;
  color: #7048e8;
}
[data-bs-theme='dark'] .xp-tag {
  color: #b197fc;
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
.burst {
  position: absolute;
  bottom: 40px;
  z-index: 11;
  font-weight: 700;
  font-size: 1.3rem;
  white-space: nowrap;
  color: #f59f00;
  text-shadow: 0 1px 2px rgba(0, 0, 0, 0.4);
  pointer-events: none;
  animation: burst-up 1.3s ease-out forwards;
}
.burst.xp {
  bottom: 90px;
  color: #b197fc;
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
  height: 100%;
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
.level-up {
  position: fixed;
  inset: 0;
  z-index: 1080;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 1rem;
  background: rgba(0, 0, 0, 0.35);
}
.level-up-card {
  position: relative;
  max-width: 420px;
  padding: 2rem 2.5rem;
  border-radius: 1.25rem;
  background: var(--bs-body-bg);
  text-align: center;
  box-shadow: 0 10px 40px rgba(0, 0, 0, 0.35);
}
.level-up-title {
  font-size: 2.6rem;
  font-weight: 800;
  color: #7048e8;
}
.stars {
  position: absolute;
  left: 50%;
  top: 50%;
  pointer-events: none;
}
.stars i {
  position: absolute;
  color: #fcc419;
  font-size: 1.4rem;
  animation: star-burst 1.2s ease-out forwards;
}
@keyframes star-burst {
  from {
    opacity: 1;
    transform: rotate(var(--a)) translateY(0) scale(0.5);
  }
  to {
    opacity: 0;
    transform: rotate(var(--a)) translateY(-160px) scale(1.2);
  }
}
.pop-enter-active {
  transition: opacity 0.2s ease;
}
.pop-enter-active .level-up-card {
  animation: pop-in 0.4s cubic-bezier(0.34, 1.56, 0.64, 1);
}
.pop-leave-active {
  transition: opacity 0.3s ease;
}
.pop-enter-from,
.pop-leave-to {
  opacity: 0;
}
@keyframes pop-in {
  from {
    transform: scale(0.6);
  }
  to {
    transform: scale(1);
  }
}
@media (prefers-reduced-motion: reduce) {
  .stars,
  .burst {
    animation: none;
  }
}
</style>
