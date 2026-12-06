<script setup>
import { computed, ref, watch as watchRef } from 'vue'
import WatchGate from '@/components/watch/WatchGate.vue'
import PosterCard from '@/components/watch/PosterCard.vue'
import { watchApi } from '@/api/watch'
import { useWatch } from '@/stores/watch'

// The Movies or Shows library as a poster grid, with search and sorting.
const props = defineProps({ kind: { type: String, required: true } }) // movies | shows

const PAGE = 48
const watch = useWatch()
const items = ref([])
const total = ref(0)
const loading = ref(false)
const error = ref('')
const search = ref('')
const sort = ref('added')

async function load(more = false) {
  if (!watch.ready) return
  loading.value = true
  error.value = ''
  try {
    const page = await watchApi.library(props.kind, {
      search: search.value || undefined,
      sort: sort.value,
      skip: more ? items.value.length : 0,
      take: PAGE,
    })
    items.value = more ? [...items.value, ...page.items] : page.items
    total.value = page.total
  } catch (e) {
    error.value = e.message
  } finally {
    loading.value = false
  }
}

let debounce
watchRef(search, () => {
  clearTimeout(debounce)
  debounce = setTimeout(() => load(), 300)
})
watchRef([sort, () => props.kind], () => load())
watchRef(() => watch.ready, () => load(), { immediate: true })

const noun = computed(() => (props.kind === 'movies' ? 'movies' : 'shows'))
</script>

<template>
  <WatchGate>
    <div class="d-flex flex-wrap gap-2 align-items-center mb-3">
      <input v-model="search" type="search" class="form-control form-control-lg flex-grow-1" :placeholder="`Search ${noun}…`" style="max-width: 420px" />
      <select v-model="sort" class="form-select form-select-lg w-auto" aria-label="Sort">
        <option value="added">Newest added</option>
        <option value="name">A–Z</option>
        <option value="rating">Top rated</option>
      </select>
      <span class="text-body-secondary">{{ total }} {{ noun }}</span>
    </div>

    <div v-if="error" class="alert alert-danger">{{ error }}</div>
    <div v-else-if="!items.length && !loading" class="fo-card p-4 text-center">
      <i class="fa-solid fa-2x text-primary mb-2" :class="kind === 'movies' ? 'fa-film' : 'fa-tv'" />
      <h2 class="h5">{{ search ? `No ${noun} match "${search}"` : `No ${noun} yet` }}</h2>
      <p v-if="!search" class="text-body-secondary mb-3">
        Copy your own files into the server's media folder ({{ kind === 'movies' ? 'Movies' : 'Shows' }}), see docs/watch.md.
      </p>
      <RouterLink v-if="!search && kind === 'movies'" :to="{ name: 'watch-free' }" class="btn btn-primary">
        <i class="fa-solid fa-landmark me-2" />Browse free classics
      </RouterLink>
    </div>
    <div class="poster-grid">
      <PosterCard v-for="item in items" :key="item.id" :item="item" />
    </div>
    <div class="text-center my-3">
      <i v-if="loading" class="fa-solid fa-spinner fa-spin fa-2x text-body-secondary" />
      <button v-else-if="items.length < total" type="button" class="btn btn-outline-primary btn-lg" @click="load(true)">Show more</button>
    </div>
  </WatchGate>
</template>

<style scoped>
.poster-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(140px, 1fr));
  gap: 1rem;
}
.poster-grid > :deep(.poster) {
  width: auto;
}
</style>
