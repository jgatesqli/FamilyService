<script setup>
import { computed, ref, watch as watchRef } from 'vue'
import { usePlayer } from '@/stores/player'
import { formatDuration } from '@/components/music/format'

// Now Playing: big artwork, full controls, and the queue (tap to jump, × to remove).
const player = usePlayer()
const failed = ref(false)
watchRef(() => player.current?.key, () => (failed.value = false))

// While dragging the slider, show where it's going instead of jumping the audio on every pixel.
const dragging = ref(null)
const shownPosition = computed(() => dragging.value ?? player.position)
function release() {
  if (dragging.value !== null) player.seek(dragging.value)
  dragging.value = null
}

const repeatLabel = computed(() => ({ off: 'Repeat off', all: 'Repeat all', one: 'Repeat this track' })[player.repeat])
const upNext = computed(() => player.queue.map((item, i) => ({ item, i })).filter((x) => x.i !== player.index))
</script>

<template>
  <div v-if="!player.active" class="fo-card p-4 text-center mx-auto" style="max-width: 560px">
    <i class="fa-solid fa-music fa-2x text-primary mb-2" />
    <h1 class="h5">Nothing playing</h1>
    <p class="text-body-secondary">Pick an album, a station or some free music.</p>
    <RouterLink :to="{ name: 'music' }" class="btn btn-primary">Music home</RouterLink>
  </div>

  <div v-else class="now mx-auto">
    <div class="now-art mx-auto mb-3">
      <img v-if="player.current.imageUrl && !failed" :src="player.current.imageUrl" alt="" @error="failed = true" />
      <i v-else class="fa-solid" :class="player.isRadio ? 'fa-tower-broadcast' : 'fa-music'" />
    </div>
    <div class="text-center mb-3">
      <h1 class="h3 mb-1"><span v-if="player.isRadio" class="badge text-bg-danger me-2 align-middle fs-6">LIVE</span>{{ player.current.title }}</h1>
      <div class="text-body-secondary">{{ [player.current.artist, player.current.album].filter(Boolean).join(' · ') }}</div>
      <div v-if="player.error" class="text-danger mt-1">{{ player.error }}</div>
    </div>

    <div v-if="!player.isRadio" class="d-flex align-items-center gap-2 mb-2">
      <span class="small text-body-secondary time">{{ formatDuration(shownPosition) }}</span>
      <input
        type="range"
        class="form-range flex-grow-1"
        min="0"
        :max="player.duration || 0"
        step="1"
        :value="shownPosition"
        aria-label="Position"
        @input="dragging = Number($event.target.value)"
        @change="release"
      />
      <span class="small text-body-secondary time text-end">{{ formatDuration(player.duration) }}</span>
    </div>

    <div class="d-flex justify-content-center align-items-center gap-3 mb-4">
      <button v-if="!player.isRadio" type="button" class="btn btn-link" :class="player.shuffle ? 'text-primary' : 'text-body-secondary'" :aria-pressed="player.shuffle" title="Shuffle" @click="player.toggleShuffle()">
        <i class="fa-solid fa-shuffle fa-lg" />
      </button>
      <button v-if="!player.isRadio" type="button" class="btn btn-link text-body" :disabled="!player.hasPrevious && player.position < 4" aria-label="Previous" @click="player.previous()">
        <i class="fa-solid fa-backward-step fa-2x" />
      </button>
      <button type="button" class="btn btn-primary rounded-circle big-play" :aria-label="player.playing ? 'Pause' : 'Play'" @click="player.toggle()">
        <i class="fa-solid fa-2x" :class="player.loading && player.playing ? 'fa-spinner fa-spin' : player.playing ? 'fa-pause' : 'fa-play'" />
      </button>
      <button v-if="!player.isRadio" type="button" class="btn btn-link text-body" :disabled="!player.hasNext" aria-label="Next" @click="player.next()">
        <i class="fa-solid fa-forward-step fa-2x" />
      </button>
      <button v-if="!player.isRadio" type="button" class="btn btn-link position-relative" :class="player.repeat === 'off' ? 'text-body-secondary' : 'text-primary'" :title="repeatLabel" :aria-label="repeatLabel" @click="player.cycleRepeat()">
        <i class="fa-solid fa-repeat fa-lg" />
        <span v-if="player.repeat === 'one'" class="repeat-one">1</span>
      </button>
    </div>

    <div class="text-center mb-4">
      <button type="button" class="btn btn-outline-secondary btn-sm" @click="player.close()"><i class="fa-solid fa-stop me-1" />Stop &amp; close</button>
    </div>

    <section v-if="upNext.length" class="fo-card p-2">
      <div class="fo-section-title px-2 pt-1">Queue</div>
      <ol class="list-unstyled mb-0">
        <li v-for="{ item, i } in upNext" :key="item.key" class="queue-row" :class="{ played: i < player.index }">
          <button type="button" class="queue-main" @click="player.jump(i)">
            <span class="min-w-0 text-start">
              <span class="d-block text-truncate fw-semibold">{{ item.title }}</span>
              <span class="d-block small text-body-secondary text-truncate">{{ item.artist }}</span>
            </span>
            <span class="small text-body-secondary ms-auto">{{ item.duration ? formatDuration(item.duration) : '' }}</span>
          </button>
          <button type="button" class="btn btn-link text-body-secondary px-2" aria-label="Remove from queue" @click="player.remove(i)">
            <i class="fa-solid fa-xmark" />
          </button>
        </li>
      </ol>
    </section>
  </div>
</template>

<style scoped>
.now {
  max-width: 560px;
}
.now-art {
  width: min(360px, 80vw);
  aspect-ratio: 1;
  border-radius: 0.8rem;
  overflow: hidden;
  border: 2px solid var(--fo-ink);
  background: var(--bs-tertiary-bg);
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 5rem;
  color: var(--bs-secondary-color);
  box-shadow: 0 10px 30px rgba(0, 0, 0, 0.25);
}
.now-art img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}
.time {
  width: 3.5rem;
}
.big-play {
  width: 76px;
  height: 76px;
}
.repeat-one {
  position: absolute;
  top: 0.15rem;
  right: 0.2rem;
  font-size: 0.6rem;
  font-weight: 700;
}
.queue-row {
  display: flex;
  align-items: center;
  border-radius: 0.5rem;
}
.queue-row:hover {
  background: var(--bs-tertiary-bg);
}
.queue-row.played {
  opacity: 0.55;
}
.queue-main {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  flex: 1 1 auto;
  min-width: 0;
  padding: 0.5rem;
  background: none;
  border: 0;
  color: var(--bs-body-color);
}
.min-w-0 {
  min-width: 0;
}
</style>
