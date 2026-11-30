<script setup>
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import ChoreList from '@/components/chores/ChoreList.vue'
import ChoreEditor from '@/components/chores/ChoreEditor.vue'
import CoinAmount from '@/components/common/CoinAmount.vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import { useChores, isoDay } from '@/components/chores/useChores'
import { useCoins } from '@/stores/coins'
import { useSession } from '@/stores/session'
import { useAuthPrompt } from '@/stores/authPrompt'

const session = useSession()
const coins = useCoins()
const prompt = useAuthPrompt()
const route = useRoute()
const router = useRouter()

// ---- Tabs ---------------------------------------------------------------------
const tab = ref(route.query.view || (session.user ? 'mine' : 'all'))
watch(tab, (view) => router.replace({ query: { ...route.query, view } }))
watch(
  () => route.query.view,
  (v) => v && (tab.value = v),
)
// "My chores" needs someone logged in; fall back when the session ends (e.g. family display timeout).
watch(
  () => session.user,
  (u) => {
    if (!u && tab.value === 'mine') tab.value = 'all'
  },
  { immediate: true },
)

// ---- Filters --------------------------------------------------------------------
const RANGES = [
  { key: 'today', label: 'Today' },
  { key: 'week', label: 'This week' },
  { key: 'overdue', label: 'Overdue' },
  { key: 'upcoming', label: 'Upcoming' },
  { key: 'custom', label: 'Custom' },
]
const range = ref('today')
const customFrom = ref(isoDay(0))
const customTo = ref(isoDay(6))
const memberId = ref(null)
const status = ref('')

const query = computed(() => {
  const q = { view: tab.value === 'mine' ? 'mine' : tab.value === 'awaiting' ? 'awaiting' : 'all' }
  if (memberId.value && tab.value !== 'mine') q.assigneeId = memberId.value
  if (tab.value === 'awaiting') return q
  if (status.value) q.status = status.value

  switch (range.value) {
    case 'today':
      Object.assign(q, { from: isoDay(0), to: isoDay(0), includeOverdue: true })
      break
    case 'week':
      Object.assign(q, { from: isoDay(0), to: isoDay(6), includeOverdue: true })
      break
    case 'overdue':
      Object.assign(q, { from: isoDay(-365), to: isoDay(0), status: 'Assigned' })
      break
    case 'upcoming':
      Object.assign(q, { from: isoDay(0), to: isoDay(60), includeOverdue: true })
      break
    case 'custom':
      Object.assign(q, { from: customFrom.value || undefined, to: customTo.value || undefined })
      break
  }
  return q
})

const { chores, loading, error, reload } = useChores(query)
const awaiting = useChores({ view: 'awaiting' })

const visible = computed(() => (range.value === 'overdue' && tab.value !== 'awaiting' ? chores.value.filter((c) => c.isOverdue) : chores.value))
const overdueCount = computed(() => chores.value.filter((c) => c.isOverdue).length)

// One column per person on wide screens when looking at the whole family.
const wide = ref(false)
let mq
const onMq = () => (wide.value = mq.matches)
onMounted(() => {
  mq = window.matchMedia('(min-width: 992px)')
  onMq()
  mq.addEventListener('change', onMq)
})
onUnmounted(() => mq?.removeEventListener('change', onMq))
const grouped = computed(() => wide.value && tab.value === 'all' && !memberId.value)

const emptyText = computed(() => {
  if (tab.value === 'awaiting') return 'Nothing is waiting to be checked.'
  if (range.value === 'overdue') return 'Nothing is overdue. Nice work!'
  if (tab.value === 'mine') return 'You have no chores here. Enjoy!'
  return 'No chores here.'
})

// ---- Create ----------------------------------------------------------------------
const editorOpen = ref(false)
const canAdd = computed(() => session.isParent || (session.isDisplayDevice && !session.user))

async function addChore() {
  if (!session.user) {
    const result = await prompt.request('login', 'Parents: who is assigning?')
    if (!result) return
  }
  if (!session.isParent) return
  editorOpen.value = true
}

function onChanged() {
  reload()
  awaiting.reload()
}
</script>

<template>
  <div class="chores-page">
    <div class="d-flex flex-wrap align-items-center gap-2 mb-3">
      <ul class="nav nav-pills chore-tabs flex-nowrap">
        <li v-if="session.user" class="nav-item">
          <button type="button" class="nav-link" :class="{ active: tab === 'mine' }" @click="tab = 'mine'">
            <i class="fa-solid fa-user me-1" />My chores
          </button>
        </li>
        <li class="nav-item">
          <button type="button" class="nav-link" :class="{ active: tab === 'all' }" @click="tab = 'all'">
            <i class="fa-solid fa-people-roof me-1" />Family
          </button>
        </li>
        <li class="nav-item">
          <button type="button" class="nav-link" :class="{ active: tab === 'awaiting' }" @click="tab = 'awaiting'">
            <i class="fa-solid fa-hourglass-half me-1" />To check
            <span v-if="awaiting.chores.value.length" class="badge rounded-pill text-bg-warning ms-1">{{ awaiting.chores.value.length }}</span>
          </button>
        </li>
      </ul>
      <button v-if="canAdd" type="button" class="btn btn-primary btn-lg ms-auto" @click="addChore">
        <i class="fa-solid fa-plus me-1" />Add chore
      </button>
    </div>

    <!-- Filters -->
    <div class="fo-card filters mb-3">
      <div v-if="tab !== 'awaiting'" class="d-flex flex-wrap gap-2 align-items-center">
        <div class="btn-group flex-wrap" role="group" aria-label="Date range">
          <template v-for="r in RANGES" :key="r.key">
            <input :id="`cr-${r.key}`" v-model="range" type="radio" class="btn-check" :value="r.key" />
            <label class="btn btn-outline-primary" :for="`cr-${r.key}`">
              {{ r.label }}
              <span v-if="r.key === 'overdue' && range !== 'overdue' && overdueCount" class="badge text-bg-danger ms-1">{{ overdueCount }}</span>
            </label>
          </template>
        </div>
        <template v-if="range === 'custom'">
          <input v-model="customFrom" type="date" class="form-control w-auto" aria-label="From" />
          <span>to</span>
          <input v-model="customTo" type="date" class="form-control w-auto" aria-label="To" />
        </template>
        <select v-if="range !== 'overdue'" v-model="status" class="form-select w-auto ms-lg-auto" aria-label="Status">
          <option value="">Any status</option>
          <option value="Assigned">To do</option>
          <option value="Completed">Waiting for check</option>
          <option value="Verified">Done</option>
        </select>
      </div>

      <div v-if="tab !== 'mine'" class="member-chips" :class="{ 'mt-2': tab !== 'awaiting' }">
        <button type="button" class="btn chip" :class="{ active: !memberId }" @click="memberId = null">Everyone</button>
        <button
          v-for="m in session.members"
          :key="m.id"
          type="button"
          class="btn chip"
          :class="{ active: memberId === m.id }"
          @click="memberId = memberId === m.id ? null : m.id"
        >
          <MemberAvatar :member="m" :size="26" />{{ m.name }}
          <CoinAmount :amount="coins.balanceOf(m.id)" class="small" />
        </button>
      </div>
    </div>

    <div v-if="error" class="alert alert-danger">{{ error }}</div>
    <div v-if="loading" class="text-center py-5"><span class="spinner-border" /></div>
    <ChoreList v-else :chores="visible" :group-by-member="grouped" :empty-text="emptyText" @changed="onChanged" />

    <ChoreEditor v-model="editorOpen" :default-assignee-id="memberId" @saved="onChanged" />
  </div>
</template>

<style scoped>
.chores-page {
  max-width: 1920px;
  margin: 0 auto;
}
.chore-tabs {
  overflow-x: auto;
}
.chore-tabs .nav-link {
  font-size: 1.05rem;
  padding: 0.6rem 1rem;
  white-space: nowrap;
}
.filters {
  padding: 0.75rem;
}
.member-chips {
  display: flex;
  gap: 0.5rem;
  overflow-x: auto;
  padding-bottom: 2px;
}
.chip {
  display: inline-flex;
  align-items: center;
  gap: 0.4rem;
  border-radius: 999px;
  border: 1px solid var(--bs-border-color);
  white-space: nowrap;
  min-height: 42px;
}
.chip.active {
  background: var(--bs-primary-bg-subtle);
  border-color: var(--bs-primary);
  font-weight: 600;
}
</style>
