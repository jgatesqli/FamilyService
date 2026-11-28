<script setup>
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import ShoppingItemRow from '@/components/shopping/ShoppingItemRow.vue'
import ItemEditModal from '@/components/shopping/ItemEditModal.vue'
import SuggestionsPanel from '@/components/shopping/SuggestionsPanel.vue'
import GenerateListModal from '@/components/shopping/GenerateListModal.vue'
import ShoppingSettingsModal from '@/components/shopping/ShoppingSettingsModal.vue'
import { shoppingApi } from '@/api/shopping'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'
import { addDays, startOfDay, toDateString } from '@/utils/format'
import { parseIngredientLine } from '@/utils/quantity'

const session = useSession()
const route = useRoute()
const router = useRouter()

const items = ref([])
const categories = ref([])
const suggestions = ref([])
const loading = ref(true)
const error = ref('')

// Items with a toggle in flight keep their optimistic state even if a reload arrives meanwhile.
const pending = new Map()

async function load() {
  error.value = ''
  try {
    const [i, c, s] = await Promise.all([shoppingApi.items(), shoppingApi.categories(), shoppingApi.suggestions()])
    items.value = i.map((x) => (pending.has(x.id) ? { ...x, isPurchased: pending.get(x.id) } : x))
    categories.value = c
    suggestions.value = s
  } catch (e) {
    error.value = e.message
  } finally {
    loading.value = false
  }
}

onMounted(async () => {
  await load()
  if (route.query.generateFrom && route.query.generateTo) {
    generateRange.value = { from: route.query.generateFrom, to: route.query.generateTo }
    generateOpen.value = true
    router.replace({ query: {} })
  }
})
useRealtime('shopping', load)

// ---- Grouping ---------------------------------------------------------------------
const openItems = computed(() => items.value.filter((i) => !i.isPurchased))
const purchased = computed(() =>
  items.value.filter((i) => i.isPurchased).sort((a, b) => new Date(b.purchasedAtUtc || 0) - new Date(a.purchasedAtUtc || 0)),
)
const groups = computed(() => {
  const byCat = new Map()
  for (const item of openItems.value) {
    const key = categories.value.some((c) => c.id === item.categoryId) ? item.categoryId : null
    if (!byCat.has(key)) byCat.set(key, [])
    byCat.get(key).push(item)
  }
  const sortItems = (list) => list.sort((a, b) => a.name.localeCompare(b.name))
  const result = categories.value.filter((c) => byCat.has(c.id)).map((c) => ({ id: c.id, name: c.name, items: sortItems(byCat.get(c.id)) }))
  if (byCat.has(null)) result.push({ id: null, name: 'Other', items: sortItems(byCat.get(null)) })
  return result
})
const showPurchased = ref(false)

// ---- Quick add ------------------------------------------------------------------------
const quickText = ref('')
const quickCategory = ref(null)
const adding = ref(false)

async function quickAdd() {
  const parsed = parseIngredientLine(quickText.value)
  if (!parsed) return
  adding.value = true
  error.value = ''
  try {
    const item = await shoppingApi.add({
      name: parsed.name,
      quantity: parsed.quantity,
      unit: parsed.unit,
      note: parsed.note,
      categoryId: quickCategory.value,
    })
    // Merged items come back with the same id; replace or append.
    const idx = items.value.findIndex((i) => i.id === item.id)
    if (idx >= 0) items.value[idx] = item
    else items.value.push(item)
    quickText.value = ''
    quickCategory.value = null
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    adding.value = false
  }
}

// ---- Toggle (optimistic) -----------------------------------------------------------------
async function toggle(item) {
  const next = !item.isPurchased
  pending.set(item.id, next)
  item.isPurchased = next
  item.purchasedAtUtc = next ? new Date().toISOString() : null
  try {
    const saved = await shoppingApi.toggle(item.id, next)
    pending.delete(item.id)
    const idx = items.value.findIndex((i) => i.id === saved.id)
    if (idx >= 0) items.value[idx] = saved
  } catch (e) {
    pending.delete(item.id)
    item.isPurchased = !next
    if (!e.cancelled) error.value = e.message
  }
}

async function clearPurchased() {
  try {
    await shoppingApi.clearPurchased()
    items.value = items.value.filter((i) => !i.isPurchased)
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  }
}

// ---- Edit -----------------------------------------------------------------------------
const editOpen = ref(false)
const editItem = ref(null)
function edit(item) {
  editItem.value = item
  editOpen.value = true
}

// ---- Suggestions --------------------------------------------------------------------------
const suggestionBusy = ref(null)
async function addSuggestion(s) {
  suggestionBusy.value = s.historyId
  try {
    await shoppingApi.addSuggestion(s.historyId)
    await load()
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    suggestionBusy.value = null
  }
}
async function dismissSuggestion(s) {
  suggestionBusy.value = s.historyId
  try {
    await shoppingApi.dismissSuggestion(s.historyId)
    suggestions.value = suggestions.value.filter((x) => x.historyId !== s.historyId)
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    suggestionBusy.value = null
  }
}

// ---- Generate from meals ---------------------------------------------------------------------
const generateOpen = ref(false)
const generateRange = ref({ from: '', to: '' })
const generated = ref('')

function openGenerate() {
  const today = startOfDay(new Date())
  const startsOn = session.household?.weekStartsOn ?? 0
  const weekStart = addDays(today, -((today.getDay() - startsOn + 7) % 7))
  generateRange.value = { from: toDateString(today), to: toDateString(addDays(weekStart, 6)) }
  generateOpen.value = true
}

function onGenerated(added) {
  generated.value = `Added ${added.length} item${added.length === 1 ? '' : 's'} from your meal plan.`
  load()
}

// ---- Settings ---------------------------------------------------------------------------------
const settingsOpen = ref(false)
const canManage = computed(() => session.isParent || !session.user)
</script>

<template>
  <div class="shopping mx-auto">
    <div class="d-flex flex-wrap gap-2 align-items-center mb-3">
      <h1 class="h4 mb-0 me-auto">
        Shopping list <span v-if="openItems.length" class="badge rounded-pill text-bg-primary align-middle fs-6">{{ openItems.length }}</span>
      </h1>
      <button type="button" class="btn btn-outline-success btn-touch" @click="openGenerate"><i class="fa-solid fa-utensils me-1" />From meals</button>
      <button v-if="canManage" type="button" class="btn btn-outline-secondary btn-touch" aria-label="Shopping settings" @click="settingsOpen = true">
        <i class="fa-solid fa-gear" />
      </button>
    </div>

    <form class="quick-add fo-card p-2 mb-3" @submit.prevent="quickAdd">
      <div class="d-flex gap-2 flex-wrap">
        <input
          v-model="quickText"
          class="form-control form-control-lg flex-grow-1"
          placeholder="Add an item, e.g. 2 lb apples"
          aria-label="Add an item"
          enterkeyhint="done"
          autocomplete="off"
        />
        <select v-model="quickCategory" class="form-select form-select-lg category-select" aria-label="Category">
          <option :value="null">Auto category</option>
          <option v-for="c in categories" :key="c.id" :value="c.id">{{ c.name }}</option>
        </select>
        <button type="submit" class="btn btn-primary btn-lg" :disabled="adding || !quickText.trim()"><i class="fa-solid fa-plus" /><span class="ms-1 d-none d-sm-inline">Add</span></button>
      </div>
    </form>

    <div v-if="error" class="alert alert-danger alert-dismissible">
      {{ error }}<button type="button" class="btn-close" @click="error = ''" />
    </div>
    <div v-if="generated" class="alert alert-success alert-dismissible py-2">
      {{ generated }}<button type="button" class="btn-close" @click="generated = ''" />
    </div>

    <div class="row g-3">
      <div class="col-lg-8">
        <div v-if="loading" class="text-center py-5"><span class="spinner-border" /></div>
        <div v-else-if="!openItems.length" class="fo-card empty-state">
          <i class="fa-solid fa-basket-shopping" />The list is empty.
          <div class="small mt-1">Add items above, or make a list from your meal plan.</div>
        </div>
        <section v-for="g in groups" :key="g.id || 'other'" class="fo-card mb-3 py-2">
          <div class="fo-section-title mt-1 mb-0">{{ g.name }} <span class="text-body-secondary">· {{ g.items.length }}</span></div>
          <ShoppingItemRow v-for="item in g.items" :key="item.id" :item="item" @toggle="toggle" @edit="edit" />
        </section>

        <section v-if="purchased.length" class="fo-card py-2">
          <div class="d-flex align-items-center">
            <button type="button" class="btn btn-link text-body text-decoration-none px-0 me-auto" @click="showPurchased = !showPurchased">
              <i class="fa-solid me-1" :class="showPurchased ? 'fa-chevron-down' : 'fa-chevron-right'" />
              Purchased <span class="text-body-secondary">({{ purchased.length }})</span>
            </button>
            <button type="button" class="btn btn-sm btn-outline-danger" @click="clearPurchased"><i class="fa-solid fa-broom me-1" />Clear purchased</button>
          </div>
          <template v-if="showPurchased">
            <ShoppingItemRow v-for="item in purchased" :key="item.id" :item="item" @toggle="toggle" @edit="edit" />
          </template>
        </section>
      </div>

      <div class="col-lg-4">
        <SuggestionsPanel :suggestions="suggestions" :busy-id="suggestionBusy" @add="addSuggestion" @dismiss="dismissSuggestion" />
      </div>
    </div>

    <ItemEditModal v-model="editOpen" :item="editItem" :categories="categories" @saved="load" @deleted="load" />
    <GenerateListModal v-model="generateOpen" :from="generateRange.from" :to="generateRange.to" :categories="categories" @added="onGenerated" />
    <ShoppingSettingsModal v-model="settingsOpen" :categories="categories" @changed="load" />
  </div>
</template>

<style scoped>
.shopping {
  max-width: 1300px;
}
.category-select {
  max-width: 220px;
}
@media (max-width: 575.98px) {
  .category-select {
    max-width: none;
    flex: 1;
  }
}
</style>
