<script setup>
import { ref, watch as watchRef } from 'vue'
import WatchGate from '@/components/watch/WatchGate.vue'
import AlbumCard from '@/components/music/AlbumCard.vue'
import { libraryItems } from '@/components/music/format'
import { musicApi } from '@/api/music'
import { usePlayer } from '@/stores/player'
import { useWatch } from '@/stores/watch'

// An artist in your library: their albums, newest first, and a shuffle of all their songs.
const props = defineProps({ id: { type: String, required: true } })

const watch = useWatch()
const player = usePlayer()
const detail = ref(null)
const error = ref('')
const busy = ref(false)

watchRef(
  [() => watch.ready, () => props.id],
  async () => {
    if (!watch.ready) return
    detail.value = null
    error.value = ''
    try {
      detail.value = await musicApi.artist(props.id)
    } catch (e) {
      error.value = e.message
    }
  },
  { immediate: true },
)

async function shuffle() {
  busy.value = true
  try {
    const tracks = await musicApi.shuffle({ artistId: props.id })
    if (tracks.length) await player.playList(libraryItems(tracks))
  } catch (e) {
    error.value = e.message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <WatchGate app="Music">
    <div v-if="error" class="alert alert-danger">{{ error }}</div>
    <div v-else-if="!detail" class="text-center text-body-secondary py-5"><i class="fa-solid fa-spinner fa-spin fa-2x" /></div>
    <template v-else>
      <div class="d-flex flex-wrap align-items-center gap-3 mb-4">
        <img v-if="detail.artist.imageUrl" :src="detail.artist.imageUrl" :alt="detail.artist.name" class="artist-photo" />
        <div class="flex-grow-1">
          <div class="small text-body-secondary text-uppercase fw-semibold">Artist</div>
          <h1 class="h2 mb-0">{{ detail.artist.name }}</h1>
          <div class="text-body-secondary">{{ detail.albums.length }} album{{ detail.albums.length === 1 ? '' : 's' }}</div>
        </div>
        <button type="button" class="btn btn-primary btn-lg" :disabled="busy" @click="shuffle">
          <i class="fa-solid me-2" :class="busy ? 'fa-spinner fa-spin' : 'fa-shuffle'" />Shuffle
        </button>
      </div>
      <div class="album-grid">
        <AlbumCard
          v-for="a in detail.albums"
          :key="a.id"
          :to="{ name: 'music-album', params: { id: a.id } }"
          :title="a.name"
          :subtitle="a.year ? String(a.year) : ''"
          :image-url="a.imageUrl"
        />
      </div>
    </template>
  </WatchGate>
</template>

<style scoped>
.artist-photo {
  width: 110px;
  height: 110px;
  border-radius: 50%;
  object-fit: cover;
  border: 2px solid var(--fo-ink);
}
.album-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(150px, 1fr));
  gap: 1rem;
}
.album-grid > :deep(.album-card) {
  width: auto;
}
</style>
