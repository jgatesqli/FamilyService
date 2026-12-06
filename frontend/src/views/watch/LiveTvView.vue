<script setup>
import { computed, onMounted, onUnmounted, ref, watch as watchRef } from 'vue'
import WatchGate from '@/components/watch/WatchGate.vue'
import ChannelCard from '@/components/watch/ChannelCard.vue'
import { watchApi } from '@/api/watch'
import { useWatch } from '@/stores/watch'

// All live channels, with a quick filter. Channels come from the free channel lists in Watch settings.
const watch = useWatch()
const channels = ref(null)
const error = ref('')
const filter = ref('')

async function load() {
  if (!watch.ready) return
  error.value = ''
  try {
    channels.value = await watchApi.live()
  } catch (e) {
    error.value = e.message
  }
}
watchRef(() => watch.ready, load, { immediate: true })

const now = ref(new Date())
let clock
onMounted(() => (clock = setInterval(() => (now.value = new Date()), 30000)))
onUnmounted(() => clearInterval(clock))

const shown = computed(() => {
  const q = filter.value.trim().toLowerCase()
  const list = channels.value || []
  return q ? list.filter((c) => c.name.toLowerCase().includes(q) || c.now?.name?.toLowerCase().includes(q)) : list
})
</script>

<template>
  <WatchGate>
    <div class="d-flex flex-wrap gap-2 align-items-center mb-3">
      <input v-model="filter" type="search" class="form-control form-control-lg flex-grow-1" placeholder="Find a channel or show…" style="max-width: 420px" />
      <span v-if="channels" class="text-body-secondary">{{ shown.length }} of {{ channels.length }} channels</span>
    </div>

    <div v-if="error" class="alert alert-warning">{{ error }}</div>
    <div v-else-if="!channels" class="text-center text-body-secondary py-5"><i class="fa-solid fa-spinner fa-spin fa-2x" /></div>
    <div v-else-if="!channels.length" class="fo-card p-4 text-center">
      <i class="fa-solid fa-tower-broadcast fa-2x text-primary mb-2" />
      <h2 class="h5">No channels yet</h2>
      <p class="text-body-secondary mb-0">
        Channels appear a few minutes after the server is set up or the channel lists change. A parent can refresh them in Watch settings.
      </p>
    </div>
    <div v-else class="channel-grid">
      <ChannelCard v-for="c in shown" :key="c.id" :channel="c" :now="now" />
    </div>

    <p class="small text-body-secondary mt-3 mb-0">
      Channels are free streams their owners make public, listed by <a href="https://github.com/iptv-org/iptv" target="_blank" rel="noopener">iptv-org</a>.
      Some may be offline or only work in their home country.
    </p>
  </WatchGate>
</template>

<style scoped>
.channel-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(280px, 1fr));
  gap: 0.75rem;
}
.channel-grid > :deep(.channel) {
  width: auto;
}
</style>
