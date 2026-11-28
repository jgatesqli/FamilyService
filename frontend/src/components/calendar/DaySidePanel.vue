<script setup>
import { computed } from 'vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import WeatherTodayPanel from '@/components/weather/WeatherTodayPanel.vue'
import { useSession } from '@/stores/session'
import { formatTime } from '@/utils/format'

// Side panel for the one-day view: weather, meals and that day's chores.
const props = defineProps({
  date: { type: String, required: true }, // "YYYY-MM-DD"
  chores: { type: Array, default: () => [] },
  meals: { type: Array, default: () => [] },
})

const session = useSession()

const STATUS = {
  Assigned: { label: 'To do', cls: 'text-bg-secondary', icon: 'fa-regular fa-circle' },
  Completed: { label: 'Done — needs check', cls: 'text-bg-warning', icon: 'fa-solid fa-hourglass-half' },
  Verified: { label: 'Verified', cls: 'text-bg-success', icon: 'fa-solid fa-circle-check' },
}

const sortedChores = computed(() =>
  [...props.chores].sort((a, b) => (a.status === 'Verified') - (b.status === 'Verified') || (a.dueTime || '99').localeCompare(b.dueTime || '99')),
)
const MEAL_ORDER = { Breakfast: 0, Lunch: 1, Snack: 2, Dinner: 3 }
const sortedMeals = computed(() => [...props.meals].sort((a, b) => (MEAL_ORDER[a.mealType] ?? 9) - (MEAL_ORDER[b.mealType] ?? 9)))
</script>

<template>
  <div class="d-flex flex-column gap-3">
    <section class="fo-card">
      <div class="fo-section-title">Weather</div>
      <WeatherTodayPanel :date="date" :hours="10" />
    </section>

    <section class="fo-card">
      <div class="d-flex justify-content-between align-items-center">
        <div class="fo-section-title mb-0">Meals</div>
        <RouterLink :to="{ name: 'meals' }" class="small">Plan meals</RouterLink>
      </div>
      <div v-if="!sortedMeals.length" class="text-body-secondary small mt-2">No meals planned.</div>
      <ul v-else class="list-unstyled mb-0 mt-2">
        <li v-for="m in sortedMeals" :key="m.id" class="d-flex align-items-center gap-2 py-1">
          <span class="meal-dot" :style="{ background: session.household?.mealColor }"><i class="fa-solid fa-utensils" /></span>
          <div class="min-w-0">
            <div class="fw-semibold text-truncate">{{ m.displayName || m.title }}</div>
            <div class="small text-body-secondary">{{ m.mealType }}<span v-if="m.time"> · {{ formatTime(m.time) }}</span></div>
          </div>
        </li>
      </ul>
    </section>

    <section class="fo-card">
      <div class="d-flex justify-content-between align-items-center">
        <div class="fo-section-title mb-0">Chores</div>
        <RouterLink :to="{ name: 'chores' }" class="small">All chores</RouterLink>
      </div>
      <div v-if="!sortedChores.length" class="text-body-secondary small mt-2">No chores due.</div>
      <ul v-else class="list-unstyled mb-0 mt-2">
        <li v-for="c in sortedChores" :key="c.id" class="d-flex align-items-center gap-2 py-1" :class="{ 'opacity-50': c.status === 'Verified' }">
          <MemberAvatar :member="session.memberById(c.assigneeUserId)" :size="30" />
          <div class="flex-grow-1 min-w-0">
            <div class="fw-semibold text-truncate" :class="{ 'text-decoration-line-through': c.status === 'Verified' }">{{ c.title }}</div>
            <div class="small" :class="c.isOverdue ? 'text-danger' : 'text-body-secondary'">
              <span v-if="c.isOverdue"><i class="fa-solid fa-triangle-exclamation me-1" />Overdue</span>
              <span v-else-if="c.dueTime">Due {{ formatTime(c.dueTime) }}</span>
            </div>
          </div>
          <span class="badge" :class="STATUS[c.status]?.cls || 'text-bg-secondary'" :title="STATUS[c.status]?.label">
            <i :class="STATUS[c.status]?.icon" />
          </span>
        </li>
      </ul>
    </section>
  </div>
</template>

<style scoped>
.meal-dot {
  width: 30px;
  height: 30px;
  border-radius: 50%;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  color: #fff;
  font-size: 0.8rem;
  flex-shrink: 0;
}
.min-w-0 {
  min-width: 0;
}
</style>
