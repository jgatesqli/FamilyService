<script setup>
import { computed, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import ColorPicker from '@/components/common/ColorPicker.vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import LocationSearch from '@/components/settings/LocationSearch.vue'
import { setupApi } from '@/api/auth'
import { useSession } from '@/stores/session'
import { startRealtime } from '@/composables/useRealtime'
import { MEMBER_COLORS } from '@/utils/format'

const router = useRouter()
const session = useSession()

const steps = ['Household', 'Location', 'Administrator', 'Family', 'Finish']
const step = ref(0)
const error = ref('')
const busy = ref(false)

const timeZones = typeof Intl.supportedValuesOf === 'function' ? Intl.supportedValuesOf('timeZone') : []
const browserZone = Intl.DateTimeFormat().resolvedOptions().timeZone
const usesFahrenheit = /^en-US|^en-LR|^my/.test(navigator.language)

const household = reactive({
  name: '',
  timeZone: browserZone || 'UTC',
  locationName: null,
  latitude: null,
  longitude: null,
  temperatureUnit: usesFahrenheit ? 'Fahrenheit' : 'Celsius',
  weekStartsOn: 0,
  mealColor: '#f59f00',
  familyColor: '#6c757d',
  screensaverMinutes: 5,
  screensaverSlideSeconds: 10,
  displaySessionMinutes: 2,
  calendarSyncMinutes: 15,
  nightModeEnabled: false,
  nightModeStart: '22:00:00',
  nightModeEnd: '06:00:00',
})

const admin = reactive({
  name: '',
  color: MEMBER_COLORS[1],
  avatar: '',
  username: '',
  password: '',
  passwordConfirm: '',
  pin: '',
  pinConfirm: '',
})

const members = ref([])

function addMember() {
  members.value.push({
    name: '',
    color: MEMBER_COLORS[(members.value.length + 2) % MEMBER_COLORS.length],
    avatar: '',
    pin: '',
    isParent: false,
    isAdmin: false,
    username: '',
    password: '',
    passwordConfirm: '',
  })
}

function removeMember(i) {
  members.value.splice(i, 1)
}

function onLocation(loc) {
  household.locationName = loc.locationName
  household.latitude = loc.latitude
  household.longitude = loc.longitude
  if (loc.timeZone && timeZones.includes(loc.timeZone)) household.timeZone = loc.timeZone
}

const pinOk = (p) => /^\d{4}$/.test(p)

function validate() {
  error.value = ''
  if (step.value === 0 && !household.name.trim()) error.value = 'Please enter a household name.'
  if (step.value === 2) {
    if (!admin.name.trim()) error.value = 'Please enter your name.'
    else if (admin.username.trim().length < 3) error.value = 'Username must be at least 3 characters.'
    else if (admin.password.length < 8) error.value = 'Password must be at least 8 characters.'
    else if (admin.password !== admin.passwordConfirm) error.value = "Passwords don't match."
    else if (!pinOk(admin.pin)) error.value = 'PIN must be exactly 4 digits.'
    else if (admin.pin !== admin.pinConfirm) error.value = "PINs don't match."
  }
  if (step.value === 3) {
    const bad = members.value.find((m) => !m.name.trim() || !pinOk(m.pin))
    const admins = members.value.filter((m) => m.isAdmin)
    const usernames = [admin.username, ...admins.map((m) => m.username)].map((u) => u.trim().toLowerCase())
    if (bad) error.value = 'Each family member needs a name and a 4-digit PIN.'
    else if (admins.some((m) => m.username.trim().length < 3)) error.value = 'Each administrator needs a username (at least 3 characters).'
    else if (new Set(usernames).size < usernames.length) error.value = 'Each administrator needs their own username.'
    else if (admins.some((m) => m.password.length < 8)) error.value = 'Administrator passwords must be at least 8 characters.'
    else if (admins.some((m) => m.password !== m.passwordConfirm)) error.value = "An administrator's passwords don't match."
  }
  return !error.value
}

function next() {
  if (validate()) step.value++
}

const summary = computed(() => [
  { ...admin, isParent: true, isAdmin: true },
  ...members.value.map((m) => ({ ...m, isParent: m.isParent || m.isAdmin })),
])

async function finish() {
  busy.value = true
  error.value = ''
  try {
    await setupApi.complete({
      household: { ...household, name: household.name.trim() },
      admin: {
        name: admin.name.trim(),
        color: admin.color,
        avatar: admin.avatar || null,
        pin: admin.pin,
        isParent: true,
        isAdmin: true,
        username: admin.username.trim(),
        password: admin.password,
      },
      members: members.value.map((m) => ({
        name: m.name.trim(),
        color: m.color,
        avatar: m.avatar || null,
        pin: m.pin,
        isParent: m.isParent || m.isAdmin,
        isAdmin: m.isAdmin,
        username: m.isAdmin ? m.username.trim() : null,
        password: m.isAdmin ? m.password : null,
      })),
    })
    await session.load()
    startRealtime()
    router.replace({ name: 'getting-started' })
  } catch (e) {
    error.value = e.message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div class="setup-page py-4 px-3">
    <div class="fo-card setup-card mx-auto p-4">
      <div class="text-center mb-3">
        <img src="/favicon.svg" alt="" width="48" height="48" />
        <h1 class="h3 mt-2">Welcome to Family Organizer</h1>
        <p class="text-body-secondary mb-0">Let's set up your household. This takes about two minutes.</p>
      </div>

      <ol class="setup-steps list-unstyled d-flex justify-content-between my-4">
        <li v-for="(s, i) in steps" :key="s" :class="{ active: i === step, done: i < step }">
          <span class="step-num">{{ i + 1 }}</span>
          <span class="d-none d-sm-block small">{{ s }}</span>
        </li>
      </ol>

      <!-- 1. Household -->
      <div v-if="step === 0">
        <div class="mb-3">
          <label class="form-label" for="hh-name">Household name</label>
          <input id="hh-name" v-model="household.name" class="form-control form-control-lg" placeholder="e.g. The Smith Family" maxlength="80" />
        </div>
        <div class="mb-3">
          <label class="form-label" for="hh-tz">Time zone</label>
          <select v-if="timeZones.length" id="hh-tz" v-model="household.timeZone" class="form-select">
            <option v-for="tz in timeZones" :key="tz" :value="tz">{{ tz }}</option>
          </select>
          <input v-else id="hh-tz" v-model="household.timeZone" class="form-control" />
        </div>
        <div class="row g-3">
          <div class="col-sm-6">
            <label class="form-label">Temperature</label>
            <div class="btn-group w-100">
              <input id="u-f" v-model="household.temperatureUnit" type="radio" class="btn-check" value="Fahrenheit" />
              <label class="btn btn-outline-primary" for="u-f">°F</label>
              <input id="u-c" v-model="household.temperatureUnit" type="radio" class="btn-check" value="Celsius" />
              <label class="btn btn-outline-primary" for="u-c">°C</label>
            </div>
          </div>
          <div class="col-sm-6">
            <label class="form-label">Week starts on</label>
            <div class="btn-group w-100">
              <input id="w-0" v-model.number="household.weekStartsOn" type="radio" class="btn-check" :value="0" />
              <label class="btn btn-outline-primary" for="w-0">Sunday</label>
              <input id="w-1" v-model.number="household.weekStartsOn" type="radio" class="btn-check" :value="1" />
              <label class="btn btn-outline-primary" for="w-1">Monday</label>
            </div>
          </div>
        </div>
      </div>

      <!-- 2. Location -->
      <div v-else-if="step === 1">
        <p class="text-body-secondary">Your location is used for the weather forecast. You can skip this and add it later in Settings.</p>
        <LocationSearch
          :search="setupApi.geocode"
          :location-name="household.locationName"
          :latitude="household.latitude"
          :longitude="household.longitude"
          @update="onLocation"
        />
      </div>

      <!-- 3. Administrator -->
      <div v-else-if="step === 2">
        <p class="text-body-secondary">
          You'll be the administrator (and a parent). Your <strong>PIN</strong> is for everyday use; your
          <strong>username and password</strong> unlock admin settings.
        </p>
        <div class="row g-3">
          <div class="col-sm-8">
            <label class="form-label" for="ad-name">Your name</label>
            <input id="ad-name" v-model="admin.name" class="form-control" maxlength="50" placeholder="e.g. Mom" />
          </div>
          <div class="col-sm-4">
            <label class="form-label" for="ad-avatar">Emoji (optional)</label>
            <input id="ad-avatar" v-model="admin.avatar" class="form-control" maxlength="4" placeholder="😀" />
          </div>
          <div class="col-12">
            <label class="form-label">Color</label>
            <ColorPicker v-model="admin.color" />
          </div>
          <div class="col-sm-12">
            <label class="form-label" for="ad-user">Username</label>
            <input id="ad-user" v-model="admin.username" class="form-control" autocomplete="username" autocapitalize="off" />
          </div>
          <div class="col-sm-6">
            <label class="form-label" for="ad-pass">Password</label>
            <input id="ad-pass" v-model="admin.password" type="password" class="form-control" autocomplete="new-password" />
            <div class="form-text">At least 8 characters.</div>
          </div>
          <div class="col-sm-6">
            <label class="form-label" for="ad-pass2">Confirm password</label>
            <input id="ad-pass2" v-model="admin.passwordConfirm" type="password" class="form-control" autocomplete="new-password" />
          </div>
          <div class="col-6">
            <label class="form-label" for="ad-pin">4-digit PIN</label>
            <input id="ad-pin" v-model="admin.pin" type="password" inputmode="numeric" maxlength="4" class="form-control" autocomplete="off" />
          </div>
          <div class="col-6">
            <label class="form-label" for="ad-pin2">Confirm PIN</label>
            <input id="ad-pin2" v-model="admin.pinConfirm" type="password" inputmode="numeric" maxlength="4" class="form-control" autocomplete="off" />
          </div>
        </div>
      </div>

      <!-- 4. Family -->
      <div v-else-if="step === 3">
        <p class="text-body-secondary">
          Add the rest of your family. <strong>Parents</strong> can assign and verify chores. Make a spouse or relative an
          <strong>Admin</strong> too and they get their own username and password for admin settings. You can add more people later.
        </p>
        <div v-for="(m, i) in members" :key="i" class="border rounded-3 p-3 mb-3">
          <div class="row g-2">
            <div class="col-sm-5">
              <label class="form-label small">Name</label>
              <input v-model="m.name" class="form-control" maxlength="50" />
            </div>
            <div class="col-4 col-sm-2">
              <label class="form-label small">Emoji</label>
              <input v-model="m.avatar" class="form-control" maxlength="4" />
            </div>
            <div class="col-8 col-sm-3">
              <label class="form-label small">PIN</label>
              <input v-model="m.pin" type="password" inputmode="numeric" maxlength="4" class="form-control" autocomplete="off" />
            </div>
            <div class="col-sm-2 d-flex align-items-end">
              <button type="button" class="btn btn-outline-danger w-100" @click="removeMember(i)"><i class="fa-solid fa-trash" /></button>
            </div>
            <div class="col-sm-8">
              <ColorPicker v-model="m.color" />
            </div>
            <div class="col-sm-4 d-flex flex-wrap align-items-center gap-3">
              <div class="form-check form-switch">
                <input :id="`mp-${i}`" :checked="m.isParent || m.isAdmin" :disabled="m.isAdmin" class="form-check-input" type="checkbox" @change="m.isParent = $event.target.checked" />
                <label class="form-check-label" :for="`mp-${i}`">Parent</label>
              </div>
              <div class="form-check form-switch">
                <input :id="`ma-${i}`" v-model="m.isAdmin" class="form-check-input" type="checkbox" />
                <label class="form-check-label" :for="`ma-${i}`">Admin</label>
              </div>
            </div>
            <template v-if="m.isAdmin">
              <div class="col-sm-4">
                <label class="form-label small" :for="`mu-${i}`">Username</label>
                <input :id="`mu-${i}`" v-model="m.username" class="form-control" autocomplete="off" autocapitalize="off" />
              </div>
              <div class="col-sm-4">
                <label class="form-label small" :for="`mpw-${i}`">Password (8+ characters)</label>
                <input :id="`mpw-${i}`" v-model="m.password" type="password" class="form-control" autocomplete="new-password" />
              </div>
              <div class="col-sm-4">
                <label class="form-label small" :for="`mpc-${i}`">Confirm password</label>
                <input :id="`mpc-${i}`" v-model="m.passwordConfirm" type="password" class="form-control" autocomplete="new-password" />
              </div>
            </template>
          </div>
        </div>
        <button type="button" class="btn btn-outline-primary" @click="addMember"><i class="fa-solid fa-plus me-1" /> Add family member</button>
      </div>

      <!-- 5. Finish -->
      <div v-else>
        <h2 class="h5">{{ household.name }}</h2>
        <p class="text-body-secondary mb-2">
          {{ household.timeZone }} · {{ household.temperatureUnit }} · {{ household.locationName || 'No location yet' }}
        </p>
        <ul class="list-unstyled">
          <li v-for="(m, i) in summary" :key="i" class="d-flex align-items-center gap-2 mb-2">
            <MemberAvatar :member="m" :size="36" />
            <span class="fw-semibold">{{ m.name }}</span>
            <span v-if="m.isAdmin" class="badge text-bg-dark">Admin</span>
            <span v-if="m.isParent" class="badge text-bg-primary">Parent</span>
          </li>
        </ul>
      </div>

      <div v-if="error" class="alert alert-danger mt-3 py-2">{{ error }}</div>

      <div class="d-flex justify-content-between mt-4">
        <button v-if="step > 0" type="button" class="btn btn-outline-secondary btn-lg" :disabled="busy" @click="step--">Back</button>
        <span v-else />
        <button v-if="step < steps.length - 1" type="button" class="btn btn-primary btn-lg" @click="next">Next</button>
        <button v-else type="button" class="btn btn-success btn-lg" :disabled="busy" @click="finish">
          <span v-if="busy" class="spinner-border spinner-border-sm me-2" />Finish setup
        </button>
      </div>
    </div>
  </div>
</template>

<style scoped>
.setup-card {
  max-width: 720px;
}
.setup-steps li {
  display: flex;
  flex-direction: column;
  align-items: center;
  flex: 1;
  color: var(--bs-secondary-color);
}
.step-num {
  width: 34px;
  height: 34px;
  border-radius: 50%;
  display: flex;
  align-items: center;
  justify-content: center;
  border: 2px solid var(--bs-border-color);
  font-weight: 600;
  margin-bottom: 0.25rem;
}
.setup-steps li.active {
  /* Not the theme primary: it's near-black in dark mode and the label disappears. */
  color: var(--bs-emphasis-color);
  font-weight: 700;
}
.setup-steps li.active .step-num {
  border-color: var(--bs-primary);
  background: var(--bs-primary);
  color: #fff;
}
.setup-steps li.done .step-num {
  border-color: var(--bs-success);
  color: var(--bs-success);
}
</style>
