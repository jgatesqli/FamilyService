<script setup>
import { computed, ref } from 'vue'
import { usePlayer } from '@/stores/player'
import { useSession } from '@/stores/session'

// A radio station: tap to play; the star saves it to the family's favorites (needs someone logged in).
const props = defineProps({ station: { type: Object, required: true } })
const emit = defineEmits(['favorite'])

const player = usePlayer()
const session = useSession()
const failed = ref(false)

const isCurrent = computed(() => player.isRadio && player.current?.id === props.station.uuid)
const details = computed(() => [props.station.countryCode, props.station.codec, props.station.bitrate ? `${props.station.bitrate} kbps` : null].filter(Boolean).join(' · '))

function play() {
  if (isCurrent.value) player.toggle()
  else player.playStation(props.station)
}
</script>

<template>
  <div class="station fo-card" :class="{ current: isCurrent }">
    <button type="button" class="station-main" @click="play">
      <span class="station-logo">
        <img v-if="station.iconUrl && !failed" :src="station.iconUrl" :alt="station.name" loading="lazy" @error="failed = true" />
        <i v-else class="fa-solid fa-tower-broadcast" />
        <span v-if="isCurrent" class="station-playing"><i class="fa-solid" :class="player.playing ? 'fa-volume-high' : 'fa-pause'" /></span>
      </span>
      <span class="min-w-0 flex-grow-1 text-start">
        <span class="d-block fw-semibold text-truncate">{{ station.name }}</span>
        <span class="d-block small text-body-secondary text-truncate">{{ station.tags.join(', ') || ' ' }}</span>
        <span class="d-block small text-body-secondary">{{ details || ' ' }}</span>
      </span>
    </button>
    <button
      v-if="session.isLoggedIn"
      type="button"
      class="btn btn-link px-2"
      :class="station.isFavorite ? 'text-warning' : 'text-body-secondary'"
      :aria-label="station.isFavorite ? 'Remove from favorites' : 'Add to favorites'"
      :title="station.isFavorite ? 'Remove from favorites' : 'Add to favorites'"
      @click="emit('favorite', station)"
    >
      <i class="fa-star" :class="station.isFavorite ? 'fa-solid' : 'fa-regular'" />
    </button>
  </div>
</template>

<style scoped>
.station {
  display: flex;
  align-items: center;
  padding: 0.25rem;
}
.station.current {
  background: var(--bs-primary-bg-subtle);
}
.station-main {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  flex: 1 1 auto;
  min-width: 0;
  padding: 0.4rem;
  background: none;
  border: 0;
  color: var(--bs-body-color);
}
.station-logo {
  position: relative;
  width: 56px;
  height: 56px;
  flex: 0 0 auto;
  display: flex;
  align-items: center;
  justify-content: center;
  border-radius: 0.5rem;
  overflow: hidden;
  background: #fff;
  color: var(--bs-secondary);
  font-size: 1.4rem;
}
.station-logo img {
  max-width: 100%;
  max-height: 100%;
  object-fit: contain;
}
.station-playing {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  background: rgba(0, 0, 0, 0.45);
  color: #fff;
  font-size: 1.1rem;
}
.min-w-0 {
  min-width: 0;
}
</style>
