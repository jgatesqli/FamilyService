<script setup>
import { computed, reactive, ref, watch } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import RecipePicker from '@/components/recipes/RecipePicker.vue'
import { mealsApi, MEAL_TYPES, MEAL_TYPE_ICONS } from '@/api/meals'
import { useSession } from '@/stores/session'
import { useDirtyGuard } from '@/composables/useUiGuards'
import { formatDate, formatTime } from '@/utils/format'

// Create / edit / view a meal. Pass `meal` to edit an existing one, or `defaults` ({ date, mealType, components })
// to start a new one. Non-parents get a read-only view.
const props = defineProps({
  modelValue: { type: Boolean, default: false },
  meal: { type: Object, default: null },
  defaults: { type: Object, default: () => ({}) },
})
const emit = defineEmits(['update:modelValue', 'saved', 'deleted'])

const session = useSession()
const open = computed({ get: () => props.modelValue, set: (v) => emit('update:modelValue', v) })

const form = reactive({ date: '', mealType: 'Dinner', title: '', time: '', notes: '', components: [] })
const initial = ref('')
const newComponent = ref('')
const showPicker = ref(false)
const error = ref('')
const busy = ref(false)
const copyDate = ref('')
const editing = ref(true)
const confirmDelete = ref(false)
const copyDone = ref('')

// Read-only for children; a family display with nobody logged in may edit (saving asks who you are).
const canEdit = computed(() => session.isParent || !session.user)

function reset() {
  const src = props.meal
  Object.assign(form, {
    date: src?.date || props.defaults.date || '',
    mealType: src?.mealType || props.defaults.mealType || 'Dinner',
    title: src?.title || '',
    time: src?.time ? src.time.slice(0, 5) : '',
    notes: src?.notes || '',
    components: (src?.components || props.defaults.components || []).map((c) => ({
      name: c.name,
      recipeId: c.recipeId || null,
      recipeName: c.recipeName || (c.recipeId ? c.name : null),
      servings: c.servings ?? null,
    })),
  })
  initial.value = JSON.stringify(form)
  newComponent.value = ''
  showPicker.value = false
  error.value = ''
  copyDate.value = ''
  copyDone.value = ''
  confirmDelete.value = false
  editing.value = !src || canEdit.value
}

watch(
  () => props.modelValue,
  (v) => v && reset(),
  { immediate: true },
)

const dirty = computed(() => open.value && JSON.stringify(form) !== initial.value)
useDirtyGuard(dirty)

function addText() {
  const name = newComponent.value.trim()
  if (!name) return
  form.components.push({ name, recipeId: null, recipeName: null, servings: null })
  newComponent.value = ''
}

function addRecipe(r) {
  form.components.push({ name: r.name, recipeId: r.id, recipeName: r.name, servings: r.servings })
  showPicker.value = false
}

function move(i, delta) {
  const j = i + delta
  if (j < 0 || j >= form.components.length) return
  const [c] = form.components.splice(i, 1)
  form.components.splice(j, 0, c)
}

function payload() {
  return {
    date: form.date,
    mealType: form.mealType,
    title: form.title.trim() || null,
    time: form.time ? `${form.time}:00` : null,
    notes: form.notes.trim() || null,
    components: form.components.map((c) => ({ name: c.name, recipeId: c.recipeId, servings: c.recipeId ? Number(c.servings) || null : null })),
  }
}

async function save() {
  if (newComponent.value.trim()) addText()
  if (!form.date) {
    error.value = 'Pick a date.'
    return
  }
  busy.value = true
  error.value = ''
  try {
    const saved = props.meal ? await mealsApi.update(props.meal.id, payload()) : await mealsApi.create(payload())
    initial.value = JSON.stringify(form)
    emit('saved', saved)
    open.value = false
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busy.value = false
  }
}

async function remove() {
  if (!props.meal || !confirmDelete.value) {
    confirmDelete.value = true
    return
  }
  busy.value = true
  try {
    await mealsApi.remove(props.meal.id)
    initial.value = JSON.stringify(form)
    emit('deleted', props.meal)
    open.value = false
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busy.value = false
    confirmDelete.value = false
  }
}
async function copy() {
  if (!copyDate.value) return
  busy.value = true
  error.value = ''
  try {
    const copied = await mealsApi.copy(props.meal.id, copyDate.value)
    emit('saved', copied)
    copyDate.value = ''
    copyDone.value = `Copied to ${formatDate(copied.date)}.`
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busy.value = false
  }
}
const title = computed(() => {
  if (!props.meal) return 'Plan a meal'
  return editing.value ? 'Edit meal' : props.meal.displayName
})
</script>

<template>
  <AppModal v-model="open" :title="title" size="lg" :dismissible="!dirty">
    <!-- Read-only view -->
    <div v-if="!editing && meal">
      <p class="text-body-secondary mb-2">
        <i class="fa-solid me-1" :class="MEAL_TYPE_ICONS[meal.mealType]" />{{ meal.mealType }} · {{ formatDate(meal.date, { weekday: 'long', month: 'long', day: 'numeric' }) }}
        <span v-if="meal.time"> · {{ formatTime(meal.time) }}</span>
      </p>
      <ul class="list-group mb-3">
        <li v-for="c in meal.components" :key="c.id" class="list-group-item d-flex justify-content-between align-items-center">
          <span>{{ c.name }}</span>
          <RouterLink v-if="c.recipeId" :to="{ name: 'recipe', params: { id: c.recipeId }, query: c.servings ? { servings: c.servings } : {} }" class="btn btn-sm btn-outline-primary" @click="open = false">
            <i class="fa-solid fa-book-open me-1" />Recipe
          </RouterLink>
        </li>
      </ul>
      <p v-if="meal.notes" class="mb-0"><i class="fa-regular fa-note-sticky me-1" />{{ meal.notes }}</p>
    </div>

    <!-- Editor -->
    <form v-else id="meal-form" @submit.prevent="save">
      <div class="row g-3">
        <div class="col-sm-6">
          <label class="form-label" for="meal-date">Date</label>
          <input id="meal-date" v-model="form.date" type="date" class="form-control" required />
        </div>
        <div class="col-sm-6">
          <label class="form-label">Meal</label>
          <div class="btn-group w-100 flex-wrap">
            <template v-for="t in MEAL_TYPES" :key="t">
              <input :id="`mt-${t}`" v-model="form.mealType" type="radio" class="btn-check" :value="t" />
              <label class="btn btn-outline-primary" :for="`mt-${t}`"><i class="fa-solid me-1 d-none d-md-inline" :class="MEAL_TYPE_ICONS[t]" />{{ t }}</label>
            </template>
          </div>
        </div>
        <div class="col-sm-8">
          <label class="form-label" for="meal-title">Name <span class="text-body-secondary small">(optional)</span></label>
          <input id="meal-title" v-model="form.title" class="form-control" maxlength="200" placeholder="e.g. Taco Tuesday" />
        </div>
        <div class="col-sm-4">
          <label class="form-label" for="meal-time">Time <span class="text-body-secondary small">(optional)</span></label>
          <input id="meal-time" v-model="form.time" type="time" class="form-control" />
        </div>

        <div class="col-12">
          <label class="form-label">Dishes</label>
          <ul v-if="form.components.length" class="list-group mb-2">
            <li v-for="(c, i) in form.components" :key="i" class="list-group-item d-flex align-items-center gap-2 flex-wrap">
              <div class="btn-group-vertical btn-group-sm">
                <button type="button" class="btn btn-link p-0 text-body-secondary" :disabled="i === 0" aria-label="Move up" @click="move(i, -1)"><i class="fa-solid fa-chevron-up" /></button>
                <button type="button" class="btn btn-link p-0 text-body-secondary" :disabled="i === form.components.length - 1" aria-label="Move down" @click="move(i, 1)"><i class="fa-solid fa-chevron-down" /></button>
              </div>
              <i v-if="c.recipeId" class="fa-solid fa-book-open text-primary" title="Recipe" />
              <input v-model="c.name" class="form-control form-control-sm flex-grow-1" style="min-width: 140px; max-width: 360px" maxlength="200" />
              <div v-if="c.recipeId" class="input-group input-group-sm" style="width: 150px">
                <input v-model.number="c.servings" type="number" min="1" step="1" class="form-control" aria-label="Servings" />
                <span class="input-group-text">servings</span>
              </div>
              <button type="button" class="btn btn-sm btn-outline-danger ms-auto" aria-label="Remove" @click="form.components.splice(i, 1)"><i class="fa-solid fa-xmark" /></button>
            </li>
          </ul>
          <div class="input-group">
            <input v-model="newComponent" class="form-control" placeholder="Add a dish, e.g. rice" maxlength="200" @keydown.enter.prevent="addText" />
            <button type="button" class="btn btn-outline-secondary" :disabled="!newComponent.trim()" @click="addText"><i class="fa-solid fa-plus" /></button>
            <button type="button" class="btn btn-outline-primary" @click="showPicker = !showPicker"><i class="fa-solid fa-book-open me-1" />Recipe</button>
          </div>
          <div v-if="showPicker" class="border rounded-3 p-2 mt-2">
            <RecipePicker @pick="addRecipe" />
          </div>
        </div>

        <div class="col-12">
          <label class="form-label" for="meal-notes">Notes</label>
          <textarea id="meal-notes" v-model="form.notes" class="form-control" rows="2" maxlength="1000" />
        </div>
      </div>

      <div v-if="meal" class="border-top mt-3 pt-3 d-flex flex-wrap align-items-center gap-2">
        <span class="small text-body-secondary">Copy to</span>
        <input v-model="copyDate" type="date" class="form-control form-control-sm" style="max-width: 170px" />
        <button type="button" class="btn btn-sm btn-outline-secondary" :disabled="!copyDate || busy" @click="copy"><i class="fa-regular fa-copy me-1" />Copy</button>
        <span v-if="copyDone" class="small text-success">{{ copyDone }}</span>
      </div>
      <div v-if="error" class="alert alert-danger mt-3 py-2 mb-0">{{ error }}</div>
    </form>

    <template #footer>
      <template v-if="!editing">
        <button v-if="canEdit" type="button" class="btn btn-outline-primary" @click="editing = true"><i class="fa-solid fa-pen me-1" />Edit</button>
        <button type="button" class="btn btn-secondary" @click="open = false">Close</button>
      </template>
      <template v-else>
        <button v-if="meal" type="button" class="btn me-auto" :class="confirmDelete ? 'btn-danger' : 'btn-outline-danger'" :disabled="busy" @click="remove">
          <i class="fa-solid fa-trash me-1" />{{ confirmDelete ? 'Really delete?' : 'Delete' }}
        </button>
        <button type="button" class="btn btn-outline-secondary" @click="open = false">Cancel</button>
        <button type="submit" form="meal-form" class="btn btn-primary" :disabled="busy">
          <span v-if="busy" class="spinner-border spinner-border-sm me-1" />Save
        </button>
      </template>
    </template>
  </AppModal>
</template>
