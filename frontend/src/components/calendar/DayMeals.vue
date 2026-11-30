<script setup>
import { computed } from 'vue'
import { useSession } from '@/stores/session'
import { formatTime } from '@/utils/format'

// Meals card for the one-day view (shown above the day's events).
const props = defineProps({
  meals: { type: Array, default: () => [] },
})

const session = useSession()

const MEAL_ORDER = { Breakfast: 0, Lunch: 1, Snack: 2, Dinner: 3 }
const sortedMeals = computed(() => [...props.meals].sort((a, b) => (MEAL_ORDER[a.mealType] ?? 9) - (MEAL_ORDER[b.mealType] ?? 9)))
</script>

<template>
  <section class="fo-card">
    <div class="d-flex justify-content-between align-items-center">
      <div class="fo-section-title mb-0"><i class="fa-solid fa-utensils me-1" /> Meals</div>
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
