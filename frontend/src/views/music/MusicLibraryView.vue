<script setup>
import { computed, ref, watch as watchRef } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import WatchGate from '@/components/watch/WatchGate.vue'
import AlbumCard from '@/components/music/AlbumCard.vue'
import TrackList from '@/components/music/TrackList.vue'
import { libraryItems } from '@/components/music/format'
import { musicApi } from '@/api/music'
import { useWatch } from '@/stores/watch'

// Your own music: albums, artists or songs, with search. The tab is kept in the address (?tab=) so Back works.
const route = useRoute()
const router = useRouter()
const watch = useWatch()

const PAGE = 60
const tab = computed(() => (['albums', 'artists', 'songs'].includes(route.query.tab) ? route.query.tab : 'albums'))
const search = ref('')
const sort = ref('added')
const items = ref([])
const total = ref(0)
const loading = ref(false)
const error = ref('')

async function load(more = false) {
  if (!watch.ready) return
  loading.value = true
  error.value = ''
  try {
    const params = { search: search.value || undefined, skip: more ? items.value.length : 0, take: PAGE }
    const page =
      tab.value === 'albums'
        ? await musicApi.albums({ ...params, sort: sort.value })
        : tab.value === 'artists'
          ? await musicApi.artists(params)
          : await musicApi.songs(params)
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
watchRef([tab, sort], () => {
  items.value = []
  load()
})
watchRef(() => watch.ready, () => load(), { immediate: true })

const songItems = computed(() => (tab.value === 'songs' ? libraryItems(items.value) : []))
const tabs = [
  { id: 'albums', icon: 'fa-compact-disc', label: 'Albums' },
  { id: 'artists', icon: 'fa-microphone', label: 'Artists' },
  { id: 'songs', icon: 'fa-music', label: 'Songs' },
]
</script>

<template>
  <WatchGate app="Music">
    <ul class="nav nav-pills mb-3">
      <li v-for="t in tabs" :key="t.id" class="nav-item">
        <button type="button" class="nav-link" :class="{ active: tab === t.id }" @click="router.replace({ query: { tab: t.id } })">
          <i class="fa-solid me-1" :class="t.icon" />{{ t.label }}
        </button>
      </li>
    </ul>

    <div class="d-flex flex-wrap gap-2 align-items-center mb-3">
      <input v-model="search" type="search" class="form-control form-control-lg flex-grow-1" :placeholder="`Search ${tab}…`" style="max-width: 420px" />
      <select v-if="tab === 'albums'" v-model="sort" class="form-select form-select-lg w-auto" aria-label="Sort">
        <option value="added">Newest added</option>
        <option value="name">A–Z</option>
        <option value="artist">By artist</option>
        <option value="year">By year</option>
      </select>
      <span class="text-body-secondary">{{ total }} {{ tab }}</span>
    </div>

    <div v-if="error" class="alert alert-danger">{{ error }}</div>
    <div v-else-if="!items.length && !loading" class="fo-card p-4 text-center">
      <i class="fa-solid fa-compact-disc fa-2x text-primary mb-2" />
      <h2 class="h5">{{ search ? `Nothing matches "${search}"` : 'No music yet' }}</h2>
      <p v-if="!search" class="text-body-secondary mb-3">Copy music into the server's media folder (Music), or add free albums.</p>
      <RouterLink v-if="!search" :to="{ name: 'music-free' }" class="btn btn-primary"><i class="fa-solid fa-landmark me-2" />Free music</RouterLink>
    </div>

    <div v-if="tab === 'songs' && items.length" class="fo-card p-2"><TrackList :items="songItems" show-album /></div>
    <div v-else class="album-grid">
      <template v-if="tab === 'albums'">
        <AlbumCard
          v-for="a in items"
          :key="a.id"
          :to="{ name: 'music-album', params: { id: a.id } }"
          :title="a.name"
          :subtitle="[a.artist, a.year].filter(Boolean).join(' · ')"
          :image-url="a.imageUrl"
        />
      </template>
      <template v-else-if="tab === 'artists'">
        <AlbumCard
          v-for="a in items"
          :key="a.id"
          :to="{ name: 'music-artist', params: { id: a.id } }"
          :title="a.name"
          :image-url="a.imageUrl"
          icon="fa-microphone"
          round
        />
      </template>
    </div>

    <div class="text-center my-3">
      <i v-if="loading" class="fa-solid fa-spinner fa-spin fa-2x text-body-secondary" />
      <button v-else-if="items.length < total" type="button" class="btn btn-outline-primary btn-lg" @click="load(true)">Show more</button>
    </div>
  </WatchGate>
</template>

<style scoped>
.album-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(150px, 1fr));
  gap: 1rem;
}
.album-grid > :deep(.album-card) {
  width: auto;
}
</style>
