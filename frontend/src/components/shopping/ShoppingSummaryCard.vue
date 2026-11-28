<script setup>
import { onMounted, ref } from 'vue'
import { shoppingApi } from '@/api/shopping'
import { useRealtime } from '@/composables/useRealtime'

// Dashboard card: how many items are on the list plus the top refill suggestions.
const summary = ref(null)
const error = ref('')
const busyId = ref(null)

async function load() {
  error.value = ''
  try {
    summary.value = await shoppingApi.summary()
  } catch (e) {
    error.value = e.message
  }
}
onMounted(load)
useRealtime('shopping', load)

async function add(s) {
  busyId.value = s.historyId
  try {
    await shoppingApi.addSuggestion(s.historyId)
    await load()
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busyId.value = null
  }
}
</script>

<template>
  <div class="fo-card">
    <div class="d-flex justify-content-between align-items-center mb-2">
      <div class="fo-section-title mb-0">Shopping</div>
      <RouterLink :to="{ name: 'shopping' }" class="small">Open list <i class="fa-solid fa-arrow-right" /></RouterLink>
    </div>
    <div v-if="error" class="small text-danger">{{ error }}</div>
    <template v-else-if="summary">
      <RouterLink :to="{ name: 'shopping' }" class="d-flex align-items-center gap-3 text-decoration-none text-body mb-2">
        <i class="fa-solid fa-cart-shopping fs-2 text-primary" />
        <span>
          <span class="fs-3 fw-semibold">{{ summary.openCount }}</span>
          <span class="text-body-secondary"> item{{ summary.openCount === 1 ? '' : 's' }} on the list</span>
        </span>
      </RouterLink>
      <div v-if="summary.topSuggestions.length">
        <div class="small text-body-secondary mb-1">Running low?</div>
        <div v-for="s in summary.topSuggestions" :key="s.historyId" class="d-flex align-items-center gap-2 py-1">
          <span class="flex-grow-1 text-truncate">{{ s.name }}</span>
          <button type="button" class="btn btn-sm btn-outline-success" :disabled="busyId === s.historyId" @click="add(s)"><i class="fa-solid fa-plus me-1" />Add</button>
        </div>
        <RouterLink v-if="summary.suggestionCount > summary.topSuggestions.length" :to="{ name: 'shopping' }" class="small">
          {{ summary.suggestionCount - summary.topSuggestions.length }} more suggestion{{ summary.suggestionCount - summary.topSuggestions.length === 1 ? '' : 's' }}
        </RouterLink>
      </div>
    </template>
    <div v-else class="text-center py-2"><span class="spinner-border spinner-border-sm" /></div>
  </div>
</template>
