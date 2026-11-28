<script setup>
import { computed, ref, watch } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import { shoppingApi } from '@/api/shopping'
import { formatDate } from '@/utils/format'

// Parents: manage categories (add, rename, reorder, delete) and replenishment reminder intervals.
const props = defineProps({
  modelValue: { type: Boolean, default: false },
  categories: { type: Array, default: () => [] },
})
const emit = defineEmits(['update:modelValue', 'changed'])

const open = computed({ get: () => props.modelValue, set: (v) => emit('update:modelValue', v) })
const tab = ref('categories')
const list = ref([])
const newName = ref('')
const history = ref([])
const error = ref('')
const historySearch = ref('')

watch(
  () => props.modelValue,
  async (v) => {
    if (!v) return
    error.value = ''
    list.value = props.categories.map((c) => ({ ...c, editName: c.name }))
    try {
      history.value = (await shoppingApi.history()).map((h) => ({ ...h, interval: h.expectedIntervalDays ?? '' }))
    } catch (e) {
      if (!e.cancelled) error.value = e.message
    }
  },
)
watch(
  () => props.categories,
  (cats) => {
    if (open.value) list.value = cats.map((c) => ({ ...c, editName: c.name }))
  },
)

async function run(fn) {
  error.value = ''
  try {
    await fn()
    emit('changed')
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  }
}

const addCategory = () =>
  run(async () => {
    if (!newName.value.trim()) return
    await shoppingApi.createCategory(newName.value.trim())
    newName.value = ''
  })

const rename = (c) => run(() => (c.editName.trim() && c.editName !== c.name ? shoppingApi.updateCategory(c.id, c.editName.trim(), null) : null))

const remove = (c) => run(() => shoppingApi.deleteCategory(c.id))

const move = (i, delta) =>
  run(async () => {
    const j = i + delta
    if (j < 0 || j >= list.value.length) return
    const [x] = list.value.splice(i, 1)
    list.value.splice(j, 0, x)
    await shoppingApi.reorderCategories(list.value.map((c) => c.id))
  })

const saveInterval = (h) =>
  run(async () => {
    const value = h.interval === '' || h.interval === null ? null : Number(h.interval)
    const saved = await shoppingApi.updateHistory(h.id, value)
    h.expectedIntervalDays = saved.expectedIntervalDays
  })

const filteredHistory = computed(() => {
  const q = historySearch.value.trim().toLowerCase()
  return q ? history.value.filter((h) => h.name.toLowerCase().includes(q)) : history.value
})
</script>

<template>
  <AppModal v-model="open" title="Shopping settings" size="lg">
    <ul class="nav nav-tabs mb-3">
      <li class="nav-item">
        <button type="button" class="nav-link" :class="{ active: tab === 'categories' }" @click="tab = 'categories'">Categories</button>
      </li>
      <li class="nav-item">
        <button type="button" class="nav-link" :class="{ active: tab === 'reminders' }" @click="tab = 'reminders'">Refill reminders</button>
      </li>
    </ul>
    <div v-if="error" class="alert alert-danger py-2">{{ error }}</div>

    <div v-if="tab === 'categories'">
      <p class="small text-body-secondary">Order the categories the way you walk through your store.</p>
      <div v-for="(c, i) in list" :key="c.id" class="d-flex gap-2 align-items-center mb-2">
        <div class="btn-group btn-group-sm">
          <button type="button" class="btn btn-outline-secondary" :disabled="i === 0" aria-label="Move up" @click="move(i, -1)"><i class="fa-solid fa-arrow-up" /></button>
          <button type="button" class="btn btn-outline-secondary" :disabled="i === list.length - 1" aria-label="Move down" @click="move(i, 1)"><i class="fa-solid fa-arrow-down" /></button>
        </div>
        <input v-model="c.editName" class="form-control" maxlength="50" @blur="rename(c)" @keydown.enter.prevent="rename(c)" />
        <button type="button" class="btn btn-sm btn-outline-danger" :aria-label="`Delete ${c.name}`" @click="remove(c)"><i class="fa-solid fa-trash" /></button>
      </div>
      <form class="input-group mt-3" @submit.prevent="addCategory">
        <input v-model="newName" class="form-control" placeholder="New category" maxlength="50" />
        <button type="submit" class="btn btn-primary">Add</button>
      </form>
    </div>

    <div v-else>
      <p class="small text-body-secondary">
        Items you've bought before. Set how often you usually need each one; otherwise the app learns from your purchases (after two). Leave empty to use the
        learned average.
      </p>
      <input v-model="historySearch" class="form-control mb-2" placeholder="Filter items" />
      <div v-if="!history.length" class="text-body-secondary">Nothing bought yet — check items off your list and they'll appear here.</div>
      <div class="table-responsive">
        <table class="table table-sm align-middle">
          <thead>
            <tr>
              <th>Item</th>
              <th class="d-none d-sm-table-cell">Last bought</th>
              <th class="d-none d-sm-table-cell">Learned</th>
              <th style="width: 150px">Remind every</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="h in filteredHistory" :key="h.id">
              <td>{{ h.name }} <span class="small text-body-secondary">×{{ h.purchaseCount }}</span></td>
              <td class="d-none d-sm-table-cell small">{{ h.lastPurchasedAtUtc ? formatDate(h.lastPurchasedAtUtc) : '—' }}</td>
              <td class="d-none d-sm-table-cell small">{{ h.averageIntervalDays && h.purchaseCount >= 2 ? `${Math.round(h.averageIntervalDays)} days` : '—' }}</td>
              <td>
                <div class="input-group input-group-sm">
                  <input v-model="h.interval" type="number" min="1" max="730" class="form-control" @change="saveInterval(h)" />
                  <span class="input-group-text">days</span>
                </div>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
    <template #footer>
      <button type="button" class="btn btn-primary" @click="open = false">Done</button>
    </template>
  </AppModal>
</template>
