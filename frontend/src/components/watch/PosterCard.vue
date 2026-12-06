<script setup>
import { computed, ref } from 'vue'

// A movie, show or episode. Movies and shows open their detail page; episodes start playing (resuming).
const props = defineProps({
  item: { type: Object, required: true },
  wide: { type: Boolean, default: false },
})

const failed = ref(false)
const image = computed(() => (props.wide ? props.item.backdropUrl || props.item.posterUrl : props.item.posterUrl))

const to = computed(() =>
  props.item.type === 'Episode'
    ? { name: 'watch-play', params: { id: props.item.id }, query: props.item.resumeTicks ? { resume: 1 } : {} }
    : { name: 'watch-item', params: { id: props.item.id } },
)

const subtitle = computed(() => {
  const i = props.item
  if (i.type === 'Episode') return `${i.seriesName} · S${i.season}:E${i.episode}`
  return [i.year, i.rating].filter(Boolean).join(' · ')
})

const icon = computed(() => (props.item.type === 'Series' || props.item.type === 'Episode' ? 'fa-tv' : 'fa-film'))
</script>

<template>
  <RouterLink :to="to" class="poster" :class="{ wide }">
    <div class="poster-image">
      <img v-if="image && !failed" :src="image" :alt="item.name" loading="lazy" @error="failed = true" />
      <div v-else class="poster-fallback"><i class="fa-solid" :class="icon" /></div>
      <i v-if="item.played" class="fa-solid fa-circle-check played" title="Watched" />
      <div v-if="item.playedPercent > 0 && !item.played" class="progress-line">
        <div :style="{ width: `${Math.min(100, item.playedPercent)}%` }" />
      </div>
    </div>
    <div class="poster-title text-truncate">{{ item.name }}</div>
    <div class="small text-body-secondary text-truncate">{{ subtitle }}&nbsp;</div>
  </RouterLink>
</template>

<style scoped>
.poster {
  display: block;
  width: 150px;
  flex: 0 0 auto;
  color: var(--bs-body-color);
  text-decoration: none;
}
.poster.wide {
  width: 260px;
}
.poster-image {
  position: relative;
  aspect-ratio: 2 / 3;
  border-radius: 0.6rem;
  overflow: hidden;
  background: var(--bs-tertiary-bg);
  border: 2px solid var(--fo-ink);
}
.wide .poster-image {
  aspect-ratio: 16 / 9;
}
.poster-image img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  transition: transform 0.2s ease;
}
.poster:hover img {
  transform: scale(1.04);
}
.poster-fallback {
  display: flex;
  height: 100%;
  align-items: center;
  justify-content: center;
  font-size: 2.5rem;
  color: var(--bs-secondary-color);
}
.played {
  position: absolute;
  top: 0.4rem;
  right: 0.4rem;
  color: var(--bs-success);
  background: var(--bs-body-bg);
  border-radius: 50%;
  font-size: 1.2rem;
}
.progress-line {
  position: absolute;
  left: 0;
  right: 0;
  bottom: 0;
  height: 5px;
  background: rgba(0, 0, 0, 0.45);
}
.progress-line > div {
  height: 100%;
  background: var(--bs-primary);
}
.poster-title {
  margin-top: 0.35rem;
  font-weight: 600;
}
</style>
