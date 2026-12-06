<script setup>
import { onMounted, ref, watch as watchRef } from 'vue'
import StationCard from '@/components/music/StationCard.vue'
import { musicApi } from '@/api/music'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'

// Internet radio from radio-browser.info: family favorites on top, then browse by genre, country or name.
// Stations play through the home server, so they never see which device is listening.
const session = useSession()

const COUNTRIES = [
  ['', 'Any country'],
  ['US', 'United States'],
  ['CA', 'Canada'],
  ['GB', 'United Kingdom'],
  ['IE', 'Ireland'],
  ['AU', 'Australia'],
  ['NZ', 'New Zealand'],
  ['DE', 'Germany'],
  ['FR', 'France'],
  ['ES', 'Spain'],
  ['IT', 'Italy'],
  ['NL', 'Netherlands'],
  ['MX', 'Mexico'],
  ['BR', 'Brazil'],
  ['JP', 'Japan'],
]

const allowed = ref(null)
const favorites = ref([])
const tags = ref([])
const tag = ref('')
const country = ref('')
const name = ref('')
const results = ref([])
const page = ref(1)
const more = ref(false)
const loading = ref(false)
const error = ref('')

async function loadFavorites() {
  favorites.value = await musicApi.favorites().catch(() => [])
}

async function search(next = false) {
  loading.value = true
  error.value = ''
  try {
    const p = next ? page.value + 1 : 1
    const list = await musicApi.radioSearch({ name: name.value || undefined, tag: tag.value || undefined, country: country.value || undefined, page: p })
    results.value = next ? [...results.value, ...list] : list
    page.value = p
    more.value = list.length >= 30
  } catch (e) {
    error.value = e.message
  } finally {
    loading.value = false
  }
}

onMounted(async () => {
  try {
    allowed.value = (await musicApi.radioAllowed()).allowed
  } catch {
    allowed.value = false
  }
  if (!allowed.value) return
  loadFavorites()
  musicApi.radioTags().then((t) => (tags.value = t)).catch(() => {})
  search()
})
useRealtime(['music'], loadFavorites)
watchRef(() => session.user?.id, async () => {
  allowed.value = (await musicApi.radioAllowed().catch(() => ({ allowed: false }))).allowed
  if (allowed.value) (loadFavorites(), search())
})

let debounce
watchRef(name, () => {
  clearTimeout(debounce)
  debounce = setTimeout(() => search(), 400)
})
watchRef([tag, country], () => search())

async function toggleFavorite(station) {
  try {
    if (station.isFavorite) await musicApi.removeFavorite(station.uuid)
    else await musicApi.addFavorite(station.uuid)
    station.isFavorite = !station.isFavorite
    const match = results.value.find((s) => s.uuid === station.uuid)
    if (match) match.isFavorite = station.isFavorite
    await loadFavorites()
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  }
}
</script>

<template>
  <div v-if="allowed === null" class="text-center text-body-secondary py-5"><i class="fa-solid fa-spinner fa-spin fa-2x" /></div>
  <div v-else-if="!allowed" class="fo-card p-4 text-center mx-auto" style="max-width: 560px">
    <i class="fa-solid fa-lock fa-2x text-body-secondary mb-2" />
    <h1 class="h5">Radio is turned off for {{ session.user?.name || 'the Family profile' }}</h1>
    <p class="text-body-secondary mb-0">Stations aren't rated, so parents choose who can listen in Music Settings.</p>
  </div>
  <template v-else>
    <section v-if="favorites.length" class="mb-4">
      <h2 class="h5"><i class="fa-solid fa-star text-warning me-2" />Family favorites</h2>
      <div class="station-grid">
        <StationCard v-for="s in favorites" :key="s.uuid" :station="s" @favorite="toggleFavorite" />
      </div>
    </section>

    <h2 class="h5"><i class="fa-solid fa-tower-broadcast text-primary me-2" />Find stations</h2>
    <div class="d-flex flex-wrap gap-2 mb-2">
      <input v-model="name" type="search" class="form-control form-control-lg flex-grow-1" placeholder="Station name…" style="max-width: 360px" />
      <select v-model="country" class="form-select form-select-lg w-auto" aria-label="Country">
        <option v-for="[code, label] in COUNTRIES" :key="code" :value="code">{{ label }}</option>
      </select>
    </div>
    <div v-if="tags.length" class="tags mb-3">
      <button type="button" class="btn btn-sm" :class="tag === '' ? 'btn-primary' : 'btn-outline-secondary'" @click="tag = ''">All</button>
      <button
        v-for="t in tags"
        :key="t.name"
        type="button"
        class="btn btn-sm"
        :class="tag === t.name ? 'btn-primary' : 'btn-outline-secondary'"
        @click="tag = tag === t.name ? '' : t.name"
      >
        {{ t.name }}
      </button>
    </div>

    <div v-if="error" class="alert alert-warning">{{ error }}</div>
    <div v-if="!loading && !results.length && !error" class="text-body-secondary py-3">No stations match. Try another genre or country.</div>
    <div class="station-grid">
      <StationCard v-for="s in results" :key="s.uuid" :station="s" @favorite="toggleFavorite" />
    </div>
    <div class="text-center my-3">
      <i v-if="loading" class="fa-solid fa-spinner fa-spin fa-2x text-body-secondary" />
      <button v-else-if="more" type="button" class="btn btn-outline-primary btn-lg" @click="search(true)">Show more</button>
    </div>
    <p class="small text-body-secondary mb-0">
      Station list from <a href="https://www.radio-browser.info" target="_blank" rel="noopener">radio-browser.info</a>, a free community directory.
      <template v-if="!session.isLoggedIn">Log in to save favorites.</template>
    </p>
  </template>
</template>

<style scoped>
.station-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(300px, 1fr));
  gap: 0.75rem;
}
.tags {
  display: flex;
  flex-wrap: wrap;
  gap: 0.35rem;
  max-height: 6.5rem;
  overflow-y: auto;
}
</style>
