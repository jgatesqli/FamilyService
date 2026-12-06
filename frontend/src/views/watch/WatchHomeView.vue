<script setup>
import { computed, onMounted, onUnmounted, ref, watch as watchRef } from 'vue'
import WatchGate from '@/components/watch/WatchGate.vue'
import MediaRow from '@/components/watch/MediaRow.vue'
import PosterCard from '@/components/watch/PosterCard.vue'
import ChannelCard from '@/components/watch/ChannelCard.vue'
import { watchApi } from '@/api/watch'
import { useWatch } from '@/stores/watch'
import { useSession } from '@/stores/session'

// Watch home: continue watching, live channels, next episodes and what's new in the libraries.
const watch = useWatch()
const session = useSession()
const home = ref(null)
const error = ref('')

async function load() {
  if (!watch.ready) return
  error.value = ''
  try {
    home.value = await watchApi.home()
  } catch (e) {
    error.value = e.message
  }
}
watchRef(() => watch.ready, load, { immediate: true })
// Reload when someone logs in or out: everyone has their own history and limits.
watchRef(() => session.user?.id, load)

const now = ref(new Date())
let clock
onMounted(() => (clock = setInterval(() => (now.value = new Date()), 30000)))
onUnmounted(() => clearInterval(clock))

const empty = computed(
  () => home.value && !home.value.resume.length && !home.value.nextUp.length && !home.value.latestMovies.length && !home.value.latestShows.length,
)
const who = computed(() => session.user?.name || 'Family')
</script>

<template>
  <WatchGate>
    <div v-if="error" class="alert alert-danger">{{ error }}</div>
    <div v-else-if="!home" class="text-center text-body-secondary py-5"><i class="fa-solid fa-spinner fa-spin fa-2x" /></div>
    <template v-else>
      <p class="text-body-secondary mb-3"><i class="fa-solid fa-user me-1" /> Watching as <strong>{{ who }}</strong></p>

      <MediaRow v-if="home.resume.length" title="Continue watching" icon="fa-circle-play">
        <PosterCard v-for="item in home.resume" :key="item.id" :item="item" wide />
      </MediaRow>

      <MediaRow v-if="home.liveNow.length" title="Live TV" icon="fa-tower-broadcast" :to="{ name: 'watch-live' }">
        <ChannelCard v-for="c in home.liveNow" :key="c.id" :channel="c" :now="now" />
      </MediaRow>

      <MediaRow v-if="home.nextUp.length" title="Next episodes" icon="fa-forward">
        <PosterCard v-for="item in home.nextUp" :key="item.id" :item="item" wide />
      </MediaRow>

      <MediaRow v-if="home.latestMovies.length" title="New movies" icon="fa-film" :to="{ name: 'watch-movies' }">
        <PosterCard v-for="item in home.latestMovies" :key="item.id" :item="item" />
      </MediaRow>

      <MediaRow v-if="home.latestShows.length" title="New shows" icon="fa-tv" :to="{ name: 'watch-shows' }">
        <PosterCard v-for="item in home.latestShows" :key="item.id" :item="item" />
      </MediaRow>

      <div v-if="empty" class="fo-card p-4 text-center">
        <i class="fa-solid fa-film fa-2x text-primary mb-2" />
        <h2 class="h5">Your movie and show libraries are empty</h2>
        <p class="text-body-secondary mb-3">
          Add free classic movies from the Internet Archive, or copy your own files into the server's media folder (see docs/watch.md).
        </p>
        <RouterLink :to="{ name: 'watch-free' }" class="btn btn-primary"><i class="fa-solid fa-landmark me-2" />Browse free classics</RouterLink>
      </div>

      <div v-if="!home.liveTvAllowed" class="text-body-secondary small mt-2">
        <i class="fa-solid fa-lock me-1" /> Live TV is turned off for {{ who }}. A parent can turn it on in Watch settings.
      </div>
    </template>
  </WatchGate>
</template>
