<script setup>
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import RecipeCard from '@/components/recipes/RecipeCard.vue'
import { recipesApi } from '@/api/recipes'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'

const session = useSession()
const route = useRoute()
const router = useRouter()

// Filters live in the URL so the back button and refresh keep them.
const search = ref(route.query.q || '')
const category = ref(route.query.category || '')
const favorites = ref(route.query.favorites === '1')

const recipes = ref([])
const categories = ref([])
const loading = ref(true)
const error = ref('')

async function load() {
  error.value = ''
  try {
    const [list, cats] = await Promise.all([
      recipesApi.list({ search: search.value || undefined, category: category.value || undefined, favorites: favorites.value || undefined }),
      recipesApi.categories(),
    ])
    recipes.value = list
    categories.value = cats
  } catch (e) {
    error.value = e.message
  } finally {
    loading.value = false
  }
}

let timer
watch(search, () => {
  clearTimeout(timer)
  timer = setTimeout(applyFilters, 300)
})
watch([category, favorites], applyFilters)

function applyFilters() {
  router.replace({
    query: {
      ...(search.value ? { q: search.value } : {}),
      ...(category.value ? { category: category.value } : {}),
      ...(favorites.value ? { favorites: '1' } : {}),
    },
  })
  load()
}

onMounted(load)
useRealtime('recipes', load)

const canEdit = computed(() => session.isParent || !session.user)
const hasFilters = computed(() => search.value || category.value || favorites.value)

async function toggleFavorite(r) {
  const next = !r.isFavorite
  r.isFavorite = next
  try {
    await recipesApi.setFavorite(r.id, next)
  } catch (e) {
    r.isFavorite = !next
    if (!e.cancelled) error.value = e.message
  }
}

function clearFilters() {
  search.value = ''
  category.value = ''
  favorites.value = false
}
</script>

<template>
  <div>
    <div class="d-flex flex-wrap gap-2 align-items-center mb-3">
      <div class="input-group search-box">
        <span class="input-group-text"><i class="fa-solid fa-magnifying-glass" /></span>
        <input v-model="search" type="search" class="form-control form-control-lg" placeholder="Search recipes, ingredients, categories" />
      </div>
      <button type="button" class="btn btn-lg btn-touch" :class="favorites ? 'btn-warning' : 'btn-outline-warning'" @click="favorites = !favorites">
        <i class="fa-solid fa-star" /><span class="d-none d-md-inline ms-1">Favorites</span>
      </button>
      <RouterLink v-if="canEdit" :to="{ name: 'recipe-new' }" class="btn btn-lg btn-primary ms-auto">
        <i class="fa-solid fa-plus me-1" />New recipe
      </RouterLink>
    </div>

    <div v-if="categories.length" class="d-flex flex-wrap gap-2 mb-3">
      <button type="button" class="btn btn-sm rounded-pill" :class="!category ? 'btn-primary' : 'btn-outline-secondary'" @click="category = ''">All</button>
      <button
        v-for="c in categories"
        :key="c"
        type="button"
        class="btn btn-sm rounded-pill"
        :class="category === c ? 'btn-primary' : 'btn-outline-secondary'"
        @click="category = category === c ? '' : c"
      >
        {{ c }}
      </button>
    </div>

    <div v-if="error" class="alert alert-danger">{{ error }}</div>
    <div v-if="loading" class="text-center py-5"><span class="spinner-border" /></div>
    <div v-else-if="!recipes.length" class="empty-state">
      <i class="fa-solid fa-book-open" />
      <template v-if="hasFilters">
        No recipes match. <button type="button" class="btn btn-link p-0 align-baseline" @click="clearFilters">Clear filters</button>
      </template>
      <template v-else>
        No recipes yet.
        <RouterLink v-if="canEdit" :to="{ name: 'recipe-new' }">Add your first recipe</RouterLink>
      </template>
    </div>
    <div v-else class="row g-3">
      <div v-for="r in recipes" :key="r.id" class="col-sm-6 col-lg-4 col-xxl-3">
        <RecipeCard :recipe="r" @toggle-favorite="toggleFavorite" @category="category = $event" />
      </div>
    </div>
  </div>
</template>

<style scoped>
.search-box {
  max-width: 560px;
  flex: 1 1 280px;
}
</style>
