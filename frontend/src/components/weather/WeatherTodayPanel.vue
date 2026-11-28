<script setup>
import { computed } from 'vue'
import WeatherIcon from './WeatherIcon.vue'
import { useWeather } from '@/stores/weather'
import { formatTemp } from '@/utils/weatherIcons'
import { timeAgo, toDateString } from '@/utils/format'

// Current conditions, today's high/low/precipitation and an hourly strip. Reused on the dashboard.
const props = defineProps({
  // "YYYY-MM-DD"; defaults to today. For other days only the daily summary and hours are shown.
  date: { type: String, default: null },
  hours: { type: Number, default: 12 },
})

const weather = useWeather()
const dateKey = computed(() => props.date || toDateString(new Date()))
const isToday = computed(() => dateKey.value === toDateString(new Date()))
const day = computed(() => weather.day(dateKey.value))

const hourly = computed(() => {
  const list = weather.data?.hourly || []
  if (isToday.value) {
    const nowHour = new Date()
    nowHour.setMinutes(0, 0, 0)
    return list.filter((h) => new Date(h.time) >= nowHour).slice(0, props.hours)
  }
  return list.filter((h) => h.time.startsWith(dateKey.value)).filter((_, i) => i % 2 === 0).slice(0, props.hours)
})

function hourLabel(time) {
  return new Date(time).toLocaleTimeString(undefined, { hour: 'numeric' })
}
</script>

<template>
  <div class="weather-today">
    <div v-if="weather.status === 'not-configured'" class="text-body-secondary small">
      <i class="fa-solid fa-location-dot me-1" />Set the household location in Settings to see the weather.
    </div>
    <div v-else-if="!weather.hasForecast" class="text-body-secondary small">
      <i class="fa-solid fa-cloud me-1" />Weather is unavailable right now.
    </div>
    <template v-else>
      <div class="d-flex align-items-center gap-3 flex-wrap">
        <template v-if="isToday && weather.current">
          <WeatherIcon :code="weather.current.weatherCode" :is-day="weather.current.isDay" class="display-5" />
          <div>
            <div class="display-6 lh-1">{{ formatTemp(weather.current.temperature) }}</div>
            <div class="small text-body-secondary">{{ weather.current.description }} · feels {{ formatTemp(weather.current.apparentTemperature) }}</div>
          </div>
        </template>
        <template v-else-if="day">
          <WeatherIcon :code="day.weatherCode" class="display-6" />
          <div class="fw-semibold">{{ day.description }}</div>
        </template>
        <div v-if="day" class="ms-auto text-end small">
          <div>
            <span class="fw-semibold">H {{ formatTemp(day.high) }}</span>
            <span class="text-body-secondary ms-2">L {{ formatTemp(day.low) }}</span>
          </div>
          <div v-if="day.precipitationProbability !== null" class="text-primary">
            <i class="fa-solid fa-droplet me-1" />{{ day.precipitationProbability }}%
          </div>
        </div>
      </div>

      <div v-if="hourly.length" class="hourly d-flex gap-2 mt-3 pb-1">
        <div v-for="h in hourly" :key="h.time" class="hour text-center">
          <div class="small text-body-secondary">{{ hourLabel(h.time) }}</div>
          <WeatherIcon :code="h.weatherCode" :is-day="h.isDay" class="fs-5 my-1" />
          <div class="fw-semibold">{{ formatTemp(h.temperature) }}</div>
          <div class="precip small" :class="h.precipitationProbability >= 30 ? 'text-primary' : 'text-body-tertiary'">
            {{ h.precipitationProbability ?? 0 }}%
          </div>
        </div>
      </div>

      <div v-if="weather.isStale" class="small text-warning mt-2">
        <i class="fa-solid fa-clock-rotate-left me-1" />Forecast from {{ timeAgo(weather.data.fetchedAtUtc) }} — waiting for an internet connection.
      </div>
    </template>
  </div>
</template>

<style scoped>
.hourly {
  overflow-x: auto;
  scrollbar-width: thin;
}
.hour {
  min-width: 52px;
  padding: 0.35rem 0.25rem;
  border-radius: var(--fo-sketch-radius);
  background: var(--bs-tertiary-bg);
}
</style>
