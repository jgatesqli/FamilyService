<script setup>
import { computed, ref } from 'vue'

// A live TV channel with what's on now (when the TV guide knows). Tapping it starts the channel.
const props = defineProps({
  channel: { type: Object, required: true },
  now: { type: Date, default: () => new Date() },
})

const failed = ref(false)

const program = computed(() => props.channel.now)
const progress = computed(() => {
  const p = program.value
  if (!p?.startUtc || !p?.endUtc) return null
  const start = new Date(p.startUtc).getTime()
  const end = new Date(p.endUtc).getTime()
  return Math.max(0, Math.min(100, ((props.now.getTime() - start) / (end - start)) * 100))
})
const until = computed(() =>
  program.value?.endUtc ? `until ${new Date(program.value.endUtc).toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' })}` : '',
)
</script>

<template>
  <RouterLink :to="{ name: 'watch-play', params: { id: channel.id } }" class="channel fo-card">
    <div class="logo">
      <img v-if="channel.logoUrl && !failed" :src="channel.logoUrl" :alt="channel.name" loading="lazy" @error="failed = true" />
      <i v-else class="fa-solid fa-tower-broadcast" />
    </div>
    <div class="min-w-0 flex-grow-1">
      <div class="fw-semibold text-truncate">
        <span v-if="channel.number" class="text-body-secondary me-1">{{ channel.number }}</span>{{ channel.name }}
      </div>
      <div class="small text-truncate" :class="program ? '' : 'text-body-secondary'">
        {{ program?.name || 'Live' }} <span v-if="until" class="text-body-secondary">· {{ until }}</span>
      </div>
      <div v-if="progress !== null" class="progress mt-1" style="height: 4px">
        <div class="progress-bar" :style="{ width: `${progress}%` }" />
      </div>
    </div>
  </RouterLink>
</template>

<style scoped>
.channel {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  padding: 0.6rem 0.75rem;
  width: 300px;
  flex: 0 0 auto;
  color: var(--bs-body-color);
  text-decoration: none;
}
.channel:hover {
  background: var(--bs-tertiary-bg);
}
.logo {
  width: 64px;
  height: 48px;
  flex: 0 0 auto;
  display: flex;
  align-items: center;
  justify-content: center;
  border-radius: 0.4rem;
  background: #fff;
  color: var(--bs-secondary);
  font-size: 1.4rem;
  overflow: hidden;
}
.logo img {
  max-width: 100%;
  max-height: 100%;
  object-fit: contain;
}
.min-w-0 {
  min-width: 0;
}
</style>
