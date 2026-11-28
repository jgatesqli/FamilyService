<script setup>
import { computed } from 'vue'
import WeatherIcon from './WeatherIcon.vue'
import { useWeather } from '@/stores/weather'
import { formatTemp } from '@/utils/weatherIcons'

// Compact daily forecast (icon + high/low) for calendar day headers/cells. Renders nothing when
// there is no forecast for the date (e.g. beyond 16 days).
const props = defineProps({
  date: { type: String, required: true }, // "YYYY-MM-DD"
  showPrecip: { type: Boolean, default: false },
})

const weather = useWeather()
const day = computed(() => weather.day(props.date))
</script>

<template>
  <span v-if="day" class="weather-day-chip" :title="`${day.description}, high ${formatTemp(day.high)} / low ${formatTemp(day.low)}`">
    <WeatherIcon :code="day.weatherCode" />
    <span class="fw-semibold">{{ formatTemp(day.high) }}</span>
    <span class="text-body-secondary">{{ formatTemp(day.low) }}</span>
    <span v-if="showPrecip && day.precipitationProbability" class="text-primary">
      <i class="fa-solid fa-droplet" />{{ day.precipitationProbability }}%
    </span>
  </span>
</template>

<style scoped>
.weather-day-chip {
  display: inline-flex;
  align-items: center;
  gap: 0.25rem;
  font-size: 0.8rem;
  font-weight: normal;
  white-space: nowrap;
}
</style>
