<script setup>
import { computed, ref, watch as watchRef } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import WatchGate from '@/components/watch/WatchGate.vue'
import { watchApi } from '@/api/watch'
import { useWatch } from '@/stores/watch'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'

// Public-domain films from the Internet Archive. Anyone can browse; parents add films to the Movies library,
// which downloads them to the server (progress shows at the top).
const watch = useWatch()
const session = useSession()

const movies = ref([])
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
    const result = await watchApi.freeMovies(search.value.trim(), next)
    movies.value = more ? [...movies.value, ...result.items] : result.items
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
watchRef(() => watch.ready, (ready) => ready && (load(), loadDownloads()), { immediate: true })

// ---- Downloads ------------------------------------------------------------
const downloads = ref([])
async function loadDownloads() {
  try {
    downloads.value = await watchApi.downloads('Movie')
  } catch {
    // Shown elsewhere if the server is down.
  }
}
useRealtime(['watch'], async () => {
  await loadDownloads()
  // Refresh the badges on the posters once a download finishes or starts.
  const statusById = Object.fromEntries(downloads.value.map((d) => [d.identifier, d.status]))
  movies.value = movies.value.map((m) => (statusById[m.identifier] && statusById[m.identifier] !== 'Cancelled' ? { ...m, status: statusById[m.identifier] } : m))
})
const activeDownloads = computed(() => downloads.value.filter((d) => ['Queued', 'Downloading', 'Failed'].includes(d.status)))

function percent(d) {
  return d.sizeBytes ? Math.min(100, Math.round((d.downloadedBytes / d.sizeBytes) * 100)) : null
}
function size(bytes) {
  if (!bytes) return ''
  return bytes >= 1e9 ? `${(bytes / 1e9).toFixed(1)} GB` : `${Math.round(bytes / 1e6)} MB`
}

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

async function show(movie) {
  open.value = true
  detail.value = { movie }
  detailError.value = ''
  try {
    detail.value = await watchApi.freeMovie(movie.identifier)
  } catch (e) {
    detailError.value = e.message
  }
}

async function add() {
  adding.value = true
  detailError.value = ''
  try {
    await watchApi.download(detail.value.movie.identifier)
    detail.value = { ...detail.value, movie: { ...detail.value.movie, status: 'Queued' } }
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
  <WatchGate>
    <div class="fo-card p-3 mb-3 intro">
      <h1 class="h4 mb-1"><i class="fa-solid fa-landmark text-primary me-2" />Free classics</h1>
      <p class="mb-0 text-body-secondary">
        Thousands of films whose copyright has expired, from the <a href="https://archive.org/details/feature_films" target="_blank" rel="noopener">Internet Archive</a>.
        <template v-if="session.isParent">Tap one and choose <em>Add to library</em> to save it to your Movies.</template>
        <template v-else>Ask a parent to add the ones you'd like to watch.</template>
      </p>
    </div>

    <div v-if="activeDownloads.length" class="fo-card p-3 mb-3">
      <div class="fo-section-title">Downloads</div>
      <div v-for="d in activeDownloads" :key="d.id" class="d-flex align-items-center gap-3 py-1">
        <div class="flex-grow-1 min-w-0">
          <div class="fw-semibold text-truncate">{{ d.title }} <span v-if="d.year" class="text-body-secondary fw-normal">({{ d.year }})</span></div>
          <div v-if="d.status === 'Failed'" class="small text-danger">{{ d.error || 'Failed' }}</div>
          <div v-else-if="d.status === 'Queued'" class="small text-body-secondary">Waiting…</div>
          <div v-else class="progress" style="height: 8px">
            <div class="progress-bar progress-bar-striped progress-bar-animated" :style="{ width: `${percent(d) ?? 100}%` }" />
          </div>
        </div>
        <span class="small text-body-secondary text-nowrap">
          {{ d.status === 'Downloading' ? `${size(d.downloadedBytes)}${d.sizeBytes ? ` of ${size(d.sizeBytes)}` : ''}` : '' }}
        </span>
        <button v-if="session.isParent" type="button" class="btn btn-sm btn-outline-secondary" :title="d.status === 'Failed' ? 'Dismiss' : 'Cancel'" @click="cancel(d)">
          <i class="fa-solid fa-xmark" />
        </button>
      </div>
    </div>

    <div class="d-flex flex-wrap gap-2 align-items-center mb-3">
      <input v-model="search" type="search" class="form-control form-control-lg flex-grow-1" placeholder="Search by title, actor, genre…" style="max-width: 480px" />
      <span class="text-body-secondary">{{ total.toLocaleString() }} films</span>
    </div>

    <div v-if="error" class="alert alert-warning">{{ error }}</div>
    <div class="free-grid">
      <button v-for="m in movies" :key="m.identifier" type="button" class="free-movie" @click="show(m)">
        <div class="free-thumb">
          <img :src="m.thumbUrl" :alt="m.title" loading="lazy" />
          <span v-if="m.status && m.status !== 'Cancelled'" class="badge free-status" :class="m.status === 'Done' ? 'text-bg-success' : 'text-bg-primary'">
            <i class="fa-solid" :class="m.status === 'Done' ? 'fa-check' : 'fa-download'" />
          </span>
        </div>
        <div class="fw-semibold text-truncate mt-1">{{ m.title }}</div>
        <div class="small text-body-secondary">{{ m.year || ' ' }}</div>
      </button>
    </div>
    <div class="text-center my-3">
      <i v-if="loading" class="fa-solid fa-spinner fa-spin fa-2x text-body-secondary" />
      <button v-else-if="movies.length < total" type="button" class="btn btn-outline-primary btn-lg" @click="load(true)">Show more</button>
    </div>

    <AppModal v-model="open" :title="detail?.movie?.title || ''" size="lg">
      <template v-if="detail">
        <div class="d-flex flex-column flex-sm-row gap-3">
          <img :src="detail.movie.thumbUrl" :alt="detail.movie.title" class="detail-thumb" />
          <div class="flex-grow-1">
            <div class="text-body-secondary mb-2">
              {{ [detail.movie.year, detail.runtimeMinutes ? `${detail.runtimeMinutes} min` : null, detail.height ? `${detail.height}p` : null, size(detail.sizeBytes)].filter(Boolean).join(' · ') }}
            </div>
            <p v-if="detail.movie.description" class="detail-text">{{ detail.movie.description }}</p>
            <p class="small mb-1">
              <a :href="detail.pageUrl" target="_blank" rel="noopener">View on the Internet Archive <i class="fa-solid fa-arrow-up-right-from-square" /></a>
            </p>
            <p v-if="detail.licenseUrl" class="small mb-1">
              License: <a :href="detail.licenseUrl" target="_blank" rel="noopener">{{ detail.licenseUrl }}</a>
            </p>
            <p v-else-if="detail.pageUrl" class="small text-body-secondary mb-1">
              No license listed: most of this collection is public domain, but check the item's page if you're unsure.
            </p>
            <div v-if="detail.movie.status" class="mt-2 fw-semibold"><i class="fa-solid fa-circle-info me-1 text-primary" />{{ statusLabel[detail.movie.status] }}</div>
            <div v-if="detail.fileName === null" class="mt-2 text-warning">This film has no video the app can use.</div>
            <div v-if="detailError" class="alert alert-danger mt-2 mb-0">{{ detailError }}</div>
          </div>
        </div>
      </template>
      <template #footer>
        <button type="button" class="btn btn-outline-secondary" @click="open = false">Close</button>
        <button
          v-if="session.isParent && detail?.fileName && (!detail.movie.status || detail.movie.status === 'Failed')"
          type="button"
          class="btn btn-primary"
          :disabled="adding"
          @click="add"
        >
          <i class="fa-solid fa-plus me-2" />Add to library
        </button>
      </template>
    </AppModal>
  </WatchGate>
</template>

<style scoped>
.free-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(170px, 1fr));
  gap: 1rem;
}
.free-movie {
  background: none;
  border: 0;
  padding: 0;
  text-align: left;
  color: var(--bs-body-color);
  min-width: 0;
}
.free-thumb {
  position: relative;
  aspect-ratio: 4 / 3;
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
  width: 220px;
  max-width: 100%;
  align-self: flex-start;
  border-radius: 0.5rem;
}
.detail-text {
  max-height: 14rem;
  overflow-y: auto;
}
.min-w-0 {
  min-width: 0;
}
</style>
