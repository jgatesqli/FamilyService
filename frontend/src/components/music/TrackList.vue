<script setup>
import { ref } from 'vue'
import { usePlayer } from '@/stores/player'
import { formatDuration } from './format'

// A list of tracks. Tapping a track plays the whole list from there; the menu adds one to the queue instead.
// `items` are player queue items (see stores/player.js); `numbers` shows track numbers instead of artwork.
const props = defineProps({
  items: { type: Array, required: true },
  numbers: { type: Array, default: null },
  showAlbum: { type: Boolean, default: false },
})

const player = usePlayer()
const menuFor = ref(null)

function queue(item, next) {
  player.enqueue([item], next)
  menuFor.value = null
}

const isCurrent = (item) => player.current && player.current.kind === item.kind && player.current.id === item.id

function play(i) {
  if (isCurrent(props.items[i])) return player.toggle()
  player.playList(props.items, i)
}
</script>

<template>
  <ol class="track-list list-unstyled mb-0">
    <li v-for="(item, i) in items" :key="`${item.id}-${i}`" class="track" :class="{ current: isCurrent(item) }">
      <button type="button" class="track-main" @click="play(i)">
        <span class="track-lead">
          <i v-if="isCurrent(item) && player.playing" class="fa-solid fa-volume-high text-primary" />
          <template v-else-if="numbers">{{ numbers[i] ?? '' }}</template>
          <img v-else-if="item.imageUrl" :src="item.imageUrl" alt="" loading="lazy" class="track-art" />
          <i v-else class="fa-solid fa-music text-body-secondary" />
        </span>
        <span class="min-w-0 flex-grow-1 text-start">
          <span class="d-block text-truncate fw-semibold">{{ item.title }}</span>
          <span class="d-block small text-body-secondary text-truncate">
            {{ [item.artist, showAlbum ? item.album : null].filter(Boolean).join(' · ') }}
          </span>
        </span>
        <span class="small text-body-secondary">{{ item.duration ? formatDuration(item.duration) : '' }}</span>
      </button>
      <div class="position-relative">
        <button type="button" class="btn btn-link text-body-secondary px-2" aria-label="More" @click="menuFor = menuFor === i ? null : i">
          <i class="fa-solid fa-ellipsis-vertical" />
        </button>
        <div v-if="menuFor === i" class="dropdown-menu dropdown-menu-end show track-menu shadow">
          <button type="button" class="dropdown-item py-2" @click="queue(item, true)"><i class="fa-solid fa-turn-down fa-fw me-2" />Play next</button>
          <button type="button" class="dropdown-item py-2" @click="queue(item, false)"><i class="fa-solid fa-list fa-fw me-2" />Add to queue</button>
        </div>
      </div>
    </li>
  </ol>
  <div v-if="menuFor !== null" class="menu-catcher" @click="menuFor = null" />
</template>

<style scoped>
.track {
  display: flex;
  align-items: center;
  border-radius: 0.5rem;
}
.track:hover {
  background: var(--bs-tertiary-bg);
}
.track.current {
  background: var(--bs-primary-bg-subtle);
}
.track-main {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  flex: 1 1 auto;
  min-width: 0;
  padding: 0.55rem 0.5rem;
  background: none;
  border: 0;
  color: var(--bs-body-color);
}
.track-lead {
  width: 40px;
  flex: 0 0 auto;
  text-align: center;
  color: var(--bs-secondary-color);
}
.track-art {
  width: 40px;
  height: 40px;
  object-fit: cover;
  border-radius: 0.3rem;
}
.track-menu {
  position: absolute;
  right: 0;
  top: 100%;
  z-index: 1035;
  min-width: 180px;
}
.menu-catcher {
  position: fixed;
  inset: 0;
  z-index: 1032;
}
.min-w-0 {
  min-width: 0;
}
</style>
