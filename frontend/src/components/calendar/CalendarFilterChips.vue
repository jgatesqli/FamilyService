<script setup>
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import { useSession } from '@/stores/session'

// Show/hide calendars. v-model = array of hidden keys: member ids, 'family' and 'meals'.
const hidden = defineModel({ type: Array, default: () => [] })
const session = useSession()

function toggle(key) {
  hidden.value = hidden.value.includes(key) ? hidden.value.filter((k) => k !== key) : [...hidden.value, key]
}
</script>

<template>
  <div class="filter-chips d-flex flex-wrap gap-2" role="group" aria-label="Show or hide calendars">
    <button
      v-for="m in session.members"
      :key="m.id"
      type="button"
      class="chip btn"
      :class="{ off: hidden.includes(m.id) }"
      :style="{ borderColor: m.color }"
      :aria-pressed="!hidden.includes(m.id)"
      @click="toggle(m.id)"
    >
      <MemberAvatar :member="m" :size="24" />
      <span>{{ m.name }}</span>
    </button>
    <button
      type="button"
      class="chip btn"
      :class="{ off: hidden.includes('family') }"
      :style="{ borderColor: session.household?.familyColor }"
      :aria-pressed="!hidden.includes('family')"
      @click="toggle('family')"
    >
      <MemberAvatar :family-color="session.household?.familyColor" :size="24" />
      <span>Family</span>
    </button>
    <button
      type="button"
      class="chip btn"
      :class="{ off: hidden.includes('meals') }"
      :style="{ borderColor: session.household?.mealColor }"
      :aria-pressed="!hidden.includes('meals')"
      @click="toggle('meals')"
    >
      <span class="meal-dot" :style="{ background: session.household?.mealColor }"><i class="fa-solid fa-utensils" /></span>
      <span>Meals</span>
    </button>
  </div>
</template>

<style scoped>
.chip {
  display: inline-flex;
  align-items: center;
  gap: 0.4rem;
  border: 2px solid;
  border-radius: 2rem;
  padding: 0.2rem 0.75rem 0.2rem 0.25rem;
  min-height: 40px;
  background: var(--bs-body-bg);
}
.chip.off {
  opacity: 0.4;
  text-decoration: line-through;
  border-style: dashed;
}
.meal-dot {
  width: 24px;
  height: 24px;
  border-radius: 50%;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  color: #fff;
  font-size: 0.7rem;
}
</style>
