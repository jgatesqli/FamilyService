<script setup>
import { computed, onMounted, ref, watch } from 'vue'
import { mealsApi, MEAL_TYPE_ICONS } from '@/api/meals'
import { useRealtime } from '@/composables/useRealtime'
import { useSession } from '@/stores/session'
import { formatTime, toDateString } from '@/utils/format'

// Compact list of one day's meals for the dashboard. Dinner is emphasized.
const props = defineProps({
  date: { type: String, default: () => toDateString(new Date()) },
  title: { type: String, default: "Today's meals" },
})

const session = useSession()
const meals = ref([])
const loading = ref(true)
const error = ref('')

async function load() {
  error.value = ''
  try {
    meals.value = await mealsApi.list(props.date, props.date)
  } catch (e) {
    error.value = e.message
  } finally {
    loading.value = false
  }
}

onMounted(load)
watch(() => props.date, load)
useRealtime(['meals', 'recipes'], load)

const dinner = computed(() => meals.value.filter((m) => m.mealType === 'Dinner'))
const others = computed(() => meals.value.filter((m) => m.mealType !== 'Dinner'))
</script>

<template>
  <div class="fo-card today-meals">
    <div class="d-flex justify-content-between align-items-center mb-2">
      <div class="fo-section-title mb-0">{{ title }}</div>
      <RouterLink :to="{ name: 'meals' }" class="small">Meal plan <i class="fa-solid fa-arrow-right" /></RouterLink>
    </div>
    <div v-if="loading" class="text-center py-2"><span class="spinner-border spinner-border-sm" /></div>
    <div v-else-if="error" class="small text-danger">{{ error }}</div>
    <div v-else-if="!meals.length" class="text-body-secondary">
      Nothing planned.
      <RouterLink :to="{ name: 'meals' }">Plan a meal</RouterLink>
    </div>
    <template v-else>
      <div v-for="m in dinner" :key="m.id" class="dinner d-flex gap-3 align-items-start mb-2" :style="{ borderColor: session.household?.mealColor }">
        <i class="fa-solid fa-utensils fs-4 mt-1" :style="{ color: session.household?.mealColor }" />
        <div class="min-w-0">
          <div class="small text-body-secondary">Dinner<span v-if="m.time"> · {{ formatTime(m.time) }}</span></div>
          <div class="fs-5 fw-semibold">{{ m.displayName }}</div>
          <div v-if="m.title && m.components.length" class="small text-body-secondary">{{ m.components.map((c) => c.name).join(', ') }}</div>
          <div class="d-flex flex-wrap gap-1 mt-1">
            <RouterLink
              v-for="c in m.components.filter((x) => x.recipeId)"
              :key="c.id"
              :to="{ name: 'recipe', params: { id: c.recipeId }, query: c.servings ? { servings: c.servings } : {} }"
              class="badge rounded-pill text-bg-light border text-decoration-none"
            >
              <i class="fa-solid fa-book-open me-1" />{{ c.recipeName || c.name }}
            </RouterLink>
          </div>
        </div>
      </div>
      <div v-for="m in others" :key="m.id" class="d-flex gap-2 align-items-center small py-1">
        <i class="fa-solid fa-fw text-body-secondary" :class="MEAL_TYPE_ICONS[m.mealType]" />
        <span class="text-body-secondary">{{ m.mealType }}</span>
        <span class="text-truncate">{{ m.displayName }}</span>
      </div>
    </template>
  </div>
</template>

<style scoped>
.dinner {
  border-left: 4px solid;
  padding-left: 0.75rem;
}
.min-w-0 {
  min-width: 0;
}
</style>
