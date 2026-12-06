<script setup>
import { computed, ref, watch as watchRef } from 'vue'
import WatchGate from '@/components/watch/WatchGate.vue'
import TrackList from '@/components/music/TrackList.vue'
import { formatDuration, libraryItems } from '@/components/music/format'
import { musicApi } from '@/api/music'
import { usePlayer } from '@/stores/player'
import { useWatch } from '@/stores/watch'

// An album from your library: artwork, Play / Shuffle, and the track list (grouped by disc when there are several).
const props = defineProps({ id: { type: String, required: true } })

const watch = useWatch()
const player = usePlayer()
const detail = ref(null)
const error = ref('')
const failed = ref(false)

watchRef(
  [() => watch.ready, () => props.id],
  async () => {
    if (!watch.ready) return
    detail.value = null
    error.value = ''
    try {
      detail.value = await musicApi.album(props.id)
    } catch (e) {
      error.value = e.message
    }
  },
  { immediate: true },
)

const items = computed(() => libraryItems(detail.value?.tracks || []))
const numbers = computed(() => {
  const tracks = detail.value?.tracks || []
  const discs = new Set(tracks.map((t) => t.disc ?? 1))
  return tracks.map((t) => (discs.size > 1 ? `${t.disc ?? 1}.${t.track ?? ''}` : t.track))
})
const length = computed(() => (detail.value?.tracks || []).reduce((sum, t) => sum + (t.durationSeconds || 0), 0))
</script>

<template>
  <WatchGate app="Music">
    <div v-if="error" class="alert alert-danger">{{ error }}</div>
    <div v-else-if="!detail" class="text-center text-body-secondary py-5"><i class="fa-solid fa-spinner fa-spin fa-2x" /></div>
    <template v-else>
      <div class="d-flex flex-column flex-sm-row gap-3 gap-md-4 mb-4 align-items-sm-end">
        <div class="cover">
          <img v-if="detail.album.imageUrl && !failed" :src="detail.album.imageUrl" :alt="detail.album.name" @error="failed = true" />
          <i v-else class="fa-solid fa-compact-disc" />
        </div>
        <div class="min-w-0">
          <div class="small text-body-secondary text-uppercase fw-semibold">Album</div>
          <h1 class="h2 mb-1">{{ detail.album.name }}</h1>
          <div class="mb-3 text-body-secondary">
            <RouterLink v-if="detail.album.artistId" :to="{ name: 'music-artist', params: { id: detail.album.artistId } }">{{ detail.album.artist }}</RouterLink>
            <span v-else>{{ detail.album.artist }}</span>
            <span v-if="detail.album.year"> · {{ detail.album.year }}</span>
            · {{ detail.tracks.length }} tracks · {{ formatDuration(length) }}
          </div>
          <div class="d-flex flex-wrap gap-2">
            <button type="button" class="btn btn-primary btn-lg" :disabled="!items.length" @click="player.playList(items)">
              <i class="fa-solid fa-play me-2" />Play
            </button>
            <button type="button" class="btn btn-outline-primary btn-lg" :disabled="!items.length" @click="player.playShuffled(items)">
              <i class="fa-solid fa-shuffle me-2" />Shuffle
            </button>
            <button type="button" class="btn btn-outline-secondary btn-lg" :disabled="!items.length" title="Add to queue" @click="player.enqueue(items)">
              <i class="fa-solid fa-list" />
            </button>
          </div>
        </div>
      </div>
      <div class="fo-card p-2"><TrackList :items="items" :numbers="numbers" /></div>
    </template>
  </WatchGate>
</template>

<style scoped>
.cover {
  width: 220px;
  max-width: 60vw;
  aspect-ratio: 1;
  flex: 0 0 auto;
  border-radius: 0.6rem;
  overflow: hidden;
  border: 2px solid var(--fo-ink);
  background: var(--bs-tertiary-bg);
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 4rem;
  color: var(--bs-secondary-color);
  box-shadow: 0 6px 24px rgba(0, 0, 0, 0.2);
}
.cover img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}
.min-w-0 {
  min-width: 0;
}
</style>
