<script setup>
import { computed, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import MealEditorModal from '@/components/meals/MealEditorModal.vue'
import { mealsApi, MEAL_TYPES, MEAL_TYPE_ICONS } from '@/api/meals'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'
import { addDays, formatDate, formatTime, startOfDay, toDateString } from '@/utils/format'

const session = useSession()
const router = useRouter()

// ---- Week navigation --------------------------------------------------------
function weekStart(date) {
  const d = startOfDay(date)
  const startsOn = session.household?.weekStartsOn ?? 0
  const diff = (d.getDay() - startsOn + 7) % 7
  return addDays(d, -diff)
}

const start = ref(weekStart(new Date()))
const days = computed(() => Array.from({ length: 7 }, (_, i) => addDays(start.value, i)))
const from = computed(() => toDateString(days.value[0]))
const to = computed(() => toDateString(days.value[6]))
const today = toDateString(new Date())
const rangeLabel = computed(() => `${formatDate(days.value[0], { month: 'short', day: 'numeric' })} – ${formatDate(days.value[6], { month: 'short', day: 'numeric', year: 'numeric' })}`)
const isThisWeek = computed(() => from.value === toDateString(weekStart(new Date())))

function shiftWeek(delta) {
  start.value = addDays(start.value, delta * 7)
}

// ---- Which meal types are shown (remembered per device) ---------------------------
const STORAGE_KEY = 'meals.visibleTypes'
function loadVisible() {
  try {
    const saved = JSON.parse(localStorage.getItem(STORAGE_KEY))
    if (Array.isArray(saved) && saved.length) return saved
  } catch {
    /* ignore */
  }
  return ['Dinner']
}
const visibleTypes = ref(loadVisible())
watch(
  visibleTypes,
  (v) => {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(v))
    } catch {
      /* ignore */
    }
  },
  { deep: true },
)
function toggleType(t) {
  if (t === 'Dinner') return
  visibleTypes.value = visibleTypes.value.includes(t) ? visibleTypes.value.filter((x) => x !== t) : [...visibleTypes.value, t]
}
// Types are shown if enabled, or if that type has a meal planned this week.
const shownTypes = computed(() => MEAL_TYPES.filter((t) => visibleTypes.value.includes(t) || meals.value.some((m) => m.mealType === t)))

// ---- Data ------------------------------------------------------------------
const meals = ref([])
const loading = ref(true)
const error = ref('')

async function load() {
  error.value = ''
  try {
    meals.value = await mealsApi.list(from.value, to.value)
  } catch (e) {
    error.value = e.message
  } finally {
    loading.value = false
  }
}
onMounted(load)
watch(from, load)
watch(() => session.household?.weekStartsOn, () => (start.value = weekStart(start.value)))
useRealtime(['meals', 'recipes'], load)

function mealsFor(date, type) {
  const d = toDateString(date)
  return meals.value.filter((m) => m.date === d && m.mealType === type)
}

const canPlan = computed(() => session.isParent || !session.user)

// ---- Editor -------------------------------------------------------------------
const editorOpen = ref(false)
const editingMeal = ref(null)
const editorDefaults = ref({})

function openNew(date, mealType) {
  editingMeal.value = null
  editorDefaults.value = { date: toDateString(date), mealType }
  editorOpen.value = true
}

function openMeal(m) {
  editingMeal.value = m
  editorOpen.value = true
}

function makeShoppingList() {
  router.push({ name: 'shopping', query: { generateFrom: from.value, generateTo: to.value } })
}
</script>

<template>
  <div class="meals-view">
    <div class="d-flex flex-wrap align-items-center gap-2 mb-3">
      <div class="btn-group">
        <button type="button" class="btn btn-outline-secondary btn-touch" aria-label="Previous week" @click="shiftWeek(-1)"><i class="fa-solid fa-chevron-left" /></button>
        <button type="button" class="btn btn-outline-secondary btn-touch" :disabled="isThisWeek" @click="start = weekStart(new Date())">This week</button>
        <button type="button" class="btn btn-outline-secondary btn-touch" aria-label="Next week" @click="shiftWeek(1)"><i class="fa-solid fa-chevron-right" /></button>
      </div>
      <h1 class="h5 mb-0 me-auto">{{ rangeLabel }}</h1>
      <div class="btn-group" role="group" aria-label="Meal types shown">
        <button
          v-for="t in MEAL_TYPES"
          :key="t"
          type="button"
          class="btn btn-sm"
          :class="shownTypes.includes(t) ? 'btn-primary' : 'btn-outline-primary'"
          :disabled="t === 'Dinner'"
          @click="toggleType(t)"
        >
          <i class="fa-solid me-1" :class="MEAL_TYPE_ICONS[t]" /><span class="d-none d-sm-inline">{{ t }}</span>
        </button>
      </div>
      <button type="button" class="btn btn-success" @click="makeShoppingList"><i class="fa-solid fa-cart-plus me-1" />Make shopping list</button>
    </div>

    <div v-if="error" class="alert alert-danger">{{ error }}</div>
    <div v-if="loading" class="text-center py-5"><span class="spinner-border" /></div>

    <!--
      DOM order is day -> meal type so phones get a simple list per day. On wide screens the same cells are
      placed into a 7-column grid (one row per meal type) with explicit grid positions.
    -->
    <div v-else class="week-grid" :style="{ '--rows': shownTypes.length }">
      <template v-for="(day, di) in days" :key="day.toISOString()">
        <div class="day-header" :class="{ today: toDateString(day) === today }" :style="{ gridColumn: di + 1, gridRow: 1 }">
          <span class="fw-semibold">{{ formatDate(day, { weekday: 'short' }) }}</span>
          <span class="day-num">{{ day.getDate() }}</span>
        </div>
        <div
          v-for="(type, ti) in shownTypes"
          :key="type"
          class="slot"
          :class="[`slot-${type.toLowerCase()}`, { today: toDateString(day) === today }]"
          :style="{ gridColumn: di + 1, gridRow: ti + 2 }"
        >
          <div class="slot-label"><i class="fa-solid fa-fw me-1" :class="MEAL_TYPE_ICONS[type]" />{{ type }}</div>
          <button
            v-for="m in mealsFor(day, type)"
            :key="m.id"
            type="button"
            class="meal-card"
            :style="type === 'Dinner' ? { borderLeftColor: session.household?.mealColor } : {}"
            @click="openMeal(m)"
          >
            <span class="meal-name">{{ m.displayName }}</span>
            <span v-if="m.time" class="meal-time">{{ formatTime(m.time) }}</span>
            <span v-if="m.title && m.components.length" class="meal-sub">{{ m.components.map((c) => c.name).join(', ') }}</span>
            <span v-if="m.components.some((c) => c.recipeId)" class="meal-sub"><i class="fa-solid fa-book-open me-1" />{{ m.components.filter((c) => c.recipeId).length }} recipe{{ m.components.filter((c) => c.recipeId).length === 1 ? '' : 's' }}</span>
          </button>
          <button v-if="canPlan" type="button" class="add-btn" :aria-label="`Add ${type} on ${formatDate(day)}`" @click="openNew(day, type)">
            <i class="fa-solid fa-plus" /><span class="ms-1 add-text">Add</span>
          </button>
        </div>
      </template>
    </div>

    <MealEditorModal v-model="editorOpen" :meal="editingMeal" :defaults="editorDefaults" @saved="load" @deleted="load" />
  </div>
</template>

<style scoped>
.week-grid {
  display: block;
}
.day-header {
  display: flex;
  align-items: baseline;
  gap: 0.5rem;
  padding: 0.75rem 0.25rem 0.25rem;
  border-bottom: 2px solid var(--bs-border-color);
  margin-top: 0.5rem;
}
.day-header.today {
  color: var(--bs-primary);
  border-bottom-color: var(--bs-primary);
}
.day-num {
  font-size: 1.25rem;
}
.slot {
  padding: 0.4rem 0.25rem;
  display: flex;
  flex-direction: column;
  gap: 0.35rem;
}
.slot-label {
  font-size: 0.75rem;
  text-transform: uppercase;
  letter-spacing: 0.05em;
  color: var(--bs-secondary-color);
}
.meal-card {
  text-align: left;
  border: 1px solid var(--bs-border-color);
  border-left: 4px solid var(--bs-secondary-border-subtle);
  background: var(--bs-body-bg);
  border-radius: var(--fo-sketch-radius);
  padding: 0.5rem 0.65rem;
  display: flex;
  flex-direction: column;
  min-height: 48px;
}
.meal-card:hover {
  background: var(--bs-tertiary-bg);
}
.slot-dinner .meal-card {
  border-left-width: 5px;
}
.slot-dinner .meal-name {
  font-size: 1.05rem;
  font-weight: 600;
}
.meal-time,
.meal-sub {
  font-size: 0.8rem;
  color: var(--bs-secondary-color);
}
.add-btn {
  border: 1px dashed var(--bs-border-color);
  background: transparent;
  border-radius: var(--fo-sketch-radius);
  color: var(--bs-secondary-color);
  min-height: 44px;
  font-size: 0.9rem;
}
.add-btn:hover {
  color: var(--bs-primary);
  border-color: var(--bs-primary);
}

/* Wide screens: 7 columns, one row per meal type (dinner row is taller). */
@media (min-width: 992px) {
  .week-grid {
    display: grid;
    grid-template-columns: repeat(7, minmax(0, 1fr));
    column-gap: 0.5rem;
    align-items: stretch;
  }
  .day-header {
    flex-direction: column;
    align-items: center;
    margin-top: 0;
    gap: 0;
  }
  .slot {
    background: var(--bs-tertiary-bg);
    border-radius: var(--fo-sketch-radius);
    margin-top: 0.5rem;
    padding: 0.5rem;
  }
  .slot.today {
    background: var(--bs-primary-bg-subtle);
  }
  .slot-dinner {
    min-height: 160px;
  }
  .add-btn {
    margin-top: auto;
  }
  .add-text {
    display: none;
  }
}
</style>
