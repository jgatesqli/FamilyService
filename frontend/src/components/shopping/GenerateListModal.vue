<script setup>
import { computed, ref, watch } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import { shoppingApi } from '@/api/shopping'
import { useDirtyGuard } from '@/composables/useUiGuards'
import { formatQuantity, parseIngredientLine, parseQuantity } from '@/utils/quantity'
import { formatDate } from '@/utils/format'

// Step 1: pick a date range. Step 2: review the consolidated ingredients (untick, edit, add extras).
// Step 3: confirm -> items are added to the list.
const props = defineProps({
  modelValue: { type: Boolean, default: false },
  from: { type: String, default: '' },
  to: { type: String, default: '' },
  categories: { type: Array, default: () => [] },
})
const emit = defineEmits(['update:modelValue', 'added'])

const open = computed({ get: () => props.modelValue, set: (v) => emit('update:modelValue', v) })
const step = ref(1)
const range = ref({ from: '', to: '' })
const rows = ref([])
const extra = ref('')
const busy = ref(false)
const error = ref('')

watch(
  () => props.modelValue,
  (v) => {
    if (!v) return
    step.value = 1
    rows.value = []
    error.value = ''
    extra.value = ''
    range.value = { from: props.from, to: props.to }
  },
)

const reviewing = computed(() => open.value && step.value === 2 && rows.value.length > 0)
useDirtyGuard(reviewing)

async function generate() {
  busy.value = true
  error.value = ''
  try {
    const items = await shoppingApi.generate(range.value.from, range.value.to)
    rows.value = items.map((i) => ({
      include: !i.alreadyOnList,
      name: i.name,
      quantity: formatQuantity(i.quantity),
      unit: i.unit || '',
      categoryId: i.categoryId,
      sources: i.sources,
      alreadyOnList: i.alreadyOnList,
    }))
    step.value = 2
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busy.value = false
  }
}

function addExtra() {
  const parsed = parseIngredientLine(extra.value)
  if (!parsed) return
  rows.value.push({
    include: true,
    name: parsed.name,
    quantity: formatQuantity(parsed.quantity),
    unit: parsed.unit || '',
    categoryId: null,
    sources: ['Added by you'],
    alreadyOnList: false,
    extra: true,
  })
  extra.value = ''
}

const selectedCount = computed(() => rows.value.filter((r) => r.include && r.name.trim()).length)

function setAll(value) {
  rows.value.forEach((r) => (r.include = value))
}

async function confirm() {
  busy.value = true
  error.value = ''
  try {
    const items = rows.value
      .filter((r) => r.include && r.name.trim())
      .map((r) => ({
        name: r.name.trim(),
        quantity: r.quantity.toString().trim() ? parseQuantity(r.quantity) : null,
        unit: r.unit.trim() || null,
        note: null,
        categoryId: r.categoryId,
      }))
    const added = await shoppingApi.addMany(items, 'Generated')
    rows.value = []
    emit('added', added)
    open.value = false
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <AppModal v-model="open" title="Shopping list from meals" size="xl" :dismissible="!reviewing">
    <div v-if="step === 1">
      <p class="text-body-secondary">Ingredients from the recipes in your meal plan are combined and scaled to the servings you planned.</p>
      <div class="row g-3" style="max-width: 520px">
        <div class="col-6">
          <label class="form-label" for="gen-from">From</label>
          <input id="gen-from" v-model="range.from" type="date" class="form-control form-control-lg" />
        </div>
        <div class="col-6">
          <label class="form-label" for="gen-to">To</label>
          <input id="gen-to" v-model="range.to" type="date" class="form-control form-control-lg" :min="range.from" />
        </div>
      </div>
    </div>

    <div v-else>
      <div class="d-flex flex-wrap align-items-center gap-2 mb-2">
        <span class="text-body-secondary me-auto">{{ formatDate(range.from) }} – {{ formatDate(range.to) }} · {{ selectedCount }} of {{ rows.length }} selected</span>
        <button type="button" class="btn btn-sm btn-outline-secondary" @click="setAll(true)">Select all</button>
        <button type="button" class="btn btn-sm btn-outline-secondary" @click="setAll(false)">Select none</button>
      </div>
      <div v-if="!rows.length" class="empty-state py-3">
        <i class="fa-solid fa-utensils" />No meals with dishes in this range. Add extra items below, or plan some meals first.
      </div>
      <div v-else class="table-responsive">
        <table class="table align-middle review-table">
          <thead>
            <tr>
              <th style="width: 44px" />
              <th style="width: 90px">Qty</th>
              <th style="width: 100px">Unit</th>
              <th>Item</th>
              <th class="d-none d-md-table-cell">Category</th>
              <th class="d-none d-lg-table-cell">For</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="(r, i) in rows" :key="i" :class="{ 'opacity-50': !r.include }">
              <td><input v-model="r.include" class="form-check-input fs-4 m-0" type="checkbox" :aria-label="`Include ${r.name}`" /></td>
              <td><input v-model="r.quantity" class="form-control form-control-sm" inputmode="decimal" /></td>
              <td><input v-model="r.unit" class="form-control form-control-sm" /></td>
              <td>
                <input v-model="r.name" class="form-control form-control-sm" />
                <span v-if="r.alreadyOnList" class="badge text-bg-warning mt-1">Already on the list</span>
              </td>
              <td class="d-none d-md-table-cell">
                <select v-model="r.categoryId" class="form-select form-select-sm">
                  <option :value="null">—</option>
                  <option v-for="c in categories" :key="c.id" :value="c.id">{{ c.name }}</option>
                </select>
              </td>
              <td class="d-none d-lg-table-cell small text-body-secondary">{{ r.sources.join(', ') }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <form class="input-group mt-2" style="max-width: 560px" @submit.prevent="addExtra">
        <input v-model="extra" class="form-control" placeholder="Add something else, e.g. 2 boxes cereal, paper towels" />
        <button type="submit" class="btn btn-outline-primary" :disabled="!extra.trim()"><i class="fa-solid fa-plus me-1" />Add</button>
      </form>
    </div>

    <div v-if="error" class="alert alert-danger mt-3 py-2 mb-0">{{ error }}</div>

    <template #footer>
      <template v-if="step === 1">
        <button type="button" class="btn btn-outline-secondary" @click="open = false">Cancel</button>
        <button type="button" class="btn btn-primary" :disabled="busy || !range.from || !range.to" @click="generate">
          <span v-if="busy" class="spinner-border spinner-border-sm me-1" />Review ingredients
        </button>
      </template>
      <template v-else>
        <button type="button" class="btn btn-outline-secondary me-auto" @click="step = 1">Back</button>
        <button type="button" class="btn btn-outline-secondary" @click="open = false">Cancel</button>
        <button type="button" class="btn btn-success" :disabled="busy || !selectedCount" @click="confirm">
          <span v-if="busy" class="spinner-border spinner-border-sm me-1" />Add {{ selectedCount }} to list
        </button>
      </template>
    </template>
  </AppModal>
</template>

<style scoped>
.review-table td {
  padding-top: 0.35rem;
  padding-bottom: 0.35rem;
}
</style>
