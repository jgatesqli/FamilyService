<script setup>
import { computed, ref, watch as watchRef } from 'vue'
import WatchGate from '@/components/watch/WatchGate.vue'
import { watchApi } from '@/api/watch'
import { useWatch } from '@/stores/watch'

// A movie or show: artwork, details and Play / Resume. Shows list their seasons and episodes.
const props = defineProps({ id: { type: String, required: true } })

const watch = useWatch()
const detail = ref(null)
const episodes = ref([])
const seasonId = ref(null)
const error = ref('')

async function load() {
  if (!watch.ready) return
  error.value = ''
  detail.value = null
  try {
    detail.value = await watchApi.item(props.id)
    seasonId.value = detail.value.seasons[0]?.id || null
  } catch (e) {
    error.value = e.message
  }
}
watchRef([() => watch.ready, () => props.id], load, { immediate: true })

watchRef(seasonId, async (id) => {
  episodes.value = []
  if (!id || detail.value?.item.type !== 'Series') return
  try {
    episodes.value = await watchApi.episodes(props.id, id)
  } catch (e) {
    error.value = e.message
  }
})

const item = computed(() => detail.value?.item)
const facts = computed(() => {
  const i = item.value
  if (!i) return []
  return [i.year, i.rating, i.runtimeMinutes ? `${i.runtimeMinutes} min` : null, i.communityRating ? `★ ${i.communityRating.toFixed(1)}` : null].filter(Boolean)
})
const resumeLabel = computed(() => {
  const t = item.value?.resumeTicks
  if (!t) return null
  const minutes = Math.floor(t / 600_000_000)
  return `Resume from ${Math.floor(minutes / 60) ? `${Math.floor(minutes / 60)}h ` : ''}${minutes % 60}m`
})
</script>

<template>
  <WatchGate>
    <div v-if="error" class="alert alert-danger">{{ error }}</div>
    <div v-else-if="!item" class="text-center text-body-secondary py-5"><i class="fa-solid fa-spinner fa-spin fa-2x" /></div>
    <template v-else>
      <div class="hero fo-card mb-3" :style="item.backdropUrl ? { backgroundImage: `url(${item.backdropUrl})` } : {}">
        <div class="hero-shade d-flex flex-column flex-md-row gap-3 p-3 p-md-4">
          <img v-if="item.posterUrl" :src="item.posterUrl" :alt="item.name" class="hero-poster d-none d-sm-block" />
          <div class="flex-grow-1">
            <h1 class="h2 mb-1">{{ item.name }}</h1>
            <div class="mb-2 opacity-75">{{ facts.join(' · ') }}</div>
            <div v-if="item.genres.length" class="mb-2">
              <span v-for="g in item.genres" :key="g" class="badge rounded-pill text-bg-light me-1">{{ g }}</span>
            </div>
            <p v-if="item.overview" class="overview">{{ item.overview }}</p>
            <div v-if="item.type !== 'Series'" class="d-flex flex-wrap gap-2">
              <RouterLink v-if="resumeLabel" :to="{ name: 'watch-play', params: { id: item.id }, query: { resume: 1 } }" class="btn btn-primary btn-lg">
                <i class="fa-solid fa-play me-2" />{{ resumeLabel }}
              </RouterLink>
              <RouterLink :to="{ name: 'watch-play', params: { id: item.id } }" class="btn btn-lg" :class="resumeLabel ? 'btn-light' : 'btn-primary'">
                <i class="fa-solid me-2" :class="resumeLabel ? 'fa-rotate-left' : 'fa-play'" />{{ resumeLabel ? 'Start over' : 'Play' }}
              </RouterLink>
            </div>
          </div>
        </div>
      </div>

      <template v-if="item.type === 'Series'">
        <div v-if="detail.seasons.length > 1" class="d-flex flex-wrap gap-2 mb-3">
          <button
            v-for="s in detail.seasons"
            :key="s.id"
            type="button"
            class="btn"
            :class="s.id === seasonId ? 'btn-primary' : 'btn-outline-primary'"
            @click="seasonId = s.id"
          >
            {{ s.name }}
          </button>
        </div>
        <div class="episodes">
          <RouterLink
            v-for="e in episodes"
            :key="e.id"
            :to="{ name: 'watch-play', params: { id: e.id }, query: e.resumeTicks ? { resume: 1 } : {} }"
            class="episode fo-card"
          >
            <div class="episode-thumb">
              <img v-if="e.posterUrl" :src="e.posterUrl" :alt="e.name" loading="lazy" />
              <i v-else class="fa-solid fa-play" />
              <div v-if="e.playedPercent > 0 && !e.played" class="progress-line"><div :style="{ width: `${e.playedPercent}%` }" /></div>
            </div>
            <div class="min-w-0 flex-grow-1">
              <div class="fw-semibold">
                <span class="text-body-secondary me-1">{{ e.episode }}.</span>{{ e.name }}
                <i v-if="e.played" class="fa-solid fa-circle-check text-success ms-1" title="Watched" />
              </div>
              <div class="small text-body-secondary">{{ e.runtimeMinutes ? `${e.runtimeMinutes} min` : '' }}</div>
              <div v-if="e.overview" class="small episode-overview">{{ e.overview }}</div>
            </div>
          </RouterLink>
          <div v-if="!episodes.length && detail.seasons.length" class="text-body-secondary">Loading episodes…</div>
        </div>
      </template>
    </template>
  </WatchGate>
</template>

<style scoped>
.hero {
  background-size: cover;
  background-position: center;
  overflow: hidden;
  padding: 0;
}
.hero-shade {
  background: linear-gradient(90deg, rgba(0, 0, 0, 0.85) 0%, rgba(0, 0, 0, 0.6) 60%, rgba(0, 0, 0, 0.35) 100%);
  color: #fff;
  min-height: 300px;
}
.hero-poster {
  width: 200px;
  aspect-ratio: 2 / 3;
  object-fit: cover;
  border-radius: 0.6rem;
  box-shadow: 0 6px 24px rgba(0, 0, 0, 0.5);
}
.overview {
  max-width: 70ch;
}
.episodes {
  display: grid;
  gap: 0.75rem;
}
.episode {
  display: flex;
  gap: 0.9rem;
  align-items: flex-start;
  padding: 0.6rem;
  color: var(--bs-body-color);
  text-decoration: none;
}
.episode:hover {
  background: var(--bs-tertiary-bg);
}
.episode-thumb {
  position: relative;
  width: 180px;
  flex: 0 0 auto;
  aspect-ratio: 16 / 9;
  border-radius: 0.4rem;
  overflow: hidden;
  background: var(--bs-tertiary-bg);
  display: flex;
  align-items: center;
  justify-content: center;
  color: var(--bs-secondary-color);
}
.episode-thumb img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}
.progress-line {
  position: absolute;
  left: 0;
  right: 0;
  bottom: 0;
  height: 4px;
  background: rgba(0, 0, 0, 0.45);
}
.progress-line > div {
  height: 100%;
  background: var(--bs-primary);
}
.episode-overview {
  display: -webkit-box;
  -webkit-line-clamp: 2;
  line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}
.min-w-0 {
  min-width: 0;
}
@media (max-width: 575px) {
  .episode-thumb {
    width: 120px;
  }
}
</style>
