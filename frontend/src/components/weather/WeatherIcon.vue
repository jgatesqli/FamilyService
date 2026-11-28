<script setup>
import { computed } from 'vue'
import { weatherIcon } from '@/utils/weatherIcons'

const props = defineProps({
  code: { type: Number, default: 0 },
  isDay: { type: Boolean, default: true },
  // Use the icon's natural color (sun = amber, rain = blue, ...). Off = inherit text color.
  colored: { type: Boolean, default: true },
})

const info = computed(() => weatherIcon(props.code, props.isDay))
</script>

<template>
  <i class="fa-solid" :class="info.icon" :style="colored ? { color: info.color } : null" :title="info.label" aria-hidden="true" />
</template>
