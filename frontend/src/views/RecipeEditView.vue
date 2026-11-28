<script setup>
import { computed, onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import AppModal from '@/components/common/AppModal.vue'
import { recipesApi } from '@/api/recipes'
import { useDirtyGuard } from '@/composables/useUiGuards'
import { COMMON_UNITS, parseIngredientLine, parseQuantity, formatQuantity } from '@/utils/quantity'

// Create (no id) or edit a recipe.
const props = defineProps({ id: { type: String, default: null } })
const router = useRouter()

const form = reactive({
  name: '',
  description: '',
  servings: 4,
  prepMinutes: null,
  cookMinutes: null,
  ingredients: [],
  instructions: [],
  notes: '',
  categories: [],
  sourceUrl: '',
})
const initial = ref('')
const loading = ref(!!props.id)
const busy = ref(false)
const error = ref('')
const photoUrl = ref(null)
const pendingPhoto = ref(null)
const pendingPhotoPreview = ref(null)
const allCategories = ref([])
const newCategory = ref('')
const saved = ref(false)

function blankIngredient() {
  return { quantityText: '', unit: '', name: '', note: '' }
}

onMounted(async () => {
  try {
    allCategories.value = await recipesApi.categories()
    if (props.id) {
      const r = await recipesApi.get(props.id)
      Object.assign(form, {
        name: r.name,
        description: r.description || '',
        servings: r.servings,
        prepMinutes: r.prepMinutes,
        cookMinutes: r.cookMinutes,
        ingredients: r.ingredients.map((i) => ({ quantityText: formatQuantity(i.quantity), unit: i.unit || '', name: i.name, note: i.note || '' })),
        instructions: [...r.instructions],
        notes: r.notes || '',
        categories: [...r.categories],
        sourceUrl: r.sourceUrl || '',
      })
      photoUrl.value = r.photoUrl
    }
  } catch (e) {
    error.value = e.message
  } finally {
    if (!form.ingredients.length) form.ingredients.push(blankIngredient())
    if (!form.instructions.length) form.instructions.push('')
    initial.value = JSON.stringify(form)
    loading.value = false
  }
})

const dirty = computed(() => !saved.value && !loading.value && (JSON.stringify(form) !== initial.value || !!pendingPhoto.value))
useDirtyGuard(dirty)

// ---- Ingredients ------------------------------------------------------------
function move(list, i, delta) {
  const j = i + delta
  if (j < 0 || j >= list.length) return
  const [x] = list.splice(i, 1)
  list.splice(j, 0, x)
}

const pasteOpen = ref(false)
const pasteText = ref('')
const pastePreview = computed(() => pasteText.value.split(/\r?\n/).map(parseIngredientLine).filter(Boolean))

function applyPaste() {
  // Replace a lone empty row instead of keeping it above the pasted ones.
  form.ingredients = form.ingredients.filter((i) => i.name.trim() || i.quantityText.trim())
  for (const p of pastePreview.value) {
    form.ingredients.push({ quantityText: formatQuantity(p.quantity), unit: p.unit || '', name: p.name, note: p.note || '' })
  }
  if (!form.ingredients.length) form.ingredients.push(blankIngredient())
  pasteText.value = ''
  pasteOpen.value = false
}

// ---- Steps --------------------------------------------------------------------
const stepsPasteOpen = ref(false)
const stepsPasteText = ref('')
function applyStepsPaste() {
  const steps = stepsPasteText.value
    .split(/\r?\n+/)
    .map((s) => s.replace(/^\s*(\d+[.)]|step \d+:?|[-•*])\s*/i, '').trim())
    .filter(Boolean)
  form.instructions = [...form.instructions.filter((s) => s.trim()), ...steps]
  if (!form.instructions.length) form.instructions.push('')
  stepsPasteText.value = ''
  stepsPasteOpen.value = false
}

// ---- Categories ----------------------------------------------------------------
function addCategory() {
  const c = newCategory.value.trim()
  if (c && !form.categories.some((x) => x.toLowerCase() === c.toLowerCase())) form.categories.push(c)
  newCategory.value = ''
}

// ---- Photo ------------------------------------------------------------------------
function onPhoto(e) {
  const file = e.target.files?.[0]
  e.target.value = ''
  if (!file) return
  if (file.size > 15 * 1024 * 1024) {
    error.value = 'Photos can be at most 15 MB.'
    return
  }
  pendingPhoto.value = file
  if (pendingPhotoPreview.value) URL.revokeObjectURL(pendingPhotoPreview.value)
  // HEIC can't be previewed in most browsers; the server converts it.
  pendingPhotoPreview.value = /heic|heif/i.test(file.type || file.name) ? null : URL.createObjectURL(file)
}

const removePhoto = ref(false)

// ---- Save ---------------------------------------------------------------------------
function payload() {
  const ingredients = []
  for (const i of form.ingredients) {
    if (!i.name.trim()) continue
    const quantity = i.quantityText.trim() ? parseQuantity(i.quantityText) : null
    if (i.quantityText.trim() && quantity === null) throw new Error(`"${i.quantityText}" isn't a quantity (try 1, 1/2 or 1.5).`)
    ingredients.push({ quantity, unit: i.unit.trim() || null, name: i.name.trim(), note: i.note.trim() || null })
  }
  return {
    name: form.name.trim(),
    description: form.description.trim() || null,
    servings: Number(form.servings),
    prepMinutes: form.prepMinutes === '' || form.prepMinutes === null ? null : Number(form.prepMinutes),
    cookMinutes: form.cookMinutes === '' || form.cookMinutes === null ? null : Number(form.cookMinutes),
    ingredients,
    instructions: form.instructions.map((s) => s.trim()).filter(Boolean),
    notes: form.notes.trim() || null,
    categories: form.categories,
    sourceUrl: form.sourceUrl.trim() || null,
  }
}

async function save() {
  if (newCategory.value.trim()) addCategory()
  error.value = ''
  let body
  try {
    body = payload()
  } catch (e) {
    error.value = e.message
    return
  }
  busy.value = true
  try {
    const recipe = props.id ? await recipesApi.update(props.id, body) : await recipesApi.create(body)
    if (removePhoto.value && photoUrl.value && !pendingPhoto.value) await recipesApi.deletePhoto(recipe.id)
    if (pendingPhoto.value) await recipesApi.uploadPhoto(recipe.id, pendingPhoto.value)
    saved.value = true
    router.replace({ name: 'recipe', params: { id: recipe.id } })
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busy.value = false
  }
}

function cancel() {
  router.back()
}
</script>

<template>
  <div class="recipe-edit mx-auto">
    <div v-if="loading" class="text-center py-5"><span class="spinner-border" /></div>
    <form v-else @submit.prevent="save">
      <div class="d-flex align-items-center gap-2 mb-3">
        <h1 class="h4 mb-0 me-auto">{{ id ? 'Edit recipe' : 'New recipe' }}</h1>
        <button type="button" class="btn btn-outline-secondary" @click="cancel">Cancel</button>
        <button type="submit" class="btn btn-primary" :disabled="busy"><span v-if="busy" class="spinner-border spinner-border-sm me-1" />Save</button>
      </div>
      <div v-if="error" class="alert alert-danger">{{ error }}</div>

      <section class="fo-card mb-3">
        <div class="row g-3">
          <div class="col-md-8">
            <label class="form-label" for="r-name">Name</label>
            <input id="r-name" v-model="form.name" class="form-control form-control-lg" maxlength="200" required />
            <label class="form-label mt-3" for="r-desc">Description</label>
            <textarea id="r-desc" v-model="form.description" class="form-control" rows="2" />
            <div class="row g-2 mt-1">
              <div class="col-4">
                <label class="form-label" for="r-serv">Servings</label>
                <input id="r-serv" v-model.number="form.servings" type="number" min="1" step="any" class="form-control" required />
              </div>
              <div class="col-4">
                <label class="form-label" for="r-prep">Prep (min)</label>
                <input id="r-prep" v-model.number="form.prepMinutes" type="number" min="0" class="form-control" />
              </div>
              <div class="col-4">
                <label class="form-label" for="r-cook">Cook (min)</label>
                <input id="r-cook" v-model.number="form.cookMinutes" type="number" min="0" class="form-control" />
              </div>
            </div>
          </div>
          <div class="col-md-4">
            <label class="form-label">Photo</label>
            <div class="photo-box mb-2">
              <img v-if="pendingPhotoPreview" :src="pendingPhotoPreview" alt="" />
              <div v-else-if="pendingPhoto" class="photo-empty"><i class="fa-solid fa-image me-1" />{{ pendingPhoto.name }}</div>
              <img v-else-if="photoUrl && !removePhoto" :src="photoUrl" alt="" />
              <div v-else class="photo-empty"><i class="fa-solid fa-camera" /></div>
            </div>
            <div class="d-flex gap-2">
              <label class="btn btn-outline-primary btn-sm mb-0">
                <i class="fa-solid fa-upload me-1" />Choose photo
                <input type="file" accept="image/*,.heic,.heif" class="d-none" @change="onPhoto" />
              </label>
              <button v-if="(photoUrl && !removePhoto) || pendingPhoto" type="button" class="btn btn-outline-danger btn-sm" @click="(removePhoto = true), (pendingPhoto = null), (pendingPhotoPreview = null)">
                Remove
              </button>
            </div>
          </div>
        </div>
      </section>

      <section class="fo-card mb-3">
        <div class="d-flex align-items-center mb-2">
          <h2 class="h5 mb-0 me-auto">Ingredients</h2>
          <button type="button" class="btn btn-sm btn-outline-secondary" @click="pasteOpen = true"><i class="fa-regular fa-paste me-1" />Paste a list</button>
        </div>
        <datalist id="unit-options">
          <option v-for="u in COMMON_UNITS" :key="u" :value="u" />
        </datalist>
        <div class="d-none d-md-flex gap-2 small text-body-secondary px-1 mb-1 ingredient-head">
          <span class="q">Qty</span><span class="u">Unit</span><span class="n">Ingredient</span><span class="nt">Note</span>
        </div>
        <div v-for="(ing, i) in form.ingredients" :key="i" class="ingredient-row">
          <input v-model="ing.quantityText" class="form-control q" placeholder="1 ½" inputmode="decimal" aria-label="Quantity" />
          <input v-model="ing.unit" class="form-control u" list="unit-options" placeholder="cup" aria-label="Unit" />
          <input v-model="ing.name" class="form-control n" placeholder="flour" aria-label="Ingredient" />
          <input v-model="ing.note" class="form-control nt" placeholder="sifted" aria-label="Note" />
          <div class="btn-group btn-group-sm actions">
            <button type="button" class="btn btn-outline-secondary" :disabled="i === 0" aria-label="Move up" @click="move(form.ingredients, i, -1)"><i class="fa-solid fa-arrow-up" /></button>
            <button type="button" class="btn btn-outline-secondary" :disabled="i === form.ingredients.length - 1" aria-label="Move down" @click="move(form.ingredients, i, 1)"><i class="fa-solid fa-arrow-down" /></button>
            <button type="button" class="btn btn-outline-danger" aria-label="Remove" @click="form.ingredients.splice(i, 1)"><i class="fa-solid fa-xmark" /></button>
          </div>
        </div>
        <button type="button" class="btn btn-outline-primary btn-sm mt-2" @click="form.ingredients.push(blankIngredient())"><i class="fa-solid fa-plus me-1" />Add ingredient</button>
      </section>

      <section class="fo-card mb-3">
        <div class="d-flex align-items-center mb-2">
          <h2 class="h5 mb-0 me-auto">Instructions</h2>
          <button type="button" class="btn btn-sm btn-outline-secondary" @click="stepsPasteOpen = true"><i class="fa-regular fa-paste me-1" />Paste steps</button>
        </div>
        <div v-for="(step, i) in form.instructions" :key="i" class="d-flex gap-2 align-items-start mb-2">
          <span class="step-num">{{ i + 1 }}</span>
          <textarea v-model="form.instructions[i]" class="form-control" rows="2" :aria-label="`Step ${i + 1}`" />
          <div class="btn-group-vertical btn-group-sm">
            <button type="button" class="btn btn-outline-secondary" :disabled="i === 0" aria-label="Move up" @click="move(form.instructions, i, -1)"><i class="fa-solid fa-arrow-up" /></button>
            <button type="button" class="btn btn-outline-secondary" :disabled="i === form.instructions.length - 1" aria-label="Move down" @click="move(form.instructions, i, 1)"><i class="fa-solid fa-arrow-down" /></button>
            <button type="button" class="btn btn-outline-danger" aria-label="Remove" @click="form.instructions.splice(i, 1)"><i class="fa-solid fa-xmark" /></button>
          </div>
        </div>
        <button type="button" class="btn btn-outline-primary btn-sm" @click="form.instructions.push('')"><i class="fa-solid fa-plus me-1" />Add step</button>
      </section>

      <section class="fo-card mb-3">
        <h2 class="h5">Details</h2>
        <label class="form-label">Categories</label>
        <div class="d-flex flex-wrap gap-2 mb-2">
          <span v-for="(c, i) in form.categories" :key="c" class="badge rounded-pill text-bg-primary fs-6 fw-normal">
            {{ c }}
            <button type="button" class="btn-close btn-close-white ms-1 small-close" :aria-label="`Remove ${c}`" @click="form.categories.splice(i, 1)" />
          </span>
        </div>
        <datalist id="category-options">
          <option v-for="c in allCategories" :key="c" :value="c" />
        </datalist>
        <div class="input-group mb-3" style="max-width: 420px">
          <input v-model="newCategory" class="form-control" list="category-options" placeholder="e.g. Dinner, Vegetarian, Quick" @keydown.enter.prevent="addCategory" />
          <button type="button" class="btn btn-outline-primary" @click="addCategory">Add</button>
        </div>
        <label class="form-label" for="r-notes">Notes</label>
        <textarea id="r-notes" v-model="form.notes" class="form-control mb-3" rows="3" />
        <label class="form-label" for="r-src">Source link</label>
        <input id="r-src" v-model="form.sourceUrl" type="url" class="form-control" placeholder="https://" />
      </section>

      <div class="d-flex justify-content-end gap-2 mb-4">
        <button type="button" class="btn btn-outline-secondary btn-lg" @click="cancel">Cancel</button>
        <button type="submit" class="btn btn-primary btn-lg" :disabled="busy">Save recipe</button>
      </div>
    </form>

    <AppModal v-model="pasteOpen" title="Paste ingredients" size="lg">
      <p class="small text-body-secondary">One ingredient per line, e.g. <code>2 1/2 cups flour, sifted</code>.</p>
      <textarea v-model="pasteText" class="form-control font-monospace" rows="8" placeholder="2 cups flour&#10;1 tsp salt&#10;3 eggs" />
      <div v-if="pastePreview.length" class="mt-3">
        <div class="small fw-semibold mb-1">Preview</div>
        <table class="table table-sm mb-0">
          <tbody>
            <tr v-for="(p, i) in pastePreview" :key="i">
              <td class="text-nowrap">{{ formatQuantity(p.quantity) }}</td>
              <td>{{ p.unit }}</td>
              <td>{{ p.name }}</td>
              <td class="text-body-secondary">{{ p.note }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <template #footer>
        <button type="button" class="btn btn-outline-secondary" @click="pasteOpen = false">Cancel</button>
        <button type="button" class="btn btn-primary" :disabled="!pastePreview.length" @click="applyPaste">Add {{ pastePreview.length }} ingredients</button>
      </template>
    </AppModal>

    <AppModal v-model="stepsPasteOpen" title="Paste steps" size="lg">
      <p class="small text-body-secondary">One step per line (numbers like "1." are removed).</p>
      <textarea v-model="stepsPasteText" class="form-control" rows="8" />
      <template #footer>
        <button type="button" class="btn btn-outline-secondary" @click="stepsPasteOpen = false">Cancel</button>
        <button type="button" class="btn btn-primary" :disabled="!stepsPasteText.trim()" @click="applyStepsPaste">Add steps</button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.recipe-edit {
  max-width: 1100px;
}
.photo-box {
  aspect-ratio: 4 / 3;
  border-radius: var(--fo-sketch-radius);
  overflow: hidden;
  background: var(--bs-tertiary-bg);
}
.photo-box img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}
.photo-empty {
  height: 100%;
  display: flex;
  align-items: center;
  justify-content: center;
  color: var(--bs-secondary-color);
  font-size: 1.5rem;
}
.ingredient-row {
  display: grid;
  grid-template-columns: 5rem 6rem 1fr;
  gap: 0.4rem;
  margin-bottom: 0.6rem;
  padding-bottom: 0.6rem;
  border-bottom: 1px solid var(--bs-border-color-translucent);
}
.ingredient-row .nt {
  grid-column: 1 / 3;
}
.ingredient-row .actions {
  justify-self: end;
}
@media (min-width: 768px) {
  .ingredient-row {
    grid-template-columns: 6rem 7rem 1fr 1fr auto;
    border-bottom: none;
    padding-bottom: 0;
    margin-bottom: 0.4rem;
  }
  .ingredient-row .nt {
    grid-column: auto;
  }
  .ingredient-head {
    display: grid !important;
    grid-template-columns: 6rem 7rem 1fr 1fr 6.5rem;
  }
}
.step-num {
  flex-shrink: 0;
  width: 2rem;
  height: 2rem;
  margin-top: 0.3rem;
  border-radius: 50%;
  background: var(--bs-primary);
  color: #fff;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  font-weight: 600;
}
.small-close {
  font-size: 0.6rem;
}
</style>
