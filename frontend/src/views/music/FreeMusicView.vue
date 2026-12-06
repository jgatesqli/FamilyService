<script setup>
import { computed, ref, watch as watchRef } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import AppModal from '@/components/common/AppModal.vue'
import TrackList from '@/components/music/TrackList.vue'
import { archiveItems, formatDuration } from '@/components/music/format'
import { musicApi } from '@/api/music'
import { watchApi } from '@/api/watch'
import { usePlayer } from '@/stores/player'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'

// Free music from the Internet Archive: live concerts (the Live Music Archive) and Creative Commons netlabel
// albums. Anyone can listen right away; parents can add an album to the Music library.
const route = useRoute()
const router = useRouter()
const session = useSession()
const player = usePlayer()

const COLLECTIONS = [
  { id: 'live', icon: 'fa-guitar', label: 'Live concerts', blurb: 'Recordings by bands that welcome fans taping their shows: the Grateful Dead, Phish, and thousands more.' },
  { id: 'netlabels', icon: 'fa-headphones', label: 'Netlabel albums', blurb: 'Albums independent labels release for free under Creative Commons licenses: electronic, ambient, rock, hip hop…' },
]
const collection = computed(() => (route.query.c === 'netlabels' ? 'netlabels' : 'live'))
const blurb = computed(() => COLLECTIONS.find((c) => c.id === collection.value).blurb)

const albums = ref([])
const total = ref(0)
const page = ref(1)
const search = ref('')
const loading = ref(false)
const error = ref('')

async function load(more = false) {
  loading.value = true
  error.value = ''
  try {
    const next = more ? page.value + 1 : 1
    const result = await musicApi.archive(collection.value, search.value.trim(), next)
    albums.value = more ? [...albums.value, ...result.items] : result.items
    total.value = result.total
    page.value = next
  } catch (e) {
    error.value = e.message
  } finally {
    loading.value = false
  }
}
let debounce
watchRef(search, () => {
  clearTimeout(debounce)
  debounce = setTimeout(() => load(), 400)
})
watchRef(collection, () => {
  albums.value = []
  load()
}, { immediate: true })

// ---- Downloads ------------------------------------------------------------
const downloads = ref([])
async function loadDownloads() {
  downloads.value = await watchApi.downloads('Music').catch(() => [])
}
loadDownloads()
useRealtime(['watch'], async () => {
  await loadDownloads()
  const byId = Object.fromEntries(downloads.value.map((d) => [d.identifier, d.status]))
  albums.value = albums.value.map((a) => (byId[a.identifier] && byId[a.identifier] !== 'Cancelled' ? { ...a, status: byId[a.identifier] } : a))
})
const activeDownloads = computed(() => downloads.value.filter((d) => ['Queued', 'Downloading', 'Failed'].includes(d.status)))
const percent = (d) => (d.sizeBytes ? Math.min(100, Math.round((d.downloadedBytes / d.sizeBytes) * 100)) : null)
const size = (bytes) => (!bytes ? '' : bytes >= 1e9 ? `${(bytes / 1e9).toFixed(1)} GB` : `${Math.round(bytes / 1e6)} MB`)

async function cancel(d) {
  try {
    await watchApi.cancelDownload(d.id)
    await loadDownloads()
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  }
}

// ---- Details --------------------------------------------------------------
const open = ref(false)
const detail = ref(null)
const detailError = ref('')
const adding = ref(false)

async function show(album) {
  open.value = true
  detail.value = { album, tracks: null }
  detailError.value = ''
  try {
    detail.value = await musicApi.archiveItem(album.identifier)
  } catch (e) {
    detailError.value = e.message
  }
}

const detailItems = computed(() => (detail.value?.tracks ? archiveItems(detail.value) : []))
const detailLength = computed(() => (detail.value?.tracks || []).reduce((s, t) => s + (t.durationSeconds || 0), 0))

function playAll() {
  player.playList(detailItems.value)
}

async function add() {
  adding.value = true
  detailError.value = ''
  try {
    await musicApi.downloadAlbum(detail.value.album.identifier)
    detail.value = { ...detail.value, album: { ...detail.value.album, status: 'Queued' } }
    await loadDownloads()
  } catch (e) {
    if (!e.cancelled) detailError.value = e.message
  } finally {
    adding.value = false
  }
}

const statusLabel = { Queued: 'Waiting to download', Downloading: 'Downloading', Done: 'In your library', Failed: 'Download failed' }
</script>

<template>
  <ul class="nav nav-pills mb-2">
    <li v-for="c in COLLECTIONS" :key="c.id" class="nav-item">
      <button type="button" class="nav-link" :class="{ active: collection === c.id }" @click="router.replace({ query: { c: c.id } })">
        <i class="fa-solid me-1" :class="c.icon" />{{ c.label }}
      </button>
    </li>
  </ul>
  <p class="text-body-secondary">
    {{ blurb }} From the <a href="https://archive.org/details/audio" target="_blank" rel="noopener">Internet Archive</a>.
    <template v-if="session.isParent">Parents can add albums to your Music library.</template>
  </p>

  <div v-if="activeDownloads.length" class="fo-card p-3 mb-3">
    <div class="fo-section-title">Downloads</div>
    <div v-for="d in activeDownloads" :key="d.id" class="d-flex align-items-center gap-3 py-1">
      <div class="flex-grow-1 min-w-0">
        <div class="fw-semibold text-truncate">{{ d.title }} <span v-if="d.artist" class="text-body-secondary fw-normal">· {{ d.artist }}</span></div>
        <div v-if="d.status === 'Failed'" class="small text-danger">{{ d.error || 'Failed' }}</div>
        <div v-else-if="d.status === 'Queued'" class="small text-body-secondary">Waiting…</div>
        <div v-else class="progress" style="height: 8px">
          <div class="progress-bar progress-bar-striped progress-bar-animated" :style="{ width: `${percent(d) ?? 100}%` }" />
        </div>
      </div>
      <span class="small text-body-secondary text-nowrap">{{ d.status === 'Downloading' ? `${size(d.downloadedBytes)}${d.sizeBytes ? ` of ${size(d.sizeBytes)}` : ''}` : '' }}</span>
      <button v-if="session.isParent" type="button" class="btn btn-sm btn-outline-secondary" :title="d.status === 'Failed' ? 'Dismiss' : 'Cancel'" @click="cancel(d)">
        <i class="fa-solid fa-xmark" />
      </button>
    </div>
  </div>

  <div class="d-flex flex-wrap gap-2 align-items-center mb-3">
    <input v-model="search" type="search" class="form-control form-control-lg flex-grow-1" :placeholder="collection === 'live' ? 'Band, venue, year…' : 'Artist, album, genre…'" style="max-width: 480px" />
    <span class="text-body-secondary">{{ total.toLocaleString() }} {{ collection === 'live' ? 'concerts' : 'albums' }}</span>
  </div>

  <div v-if="error" class="alert alert-warning">{{ error }}</div>
  <div class="free-grid">
    <button v-for="a in albums" :key="a.identifier" type="button" class="free-album" @click="show(a)">
      <div class="free-thumb">
        <img :src="a.thumbUrl" :alt="a.title" loading="lazy" />
        <span v-if="a.status && a.status !== 'Cancelled'" class="badge free-status" :class="a.status === 'Done' ? 'text-bg-success' : 'text-bg-primary'">
          <i class="fa-solid" :class="a.status === 'Done' ? 'fa-check' : 'fa-download'" />
        </span>
      </div>
      <div class="fw-semibold text-truncate mt-1">{{ a.title }}</div>
      <div class="small text-body-secondary text-truncate">{{ [a.artist, a.year].filter(Boolean).join(' · ') || ' ' }}</div>
    </button>
  </div>
  <div class="text-center my-3">
    <i v-if="loading" class="fa-solid fa-spinner fa-spin fa-2x text-body-secondary" />
    <button v-else-if="albums.length < total" type="button" class="btn btn-outline-primary btn-lg" @click="load(true)">Show more</button>
  </div>

  <AppModal v-model="open" :title="detail?.album?.title || ''" size="lg">
    <template v-if="detail">
      <div class="d-flex flex-column flex-sm-row gap-3 mb-3">
        <img :src="detail.album.thumbUrl" :alt="detail.album.title" class="detail-thumb" />
        <div class="flex-grow-1 min-w-0">
          <div class="text-body-secondary mb-2">
            {{ [detail.album.artist, detail.album.year, detail.tracks ? `${detail.tracks.length} tracks` : null, detailLength ? formatDuration(detailLength) : null, size(detail.sizeBytes)].filter(Boolean).join(' · ') }}
          </div>
          <p v-if="detail.description" class="detail-text small">{{ detail.description }}</p>
          <p class="small mb-1">
            <a :href="detail.pageUrl" target="_blank" rel="noopener">View on the Internet Archive <i class="fa-solid fa-arrow-up-right-from-square" /></a>
            <template v-if="detail.licenseUrl"> · <a :href="detail.licenseUrl" target="_blank" rel="noopener">License</a></template>
          </p>
          <div v-if="detail.streamOnly" class="small text-body-secondary"><i class="fa-solid fa-circle-info me-1" />The artist allows listening, but not downloading.</div>
          <div v-if="detail.album.status" class="mt-1 fw-semibold"><i class="fa-solid fa-circle-info me-1 text-primary" />{{ statusLabel[detail.album.status] }}</div>
          <div class="d-flex flex-wrap gap-2 mt-2">
            <button type="button" class="btn btn-primary" :disabled="!detailItems.length" @click="playAll"><i class="fa-solid fa-play me-2" />Play</button>
            <button type="button" class="btn btn-outline-primary" :disabled="!detailItems.length" @click="player.enqueue(detailItems)"><i class="fa-solid fa-list me-2" />Add to queue</button>
          </div>
        </div>
      </div>
      <div v-if="detailError" class="alert alert-danger">{{ detailError }}</div>
      <div v-else-if="!detail.tracks" class="text-center text-body-secondary py-3"><i class="fa-solid fa-spinner fa-spin" /></div>
      <div v-else-if="!detail.tracks.length" class="text-warning">This item has no music the app can play.</div>
      <TrackList v-else :items="detailItems" :numbers="detail.tracks.map((t, i) => t.track ?? i + 1)" />
    </template>
    <template #footer>
      <button type="button" class="btn btn-outline-secondary" @click="open = false">Close</button>
      <button
        v-if="session.isParent && detail?.tracks?.length && !detail.streamOnly && (!detail.album.status || detail.album.status === 'Failed')"
        type="button"
        class="btn btn-primary"
        :disabled="adding"
        @click="add"
      >
        <i class="fa-solid fa-plus me-2" />Add to library
      </button>
    </template>
  </AppModal>
</template>

<style scoped>
.free-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(160px, 1fr));
  gap: 1rem;
}
.free-album {
  background: none;
  border: 0;
  padding: 0;
  text-align: left;
  color: var(--bs-body-color);
  min-width: 0;
}
.free-thumb {
  position: relative;
  aspect-ratio: 1;
  border-radius: 0.6rem;
  overflow: hidden;
  background: var(--bs-tertiary-bg);
  border: 2px solid var(--fo-ink);
}
.free-thumb img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}
.free-status {
  position: absolute;
  top: 0.4rem;
  right: 0.4rem;
}
.detail-thumb {
  width: 180px;
  max-width: 100%;
  align-self: flex-start;
  border-radius: 0.5rem;
}
.detail-text {
  max-height: 9rem;
  overflow-y: auto;
}
.min-w-0 {
  min-width: 0;
}
</style>
