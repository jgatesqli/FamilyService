<script setup>
// "Running low?" reminders based on purchase history. Suggestions are reminders, not assumptions.
defineProps({
  suggestions: { type: Array, required: true },
  busyId: { type: String, default: null },
})
const emit = defineEmits(['add', 'dismiss'])

function describe(s) {
  const every = s.intervalDays >= 1.5 ? `every ${Math.round(s.intervalDays)} days` : 'daily'
  return `${s.isCustomInterval ? 'Reminder' : 'Usually'} ${every} · last bought ${s.daysSinceLastPurchase} day${s.daysSinceLastPurchase === 1 ? '' : 's'} ago`
}
</script>

<template>
  <section v-if="suggestions.length" class="fo-card suggestions">
    <div class="fo-section-title"><i class="fa-solid fa-rotate me-1" />Running low?</div>
    <div v-for="s in suggestions" :key="s.historyId" class="d-flex align-items-center gap-2 py-2 border-bottom suggestion">
      <div class="flex-grow-1 min-w-0">
        <div class="fw-semibold text-truncate">{{ s.name }}</div>
        <div class="small text-body-secondary">{{ describe(s) }}</div>
      </div>
      <button type="button" class="btn btn-success btn-touch" :disabled="busyId === s.historyId" :aria-label="`Add ${s.name}`" @click="emit('add', s)">
        <i class="fa-solid fa-plus" />
      </button>
      <button type="button" class="btn btn-outline-secondary btn-touch" :disabled="busyId === s.historyId" :aria-label="`Dismiss ${s.name}`" title="Not now" @click="emit('dismiss', s)">
        <i class="fa-solid fa-xmark" />
      </button>
    </div>
  </section>
</template>

<style scoped>
.suggestion:last-child {
  border-bottom: none !important;
}
.min-w-0 {
  min-width: 0;
}
</style>
