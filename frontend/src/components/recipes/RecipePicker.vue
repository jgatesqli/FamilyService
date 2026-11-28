<script setup>
import { onMounted, ref, watch } from 'vue'
import { recipesApi } from '@/api/recipes'

// Searchable recipe list; emits "pick" with the recipe summary.
const emit = defineEmits(['pick'])

const search = ref('')
const recipes = ref([])
const loading = ref(false)
let timer

async function load() {
  loading.value = true
  try {
    recipes.value = await recipesApi.list({ search: search.value || undefined })
  } catch {
    recipes.value = []
  } finally {
    loading.value = false
  }
}

watch(search, () => {
  clearTimeout(timer)
  timer = setTimeout(load, 250)
})
onMounted(load)
</script>

<template>
  <div class="recipe-picker">
    <div class="input-group mb-2">
      <span class="input-group-text"><i class="fa-solid fa-magnifying-glass" /></span>
      <input v-model="search" class="form-control" placeholder="Search recipes or ingredients" autofocus />
    </div>
    <div class="list-group picker-list">
      <button v-for="r in recipes" :key="r.id" type="button" class="list-group-item list-group-item-action d-flex align-items-center gap-2" @click="emit('pick', r)">
        <img v-if="r.photoUrl" :src="r.photoUrl" alt="" class="picker-thumb" />
        <span v-else class="picker-thumb placeholder-thumb"><i class="fa-solid fa-utensils" /></span>
        <span class="flex-grow-1 text-truncate">
          <i v-if="r.isFavorite" class="fa-solid fa-star text-warning me-1" />{{ r.name }}
        </span>
        <span class="small text-body-secondary text-nowrap">{{ r.servings }} servings</span>
      </button>
      <div v-if="!recipes.length && !loading" class="list-group-item text-body-secondary small">
        No recipes found. <RouterLink :to="{ name: 'recipe-new' }">Create one</RouterLink>
      </div>
      <div v-if="loading" class="list-group-item text-center"><span class="spinner-border spinner-border-sm" /></div>
    </div>
  </div>
</template>

<style scoped>
.picker-list {
  max-height: 280px;
  overflow-y: auto;
}
.picker-thumb {
  width: 40px;
  height: 40px;
  border-radius: 0.5rem;
  object-fit: cover;
  flex-shrink: 0;
}
.placeholder-thumb {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  background: var(--bs-tertiary-bg);
  color: var(--bs-secondary-color);
}
</style>
