<script setup>
import { computed, reactive, ref, watch } from 'vue'
import ColorPicker from '@/components/common/ColorPicker.vue'
import PinPad from '@/components/common/PinPad.vue'
import LocationSearch from '@/components/settings/LocationSearch.vue'
import CalendarIntegrationsPanel from '@/components/settings/CalendarIntegrationsPanel.vue'
import { authApi, displayDevicesApi, householdApi } from '@/api/auth'
import { useSession } from '@/stores/session'
import { useDirtyGuard } from '@/composables/useUiGuards'
import { startRealtime } from '@/composables/useRealtime'
import { formatDateTime } from '@/utils/format'

const session = useSession()

// ---- Change PIN ---------------------------------------------------------
const pinStep = ref(0) // 0 idle, 1 current, 2 new, 3 confirm
const pinState = reactive({ current: '', next: '', error: '', busy: false, done: false })

function startPinChange() {
  Object.assign(pinState, { current: '', next: '', error: '', busy: false, done: false })
  pinStep.value = 1
}

async function onPin(pin) {
  pinState.error = ''
  if (pinStep.value === 1) {
    pinState.current = pin
    pinStep.value = 2
  } else if (pinStep.value === 2) {
    pinState.next = pin
    pinStep.value = 3
  } else {
    if (pin !== pinState.next) {
      pinState.error = "PINs don't match. Enter your new PIN again."
      pinStep.value = 2
      return
    }
    pinState.busy = true
    try {
      await authApi.changePin(pinState.current, pinState.next)
      pinState.done = true
      pinStep.value = 0
    } catch (e) {
      pinState.error = e.message
      pinStep.value = 1
    } finally {
      pinState.busy = false
    }
  }
}

// ---- Appearance ---------------------------------------------------------
const theme = ref(localStorage.getItem('theme') || 'auto')
watch(theme, (t) => {
  try {
    localStorage.setItem('theme', t)
  } catch {
    /* ignore */
  }
  const dark = t === 'dark' || (t === 'auto' && window.matchMedia('(prefers-color-scheme: dark)').matches)
  document.documentElement.setAttribute('data-bs-theme', dark ? 'dark' : 'light')
})

// ---- This device ---------------------------------------------------------
const deviceName = ref('Kitchen display')
const deviceBusy = ref(false)
const deviceError = ref('')

async function registerDisplay() {
  deviceBusy.value = true
  deviceError.value = ''
  try {
    await displayDevicesApi.register(deviceName.value)
    await session.load()
    startRealtime()
    loadDevices()
  } catch (e) {
    if (!e.cancelled) deviceError.value = e.message
  } finally {
    deviceBusy.value = false
  }
}

async function forgetDisplay() {
  await displayDevicesApi.forget()
  await session.load()
  startRealtime()
}

// ---- Household (admin) ---------------------------------------------------
const form = reactive({})
const saved = ref('')
const hhError = ref('')
const hhBusy = ref(false)
const timeZones = typeof Intl.supportedValuesOf === 'function' ? Intl.supportedValuesOf('timeZone') : []

function resetForm() {
  Object.assign(form, JSON.parse(JSON.stringify(session.household || {})))
}
watch(() => session.household, resetForm, { immediate: true })

const dirty = computed(() => session.household && JSON.stringify(form) !== JSON.stringify(session.household))
useDirtyGuard(dirty)

function onLocation(loc) {
  form.locationName = loc.locationName
  form.latitude = loc.latitude
  form.longitude = loc.longitude
}

// <input type="time"> uses "HH:mm"; the API uses "HH:mm:ss".
const nightStart = computed({ get: () => form.nightModeStart?.slice(0, 5), set: (v) => (form.nightModeStart = `${v}:00`) })
const nightEnd = computed({ get: () => form.nightModeEnd?.slice(0, 5), set: (v) => (form.nightModeEnd = `${v}:00`) })

async function saveHousehold() {
  hhBusy.value = true
  hhError.value = ''
  saved.value = ''
  try {
    await householdApi.update({ ...form })
    await session.load()
    saved.value = 'Saved.'
  } catch (e) {
    if (!e.cancelled) hhError.value = e.message
  } finally {
    hhBusy.value = false
  }
}

// ---- Display devices (admin) ---------------------------------------------
const devices = ref([])
async function loadDevices() {
  if (!session.isAdmin || !session.isPasswordSession) return
  try {
    devices.value = await displayDevicesApi.list()
  } catch {
    devices.value = []
  }
}
watch(() => session.isPasswordSession, loadDevices, { immediate: true })

async function revoke(d) {
  await displayDevicesApi.revoke(d.id)
  loadDevices()
}
</script>

<template>
  <div class="settings mx-auto">
    <!-- My account -->
    <section v-if="session.user" class="fo-card mb-3">
      <h2 class="h5">My account</h2>
      <p class="text-body-secondary mb-2">Logged in as <strong>{{ session.user.name }}</strong>.</p>
      <div v-if="pinState.done" class="alert alert-success py-2">Your PIN was changed.</div>
      <button v-if="pinStep === 0" type="button" class="btn btn-outline-primary" @click="startPinChange">
        <i class="fa-solid fa-key me-1" /> Change my PIN
      </button>
      <div v-else class="text-center">
        <h3 class="h6 mb-3">
          {{ pinStep === 1 ? 'Enter your current PIN' : pinStep === 2 ? 'Enter a new PIN' : 'Enter the new PIN again' }}
        </h3>
        <PinPad :key="pinStep" :error="pinState.error" :busy="pinState.busy" @submit="onPin" />
        <button type="button" class="btn btn-link mt-2" @click="pinStep = 0">Cancel</button>
      </div>
    </section>

    <!-- Appearance -->
    <section class="fo-card mb-3">
      <h2 class="h5">Appearance</h2>
      <div class="btn-group">
        <input id="th-auto" v-model="theme" type="radio" class="btn-check" value="auto" />
        <label class="btn btn-outline-primary" for="th-auto"><i class="fa-solid fa-circle-half-stroke me-1" />Auto</label>
        <input id="th-light" v-model="theme" type="radio" class="btn-check" value="light" />
        <label class="btn btn-outline-primary" for="th-light"><i class="fa-solid fa-sun me-1" />Light</label>
        <input id="th-dark" v-model="theme" type="radio" class="btn-check" value="dark" />
        <label class="btn btn-outline-primary" for="th-dark"><i class="fa-solid fa-moon me-1" />Dark</label>
      </div>
      <div class="form-text">Saved on this device only.</div>
    </section>

    <!-- This device -->
    <section class="fo-card mb-3">
      <h2 class="h5">This device</h2>
      <template v-if="session.isDisplayDevice">
        <p class="mb-2">
          <i class="fa-solid fa-tv text-success me-1" /> This browser is a <strong>family display</strong>. It shows family information without
          anyone logged in, and personal sessions end after {{ session.household?.displaySessionMinutes }} idle minutes.
        </p>
        <button type="button" class="btn btn-outline-danger" @click="forgetDisplay">Stop using as family display</button>
      </template>
      <template v-else>
        <p class="text-body-secondary">
          Make this browser a <strong>family display</strong> (e.g. the kitchen touchscreen) so it always shows the family dashboard. Requires an
          administrator.
        </p>
        <div v-if="session.isAdmin" class="input-group" style="max-width: 480px">
          <input v-model="deviceName" class="form-control" maxlength="60" />
          <button type="button" class="btn btn-primary" :disabled="deviceBusy" @click="registerDisplay">Make family display</button>
        </div>
        <div v-if="deviceError" class="text-danger small mt-1">{{ deviceError }}</div>
      </template>
    </section>

    <template v-if="session.isAdmin && session.household">
      <!-- Household -->
      <section class="fo-card mb-3">
        <h2 class="h5">Household</h2>
        <form @submit.prevent="saveHousehold">
          <div class="row g-3">
            <div class="col-md-6">
              <label class="form-label" for="s-name">Household name</label>
              <input id="s-name" v-model="form.name" class="form-control" maxlength="80" />
            </div>
            <div class="col-md-6">
              <label class="form-label" for="s-tz">Time zone</label>
              <select v-if="timeZones.length" id="s-tz" v-model="form.timeZone" class="form-select">
                <option v-for="tz in timeZones" :key="tz" :value="tz">{{ tz }}</option>
              </select>
              <input v-else id="s-tz" v-model="form.timeZone" class="form-control" />
            </div>
            <div class="col-12">
              <label class="form-label">Location (for weather)</label>
              <LocationSearch
                :search="householdApi.geocode"
                :location-name="form.locationName"
                :latitude="form.latitude"
                :longitude="form.longitude"
                @update="onLocation"
              />
            </div>
            <div class="col-sm-6 col-lg-3">
              <label class="form-label" for="s-unit">Temperature</label>
              <select id="s-unit" v-model="form.temperatureUnit" class="form-select">
                <option value="Fahrenheit">Fahrenheit (°F)</option>
                <option value="Celsius">Celsius (°C)</option>
              </select>
            </div>
            <div class="col-sm-6 col-lg-3">
              <label class="form-label" for="s-week">Week starts on</label>
              <select id="s-week" v-model.number="form.weekStartsOn" class="form-select">
                <option :value="0">Sunday</option>
                <option :value="1">Monday</option>
              </select>
            </div>
            <div class="col-sm-6 col-lg-3">
              <label class="form-label" for="s-sync">Calendar sync (minutes)</label>
              <input id="s-sync" v-model.number="form.calendarSyncMinutes" type="number" min="5" max="1440" class="form-control" />
            </div>
            <div class="col-sm-6 col-lg-3">
              <label class="form-label" for="s-dsess">Display auto-logout (minutes)</label>
              <input id="s-dsess" v-model.number="form.displaySessionMinutes" type="number" min="1" max="60" class="form-control" />
            </div>
            <div class="col-md-6">
              <label class="form-label">Meal color on the calendar</label>
              <ColorPicker v-model="form.mealColor" />
            </div>
            <div class="col-md-6">
              <label class="form-label">Whole-family color</label>
              <ColorPicker v-model="form.familyColor" />
            </div>

            <div class="col-12"><hr class="my-1" /></div>
            <div class="col-sm-6 col-lg-3">
              <label class="form-label" for="s-ss">Screensaver after (minutes)</label>
              <input id="s-ss" v-model.number="form.screensaverMinutes" type="number" min="0" max="240" class="form-control" />
              <div class="form-text">0 turns the screensaver off.</div>
            </div>
            <div class="col-sm-6 col-lg-3">
              <label class="form-label" for="s-slide">Seconds per photo</label>
              <input id="s-slide" v-model.number="form.screensaverSlideSeconds" type="number" min="3" max="300" class="form-control" />
            </div>
            <div class="col-sm-12 col-lg-6">
              <div class="form-check form-switch mt-lg-4">
                <input id="s-night" v-model="form.nightModeEnabled" class="form-check-input" type="checkbox" />
                <label class="form-check-label" for="s-night">Dim family displays at night</label>
              </div>
              <div v-if="form.nightModeEnabled" class="d-flex gap-2 align-items-center mt-2">
                <input v-model="nightStart" type="time" class="form-control" style="max-width: 140px" />
                <span>to</span>
                <input v-model="nightEnd" type="time" class="form-control" style="max-width: 140px" />
              </div>
            </div>
          </div>
          <div class="d-flex align-items-center gap-3 mt-3">
            <button type="submit" class="btn btn-primary" :disabled="hhBusy || !dirty">Save household settings</button>
            <button v-if="dirty" type="button" class="btn btn-link" @click="resetForm">Discard changes</button>
            <span v-if="saved" class="text-success">{{ saved }}</span>
            <span v-if="hhError" class="text-danger">{{ hhError }}</span>
          </div>
        </form>
      </section>

      <!-- Family displays -->
      <section v-if="session.isPasswordSession" class="fo-card mb-3">
        <h2 class="h5">Family displays</h2>
        <p v-if="!devices.length" class="text-body-secondary mb-0">No family displays registered.</p>
        <ul v-else class="list-group">
          <li v-for="d in devices" :key="d.id" class="list-group-item d-flex justify-content-between align-items-center">
            <div>
              <div class="fw-semibold"><i class="fa-solid fa-tv me-2" />{{ d.name }}</div>
              <div class="small text-body-secondary">Last seen {{ d.lastSeenAtUtc ? formatDateTime(d.lastSeenAtUtc) : 'never' }}</div>
            </div>
            <button type="button" class="btn btn-sm btn-outline-danger" @click="revoke(d)">Remove</button>
          </li>
        </ul>
      </section>

      <!-- Calendar integrations -->
      <section class="fo-card mb-3">
        <h2 class="h5">Calendar integrations</h2>
        <CalendarIntegrationsPanel />
      </section>
    </template>
  </div>
</template>

<style scoped>
.settings {
  max-width: 1000px;
}
</style>
