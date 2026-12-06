<script setup>
import { onMounted } from 'vue'
import { useWatch } from '@/stores/watch'
import { useRealtime } from '@/composables/useRealtime'

// Shows its content only once the media server (Jellyfin, shared by the TV and Music apps) is ready; otherwise
// explains what's going on. `app` names the app in the "isn't turned on" message.
const props = defineProps({ app: { type: String, default: 'TV' } })

const watch = useWatch()
onMounted(() => watch.load())
useRealtime(['watch'], () => watch.load())

const messages = {
  Disabled: {
    icon: 'fa-power-off',
    title: `${props.app} isn't turned on`,
    text: 'An administrator turns it on by adding watch to COMPOSE_PROFILES in the server\'s .env file and running "docker compose up -d". See docs/watch.md.',
  },
  NotRunning: {
    icon: 'fa-plug-circle-xmark',
    title: "The media server isn't running",
    text: 'It may still be starting (the first start downloads it, which takes a few minutes). If this stays, check that "watch" is in COMPOSE_PROFILES and run "docker compose up -d".',
  },
  SettingUp: { icon: 'fa-gears', title: 'Setting things up…', text: 'The app is setting up the media server. This takes a minute the first time.' },
  Unknown: { icon: 'fa-gears', title: 'Checking the media server…', text: '' },
  NeedsReset: { icon: 'fa-triangle-exclamation', title: 'The media server needs a reset', text: '' },
  Error: { icon: 'fa-triangle-exclamation', title: 'Something went wrong', text: '' },
}
</script>

<template>
  <slot v-if="watch.ready" />
  <div v-else-if="!watch.status" class="text-center text-body-secondary py-5"><i class="fa-solid fa-spinner fa-spin fa-2x" /></div>
  <div v-else class="fo-card mx-auto gate">
    <h1 class="h4">
      <i class="fa-solid text-primary me-2" :class="[messages[watch.status.state]?.icon || 'fa-tv', { 'fa-spin': watch.status.state === 'SettingUp' }]" />
      {{ messages[watch.status.state]?.title || 'TV' }}
    </h1>
    <p>{{ watch.status.message || messages[watch.status.state]?.text }}</p>
    <button type="button" class="btn btn-primary" :disabled="watch.loading" @click="watch.load()">
      <i class="fa-solid fa-rotate me-2" />Check again
    </button>
  </div>
</template>

<style scoped>
.gate {
  max-width: 640px;
}
</style>
