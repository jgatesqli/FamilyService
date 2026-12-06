<script setup>
import { computed, onMounted, ref, watch as watchRef } from 'vue'
import WatchGate from '@/components/watch/WatchGate.vue'
import MediaRow from '@/components/watch/MediaRow.vue'
import AlbumCard from '@/components/music/AlbumCard.vue'
import StationCard from '@/components/music/StationCard.vue'
import TrackList from '@/components/music/TrackList.vue'
import { libraryItems } from '@/components/music/format'
import { musicApi } from '@/api/music'
import { usePlayer } from '@/stores/player'
import { useSession } from '@/stores/session'
import { useWatch } from '@/stores/watch'
import { useRealtime } from '@/composables/useRealtime'

// Music home: shuffle everything, new albums, what you played lately, and the family's favorite stations.
// Radio and free music work even while the media server (your own library) is down.
const watch = useWatch()
const session = useSession()
const player = usePlayer()

const home = ref(null)
const error = ref('')
const stations = ref([])
const shuffling = ref(false)

async function loadLibrary() {
  if (!watch.ready) return
  error.value = ''
  try {
    home.value = await musicApi.home()
  } catch (e) {
    error.value = e.message
  }
}
async function loadStations() {
  stations.value = await musicApi.favorites().catch(() => [])
}
watchRef(() => watch.ready, loadLibrary, { immediate: true })
watchRef(() => session.user?.id, () => (loadLibrary(), loadStations()))
onMounted(loadStations)
useRealtime(['music'], loadStations)

async function shuffleAll() {
  shuffling.value = true
  try {
    const tracks = await musicApi.shuffle()
    if (tracks.length) await player.playList(libraryItems(tracks))
  } catch (e) {
    error.value = e.message
  } finally {
    shuffling.value = false
  }
}

async function toggleFavorite(station) {
  try {
    if (station.isFavorite) await musicApi.removeFavorite(station.uuid)
    else await musicApi.addFavorite(station.uuid)
    await loadStations()
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  }
}

const recent = computed(() => libraryItems(home.value?.recentlyPlayed || []))
const who = computed(() => session.user?.name || 'Family')
</script>

<template>
  <div class="d-flex flex-wrap align-items-center gap-2 mb-3">
    <span class="text-body-secondary flex-grow-1"><i class="fa-solid fa-user me-1" /> Listening as <strong>{{ who }}</strong></span>
    <button v-if="home?.albumCount" type="button" class="btn btn-primary btn-lg" :disabled="shuffling" @click="shuffleAll">
      <i class="fa-solid me-2" :class="shuffling ? 'fa-spinner fa-spin' : 'fa-shuffle'" />Shuffle all
    </button>
  </div>

  <div v-if="error" class="alert alert-warning">{{ error }}</div>

  <MediaRow v-if="stations.length" title="Favorite stations" icon="fa-tower-broadcast" :to="{ name: 'music-radio' }">
    <StationCard v-for="s in stations" :key="s.uuid" :station="s" class="home-station" @favorite="toggleFavorite" />
  </MediaRow>

  <WatchGate app="Music">
    <template v-if="home">
      <MediaRow v-if="home.recentAlbums.length" title="New in your library" icon="fa-compact-disc" :to="{ name: 'music-library', query: { tab: 'albums' } }">
        <AlbumCard
          v-for="a in home.recentAlbums"
          :key="a.id"
          :to="{ name: 'music-album', params: { id: a.id } }"
          :title="a.name"
          :subtitle="a.artist"
          :image-url="a.imageUrl"
        />
      </MediaRow>

      <section v-if="recent.length" class="mb-4">
        <h2 class="h5"><i class="fa-solid fa-clock-rotate-left text-primary me-2" />Played lately</h2>
        <div class="fo-card p-2"><TrackList :items="recent" show-album /></div>
      </section>

      <div v-if="!home.albumCount" class="fo-card p-4 text-center mb-4">
        <i class="fa-solid fa-compact-disc fa-2x text-primary mb-2" />
        <h2 class="h5">Your music library is empty</h2>
        <p class="text-body-secondary mb-3">
          Add free concerts and albums from the Internet Archive, or copy your own music into the server's media folder (Music). See docs/music.md.
        </p>
        <RouterLink :to="{ name: 'music-free' }" class="btn btn-primary me-2"><i class="fa-solid fa-landmark me-2" />Free music</RouterLink>
        <RouterLink :to="{ name: 'music-radio' }" class="btn btn-outline-primary"><i class="fa-solid fa-tower-broadcast me-2" />Radio</RouterLink>
      </div>
    </template>
    <div v-else-if="!error" class="text-center text-body-secondary py-4"><i class="fa-solid fa-spinner fa-spin fa-2x" /></div>
  </WatchGate>
</template>

<style scoped>
.home-station {
  width: 320px;
  flex: 0 0 auto;
}
</style>
