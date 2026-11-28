<script setup>
import { computed, reactive, ref, watch } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import { shoppingApi } from '@/api/shopping'
import { COMMON_UNITS, formatQuantity, parseQuantity } from '@/utils/quantity'
import { formatDateTime } from '@/utils/format'
import { useSession } from '@/stores/session'

const props = defineProps({
  modelValue: { type: Boolean, default: false },
  item: { type: Object, default: null },
  categories: { type: Array, default: () => [] },
})
const emit = defineEmits(['update:modelValue', 'saved', 'deleted'])

const session = useSession()
const open = computed({ get: () => props.modelValue, set: (v) => emit('update:modelValue', v) })
const form = reactive({ name: '', quantity: '', unit: '', note: '', categoryId: null })
const error = ref('')
const busy = ref(false)

watch(
  () => props.modelValue,
  (v) => {
    if (!v || !props.item) return
    Object.assign(form, {
      name: props.item.name,
      quantity: formatQuantity(props.item.quantity),
      unit: props.item.unit || '',
      note: props.item.note || '',
      categoryId: props.item.categoryId,
    })
    error.value = ''
  },
)

async function save() {
  const quantity = form.quantity.toString().trim() ? parseQuantity(form.quantity) : null
  if (form.quantity.toString().trim() && quantity === null) {
    error.value = "That quantity isn't a number."
    return
  }
  busy.value = true
  try {
    const saved = await shoppingApi.update(props.item.id, {
      name: form.name,
      quantity,
      unit: form.unit || null,
      note: form.note || null,
      categoryId: form.categoryId,
    })
    emit('saved', saved)
    open.value = false
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busy.value = false
  }
}

async function remove() {
  busy.value = true
  try {
    await shoppingApi.remove(props.item.id)
    emit('deleted', props.item)
    open.value = false
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <AppModal v-model="open" title="Edit item">
    <form v-if="item" id="item-form" @submit.prevent="save">
      <div class="mb-3">
        <label class="form-label" for="it-name">Item</label>
        <input id="it-name" v-model="form.name" class="form-control form-control-lg" maxlength="200" required />
      </div>
      <div class="row g-2 mb-3">
        <div class="col-5">
          <label class="form-label" for="it-qty">Quantity</label>
          <input id="it-qty" v-model="form.quantity" class="form-control" inputmode="decimal" />
        </div>
        <div class="col-7">
          <label class="form-label" for="it-unit">Unit</label>
          <input id="it-unit" v-model="form.unit" class="form-control" list="item-units" />
          <datalist id="item-units"><option v-for="u in COMMON_UNITS" :key="u" :value="u" /></datalist>
        </div>
      </div>
      <div class="mb-3">
        <label class="form-label" for="it-cat">Category</label>
        <select id="it-cat" v-model="form.categoryId" class="form-select">
          <option :value="null">Uncategorized</option>
          <option v-for="c in categories" :key="c.id" :value="c.id">{{ c.name }}</option>
        </select>
      </div>
      <div class="mb-2">
        <label class="form-label" for="it-note">Note</label>
        <input id="it-note" v-model="form.note" class="form-control" maxlength="500" placeholder="brand, size, store…" />
      </div>
      <p class="small text-body-secondary mb-0">
        Added {{ formatDateTime(item.addedAtUtc) }}<span v-if="session.memberById(item.addedByUserId)"> by {{ session.memberById(item.addedByUserId).name }}</span>
      </p>
      <div v-if="error" class="alert alert-danger mt-3 py-2 mb-0">{{ error }}</div>
    </form>
    <template #footer>
      <button type="button" class="btn btn-outline-danger me-auto" :disabled="busy" @click="remove"><i class="fa-solid fa-trash me-1" />Remove</button>
      <button type="button" class="btn btn-outline-secondary" @click="open = false">Cancel</button>
      <button type="submit" form="item-form" class="btn btn-primary" :disabled="busy">Save</button>
    </template>
  </AppModal>
</template>
