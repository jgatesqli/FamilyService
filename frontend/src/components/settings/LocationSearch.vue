<script setup>
import { ref } from 'vue'

// City search (Open-Meteo geocoding) with a manual latitude/longitude fallback for offline setups.
const props = defineProps({
  search: { type: Function, required: true },
  locationName: { type: String, default: null },
  latitude: { type: Number, default: null },
  longitude: { type: Number, default: null },
})
const emit = defineEmits(['update'])

const query = ref('')
const results = ref([])
const searching = ref(false)
const error = ref('')
const manual = ref(false)
const lat = ref(props.latitude)
const lon = ref(props.longitude)

async function run() {
  if (query.value.trim().length < 2) return
  searching.value = true
  error.value = ''
  try {
    results.value = await props.search(query.value)
    if (!results.value.length) error.value = 'No places found.'
  } catch (e) {
    error.value = e.message
    manual.value = true
  } finally {
    searching.value = false
  }
}

function pick(r) {
  emit('update', { locationName: r.displayName, latitude: r.latitude, longitude: r.longitude, timeZone: r.timeZone })
  results.value = []
  query.value = ''
}

function applyManual() {
  const la = Number(lat.value)
  const lo = Number(lon.value)
  if (Number.isNaN(la) || Number.isNaN(lo)) return
  emit('update', { locationName: `${la.toFixed(3)}, ${lo.toFixed(3)}`, latitude: la, longitude: lo })
}

function clear() {
  emit('update', { locationName: null, latitude: null, longitude: null })
}
</script>

<template>
  <div>
    <div v-if="locationName" class="d-flex align-items-center gap-2 mb-2">
      <i class="fa-solid fa-location-dot text-primary" />
      <span class="fw-semibold">{{ locationName }}</span>
      <button type="button" class="btn btn-sm btn-link text-danger" @click="clear">Remove</button>
    </div>
    <form class="input-group" @submit.prevent="run">
      <input v-model="query" class="form-control" placeholder="Search for your city or town" />
      <button class="btn btn-outline-primary" type="submit" :disabled="searching">
        <span v-if="searching" class="spinner-border spinner-border-sm" />
        <i v-else class="fa-solid fa-magnifying-glass" />
      </button>
    </form>
    <div v-if="error" class="small text-danger mt-1">{{ error }}</div>
    <div v-if="results.length" class="list-group mt-2">
      <button v-for="r in results" :key="`${r.latitude},${r.longitude}`" type="button" class="list-group-item list-group-item-action" @click="pick(r)">
        {{ r.displayName }}
      </button>
    </div>
    <button type="button" class="btn btn-link btn-sm px-0 mt-1" @click="manual = !manual">Enter coordinates instead</button>
    <div v-if="manual" class="row g-2 align-items-end">
      <div class="col">
        <label class="form-label small mb-0">Latitude</label>
        <input v-model="lat" type="number" step="any" class="form-control" />
      </div>
      <div class="col">
        <label class="form-label small mb-0">Longitude</label>
        <input v-model="lon" type="number" step="any" class="form-control" />
      </div>
      <div class="col-auto">
        <button type="button" class="btn btn-outline-primary" @click="applyManual">Use</button>
      </div>
    </div>
  </div>
</template>

<style scoped>
/* The theme draws action list items in a muted gray that's hard to read; use full-strength text. */
.list-group-item-action {
  color: var(--bs-emphasis-color);
}
</style>
