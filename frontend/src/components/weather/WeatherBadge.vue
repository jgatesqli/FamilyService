<script setup>
import { computed } from 'vue'
import WeatherIcon from './WeatherIcon.vue'
import { useWeather } from '@/stores/weather'
import { formatTemp } from '@/utils/weatherIcons'
import { timeAgo } from '@/utils/format'

// Current conditions for the top bar. Hidden until a location is configured.
const weather = useWeather()

const title = computed(() => {
  const c = weather.current
  if (!c) return ''
  let text = `${c.description}, feels like ${formatTemp(c.apparentTemperature)}`
  if (weather.data?.locationName) text += ` · ${weather.data.locationName}`
  if (weather.isStale) text += ` (as of ${timeAgo(weather.data.fetchedAtUtc)})`
  return text
})
</script>

<template>
  <RouterLink
    v-if="weather.hasForecast && weather.current"
    :to="{ name: 'calendar' }"
    class="weather-badge align-items-center gap-2 text-decoration-none text-body"
    :class="{ stale: weather.isStale }"
    :title="title"
  >
    <WeatherIcon :code="weather.current.weatherCode" :is-day="weather.current.isDay" class="fs-3" />
    <span class="fs-4 fw-light">{{ formatTemp(weather.current.temperature) }}</span>
    <i v-if="weather.isStale" class="fa-solid fa-clock-rotate-left small text-warning" />
  </RouterLink>
  <span v-else />
</template>

<style scoped>
.weather-badge {
  display: inline-flex;
}
.weather-badge.stale {
  opacity: 0.6;
}
</style>
