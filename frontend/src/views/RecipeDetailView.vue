<script setup>
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import AppModal from '@/components/common/AppModal.vue'
import MealEditorModal from '@/components/meals/MealEditorModal.vue'
import { recipesApi } from '@/api/recipes'
import { shoppingApi } from '@/api/shopping'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'
import { formatQuantity } from '@/utils/quantity'
import { toDateString } from '@/utils/format'

const props = defineProps({ id: { type: String, required: true } })
const session = useSession()
const route = useRoute()
const router = useRouter()

const recipe = ref(null)
const loading = ref(true)
const error = ref('')
const servings = ref(null)
const checkedIngredients = ref(new Set())
const checkedSteps = ref(new Set())
const largeText = ref(false)

async function load() {
  error.value = ''
  try {
    const r = await recipesApi.get(props.id)
    const first = !recipe.value || recipe.value.id !== r.id
    recipe.value = r
    if (first) {
      servings.value = Number(route.query.servings) || r.servings
      checkedIngredients.value = new Set()
      checkedSteps.value = new Set()
    }
  } catch (e) {
    error.value = e.status === 404 ? 'This recipe no longer exists.' : e.message
  } finally {
    loading.value = false
  }
}
onMounted(load)
watch(() => props.id, load)
useRealtime('recipes', load)

const factor = computed(() => (recipe.value && servings.value > 0 ? servings.value / recipe.value.servings : 1))
const canEdit = computed(() => session.isParent || !session.user)
const totalMinutes = computed(() => (recipe.value?.prepMinutes || 0) + (recipe.value?.cookMinutes || 0))

function stepServings(delta) {
  servings.value = Math.max(1, Math.round((Number(servings.value) || 1) + delta))
}

function toggle(set, key) {
  const next = new Set(set.value)
  if (next.has(key)) next.delete(key)
  else next.add(key)
  set.value = next
}

function scaledQuantity(i) {
  return i.quantity === null || i.quantity === undefined ? '' : formatQuantity(i.quantity * factor.value)
}

async function toggleFavorite() {
  const next = !recipe.value.isFavorite
  recipe.value.isFavorite = next
  try {
    await recipesApi.setFavorite(recipe.value.id, next)
  } catch (e) {
    recipe.value.isFavorite = !next
    if (!e.cancelled) error.value = e.message
  }
}

async function duplicate() {
  try {
    const copy = await recipesApi.duplicate(recipe.value.id)
    router.push({ name: 'recipe-edit', params: { id: copy.id } })
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  }
}

const confirmDelete = ref(false)
async function remove() {
  try {
    await recipesApi.remove(recipe.value.id)
    router.replace({ name: 'recipes' })
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  }
}

// ---- Add to meal plan ----------------------------------------------------------
const planOpen = ref(false)
const planDefaults = computed(() => ({
  date: toDateString(new Date()),
  mealType: 'Dinner',
  components: recipe.value ? [{ name: recipe.value.name, recipeId: recipe.value.id, recipeName: recipe.value.name, servings: servings.value }] : [],
}))
const planned = ref('')

// ---- Add ingredients to shopping list --------------------------------------------
const shopOpen = ref(false)
const shopSelection = ref(new Set())
const shopBusy = ref(false)
const shopDone = ref('')

function openShop() {
  shopSelection.value = new Set(recipe.value.ingredients.map((_, i) => i))
  shopDone.value = ''
  shopOpen.value = true
}

async function addToShopping() {
  shopBusy.value = true
  try {
    const items = recipe.value.ingredients
      .filter((_, i) => shopSelection.value.has(i))
      .map((i) => ({
        name: i.name,
        quantity: i.quantity === null || i.quantity === undefined ? null : Math.round(i.quantity * factor.value * 1000) / 1000,
        unit: i.unit,
        note: null,
        categoryId: null,
      }))
    const added = await shoppingApi.addMany(items, 'Generated')
    shopDone.value = `Added ${added.length} item${added.length === 1 ? '' : 's'} to the shopping list.`
    shopOpen.value = false
  } catch (e) {
    if (!e.cancelled) shopDone.value = e.message
  } finally {
    shopBusy.value = false
  }
}
</script>

<template>
  <div class="recipe-detail mx-auto" :class="{ 'large-text': largeText }">
    <div v-if="loading" class="text-center py-5"><span class="spinner-border" /></div>
    <div v-else-if="error && !recipe" class="empty-state">
      <i class="fa-solid fa-triangle-exclamation" />{{ error }}
      <div class="mt-2"><RouterLink :to="{ name: 'recipes' }">Back to recipes</RouterLink></div>
    </div>

    <template v-else-if="recipe">
      <div class="d-flex align-items-center gap-2 mb-3 flex-wrap">
        <RouterLink :to="{ name: 'recipes' }" class="btn btn-outline-secondary btn-touch"><i class="fa-solid fa-arrow-left" /></RouterLink>
        <div class="ms-auto d-flex flex-wrap gap-2">
          <button type="button" class="btn btn-outline-secondary btn-touch" :class="{ active: largeText }" title="Large text for cooking" @click="largeText = !largeText">
            <i class="fa-solid fa-text-height" />
          </button>
          <button type="button" class="btn btn-touch" :class="recipe.isFavorite ? 'btn-warning' : 'btn-outline-warning'" :title="recipe.isFavorite ? 'Favorite' : 'Add to favorites'" @click="toggleFavorite">
            <i :class="recipe.isFavorite ? 'fa-solid fa-star' : 'fa-regular fa-star'" />
          </button>
          <button v-if="canEdit" type="button" class="btn btn-outline-primary btn-touch" @click="planOpen = true"><i class="fa-solid fa-calendar-plus me-1" />Plan</button>
          <button type="button" class="btn btn-outline-success btn-touch" @click="openShop"><i class="fa-solid fa-cart-plus me-1" />Shop</button>
          <template v-if="canEdit">
            <RouterLink :to="{ name: 'recipe-edit', params: { id: recipe.id } }" class="btn btn-outline-primary btn-touch"><i class="fa-solid fa-pen me-1" />Edit</RouterLink>
            <button type="button" class="btn btn-outline-secondary btn-touch" title="Duplicate" @click="duplicate"><i class="fa-regular fa-copy" /></button>
            <button type="button" class="btn btn-outline-danger btn-touch" title="Delete" @click="confirmDelete = true"><i class="fa-solid fa-trash" /></button>
          </template>
        </div>
      </div>

      <div v-if="error" class="alert alert-danger">{{ error }}</div>
      <div v-if="planned" class="alert alert-success py-2">{{ planned }}</div>
      <div v-if="shopDone" class="alert alert-success py-2">{{ shopDone }} <RouterLink :to="{ name: 'shopping' }">Open list</RouterLink></div>

      <div class="row g-3 mb-3">
        <div v-if="recipe.photoUrl" class="col-md-5">
          <img :src="recipe.photoUrl" :alt="recipe.name" class="hero-photo" />
        </div>
        <div :class="recipe.photoUrl ? 'col-md-7' : 'col-12'">
          <h1 class="recipe-title">{{ recipe.name }}</h1>
          <p v-if="recipe.description" class="text-body-secondary">{{ recipe.description }}</p>
          <div class="d-flex flex-wrap gap-3 text-body-secondary mb-2">
            <span v-if="recipe.prepMinutes"><i class="fa-regular fa-clock me-1" />Prep {{ recipe.prepMinutes }} min</span>
            <span v-if="recipe.cookMinutes"><i class="fa-solid fa-fire-burner me-1" />Cook {{ recipe.cookMinutes }} min</span>
            <span v-if="totalMinutes && recipe.prepMinutes && recipe.cookMinutes"><i class="fa-regular fa-hourglass me-1" />{{ totalMinutes }} min total</span>
          </div>
          <div class="d-flex flex-wrap gap-1 mb-3">
            <RouterLink v-for="c in recipe.categories" :key="c" :to="{ name: 'recipes', query: { category: c } }" class="badge rounded-pill text-bg-light border text-decoration-none">{{ c }}</RouterLink>
          </div>
          <div class="d-flex align-items-center gap-2">
            <span class="fw-semibold">Servings</span>
            <div class="input-group servings">
              <button type="button" class="btn btn-outline-secondary btn-touch" aria-label="Fewer servings" @click="stepServings(-1)"><i class="fa-solid fa-minus" /></button>
              <input v-model.number="servings" type="number" min="1" class="form-control text-center fs-5" aria-label="Servings" />
              <button type="button" class="btn btn-outline-secondary btn-touch" aria-label="More servings" @click="stepServings(1)"><i class="fa-solid fa-plus" /></button>
            </div>
            <button v-if="servings !== recipe.servings" type="button" class="btn btn-link btn-sm" @click="servings = recipe.servings">Reset ({{ recipe.servings }})</button>
          </div>
        </div>
      </div>

      <div class="row g-3">
        <div class="col-lg-5">
          <section class="fo-card h-100">
            <h2 class="h5">Ingredients</h2>
            <p v-if="!recipe.ingredients.length" class="text-body-secondary mb-0">No ingredients listed.</p>
            <ul class="list-unstyled mb-0 check-list">
              <li v-for="(i, idx) in recipe.ingredients" :key="i.id || idx">
                <button type="button" class="check-row" :class="{ done: checkedIngredients.has(idx) }" @click="toggle(checkedIngredients, idx)">
                  <i :class="checkedIngredients.has(idx) ? 'fa-solid fa-circle-check text-success' : 'fa-regular fa-circle'" />
                  <span>
                    <strong v-if="i.quantity !== null && i.quantity !== undefined">{{ scaledQuantity(i) }}</strong>
                    <span v-if="i.unit"> {{ i.unit }}</span>
                    {{ i.name }}<span v-if="i.note" class="text-body-secondary">, {{ i.note }}</span>
                  </span>
                </button>
              </li>
            </ul>
          </section>
        </div>
        <div class="col-lg-7">
          <section class="fo-card h-100">
            <h2 class="h5">Instructions</h2>
            <p v-if="!recipe.instructions.length" class="text-body-secondary mb-0">No instructions yet.</p>
            <ol class="list-unstyled mb-0 check-list">
              <li v-for="(step, idx) in recipe.instructions" :key="idx">
                <button type="button" class="check-row step" :class="{ done: checkedSteps.has(idx) }" @click="toggle(checkedSteps, idx)">
                  <span class="step-num">{{ idx + 1 }}</span>
                  <span class="step-text">{{ step }}</span>
                </button>
              </li>
            </ol>
          </section>
        </div>
      </div>

      <section v-if="recipe.notes || recipe.sourceUrl" class="fo-card mt-3">
        <h2 class="h6">Notes</h2>
        <p v-if="recipe.notes" class="mb-2 notes">{{ recipe.notes }}</p>
        <a v-if="recipe.sourceUrl" :href="recipe.sourceUrl" target="_blank" rel="noopener noreferrer"><i class="fa-solid fa-link me-1" />Original recipe</a>
      </section>
    </template>

    <MealEditorModal v-model="planOpen" :defaults="planDefaults" @saved="(m) => (planned = `Planned for ${m.mealType.toLowerCase()} on ${new Date(m.date + 'T00:00').toLocaleDateString()}.`)" />

    <AppModal v-model="shopOpen" title="Add to shopping list">
      <p class="small text-body-secondary">Quantities are for {{ servings }} servings. Untick anything you already have.</p>
      <div v-for="(i, idx) in recipe?.ingredients || []" :key="idx" class="form-check py-1">
        <input
          :id="`shop-${idx}`"
          class="form-check-input"
          type="checkbox"
          :checked="shopSelection.has(idx)"
          @change="toggle(shopSelection, idx)"
        />
        <label class="form-check-label" :for="`shop-${idx}`">
          <strong>{{ scaledQuantity(i) }}</strong> {{ i.unit }} {{ i.name }}
        </label>
      </div>
      <template #footer>
        <button type="button" class="btn btn-outline-secondary" @click="shopOpen = false">Cancel</button>
        <button type="button" class="btn btn-success" :disabled="shopBusy || !shopSelection.size" @click="addToShopping">
          Add {{ shopSelection.size }} item{{ shopSelection.size === 1 ? '' : 's' }}
        </button>
      </template>
    </AppModal>

    <AppModal v-model="confirmDelete" title="Delete recipe?" size="sm">
      <p class="mb-0">Delete <strong>{{ recipe?.name }}</strong>? Meals that use it keep the dish name but lose the recipe link.</p>
      <template #footer>
        <button type="button" class="btn btn-outline-secondary" @click="confirmDelete = false">Cancel</button>
        <button type="button" class="btn btn-danger" @click="remove">Delete</button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.recipe-detail {
  max-width: 1300px;
}
.recipe-title {
  font-size: 2rem;
  font-weight: 700;
}
.hero-photo {
  width: 100%;
  max-height: 360px;
  object-fit: cover;
  border-radius: var(--fo-sketch-radius-alt);
}
.servings {
  width: 180px;
}
.check-row {
  display: flex;
  gap: 0.75rem;
  align-items: flex-start;
  width: 100%;
  text-align: left;
  background: none;
  border: none;
  padding: 0.55rem 0.25rem;
  border-bottom: 1px solid var(--bs-border-color-translucent);
  color: inherit;
  font-size: 1.05rem;
}
.check-row i {
  margin-top: 0.2rem;
  font-size: 1.2rem;
}
.check-row.done {
  opacity: 0.5;
}
.check-row.done .step-text,
.check-row.done span {
  text-decoration: line-through;
}
.step-num {
  flex-shrink: 0;
  width: 2rem;
  height: 2rem;
  border-radius: 50%;
  background: var(--bs-primary);
  color: #fff;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  font-weight: 600;
  text-decoration: none !important;
}
.notes {
  white-space: pre-line;
}
.large-text .check-row {
  font-size: 1.45rem;
  padding: 0.8rem 0.25rem;
}
.large-text .recipe-title {
  font-size: 2.5rem;
}
</style>
