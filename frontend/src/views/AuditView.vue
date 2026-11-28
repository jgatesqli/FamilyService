<script setup>
import { onMounted, ref, watch } from 'vue'
import { auditApi } from '@/api/auth'
import { formatDateTime } from '@/utils/format'

const PAGE = 50
const entries = ref([])
const total = ref(0)
const skip = ref(0)
const entityType = ref('')
const loading = ref(false)
const error = ref('')

const types = ['', 'CalendarEvent', 'Chore', 'Meal', 'Recipe', 'ShoppingItem', 'Photo', 'User', 'Household', 'DisplayDevice', 'ExternalCalendarAccount']

async function load() {
  loading.value = true
  error.value = ''
  try {
    const page = await auditApi.list({ entityType: entityType.value || undefined, skip: skip.value, take: PAGE })
    entries.value = page.items
    total.value = page.total
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    loading.value = false
  }
}

onMounted(load)
watch(entityType, () => {
  skip.value = 0
  load()
})
</script>

<template>
  <div class="mx-auto" style="max-width: 1100px">
    <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-3">
      <h1 class="h4 mb-0">Audit log</h1>
      <select v-model="entityType" class="form-select" style="max-width: 240px">
        <option v-for="t in types" :key="t" :value="t">{{ t || 'All activity' }}</option>
      </select>
    </div>
    <div v-if="error" class="alert alert-danger">{{ error }}</div>
    <div class="fo-card p-0 overflow-hidden">
      <div class="table-responsive">
        <table class="table table-hover mb-0 align-middle">
          <thead>
            <tr>
              <th>When</th>
              <th>Who</th>
              <th>What</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="e in entries" :key="e.id">
              <td class="text-nowrap small">{{ formatDateTime(e.timestampUtc) }}</td>
              <td class="text-nowrap">{{ e.userName }}</td>
              <td>
                <div>{{ e.summary }}</div>
                <div class="small text-body-secondary">{{ e.action }}</div>
              </td>
            </tr>
            <tr v-if="!entries.length && !loading">
              <td colspan="3" class="text-center text-body-secondary py-4">No activity yet.</td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
    <div class="d-flex justify-content-between align-items-center mt-3">
      <button type="button" class="btn btn-outline-secondary" :disabled="skip === 0" @click="(skip = Math.max(0, skip - PAGE)), load()">Newer</button>
      <span class="text-body-secondary small">{{ total ? `${skip + 1}–${Math.min(skip + PAGE, total)} of ${total}` : '' }}</span>
      <button type="button" class="btn btn-outline-secondary" :disabled="skip + PAGE >= total" @click="(skip += PAGE), load()">Older</button>
    </div>
  </div>
</template>
