<script setup>
import { computed, onMounted, reactive, ref } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import { externalCalendarsApi } from '@/api/calendar'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'
import { useDirtyGuard } from '@/composables/useUiGuards'
import { timeAgo } from '@/utils/format'

// Apple iCloud (CalDAV) and ICS subscription calendars. Administrators only (password session).
const session = useSession()

const accounts = ref(null)
const loading = ref(false)
const error = ref('')
const busy = reactive({}) // accountId -> action name

async function load() {
  loading.value = true
  error.value = ''
  try {
    accounts.value = await externalCalendarsApi.list()
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    loading.value = false
  }
}

onMounted(() => {
  // A PIN-only admin session would trigger the password prompt on page load; wait for a click instead.
  if (session.isPasswordSession) load()
})
useRealtime('calendar', () => accounts.value && load())

function replace(updated) {
  const i = accounts.value.findIndex((a) => a.id === updated.id)
  if (i >= 0) accounts.value[i] = updated
  else accounts.value.push(updated)
}

async function run(account, action, fn) {
  busy[account.id] = action
  error.value = ''
  try {
    const result = await fn()
    if (result?.id) replace(result)
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    delete busy[account.id]
  }
}

const syncNow = (a) => run(a, 'sync', () => externalCalendarsApi.sync(a.id))
const discover = (a) => run(a, 'discover', () => externalCalendarsApi.discover(a.id))
const updateCalendar = (a, c, changes) =>
  run(a, 'calendar', () => externalCalendarsApi.updateCalendar(a.id, c.id, { enabled: c.enabled, ownerUserId: c.ownerUserId, ...changes }))

const removing = ref(null)
async function remove() {
  const a = removing.value
  removing.value = null
  await run(a, 'remove', async () => {
    await externalCalendarsApi.remove(a.id)
    accounts.value = accounts.value.filter((x) => x.id !== a.id)
  })
}

function status(a) {
  if (!a.enabled) return { cls: 'text-bg-secondary', text: 'Paused' }
  if (a.lastError) return { cls: 'text-bg-danger', text: 'Problem' }
  if (a.lastSuccessAtUtc) return { cls: 'text-bg-success', text: `Synced ${timeAgo(a.lastSuccessAtUtc)}` }
  return { cls: 'text-bg-secondary', text: 'Not synced yet' }
}

// ---- Add / edit -----------------------------------------------------------
const editorOpen = ref(false)
const editing = ref(null) // account being edited, or null when adding
const form = reactive({ type: 'AppleCalDav', name: '', serverUrl: '', username: '', password: '', ownerUserId: null, enabled: true })
const formError = ref('')
const saving = ref(false)
const showAdvanced = ref(false)
const initial = ref('')

function openAdd(type) {
  editing.value = null
  Object.assign(form, { type, name: type === 'AppleCalDav' ? 'iCloud' : '', serverUrl: '', username: '', password: '', ownerUserId: null, enabled: true })
  formError.value = ''
  showAdvanced.value = false
  initial.value = JSON.stringify(form)
  editorOpen.value = true
}

function openEdit(a) {
  editing.value = a
  Object.assign(form, { type: a.type, name: a.name, serverUrl: a.serverUrl, username: a.username || '', password: '', ownerUserId: null, enabled: a.enabled })
  formError.value = ''
  initial.value = JSON.stringify(form)
  editorOpen.value = true
}

const dirty = computed(() => editorOpen.value && JSON.stringify(form) !== initial.value)
useDirtyGuard(dirty)

async function save() {
  saving.value = true
  formError.value = ''
  try {
    let result
    if (editing.value) {
      result = await externalCalendarsApi.update(editing.value.id, {
        name: form.name,
        enabled: form.enabled,
        username: form.type === 'AppleCalDav' ? form.username : null,
        password: form.password || null,
      })
    } else {
      result = await externalCalendarsApi.create({
        type: form.type,
        name: form.name,
        serverUrl: form.serverUrl || null,
        username: form.type === 'AppleCalDav' ? form.username : null,
        password: form.type === 'AppleCalDav' ? form.password : null,
        ownerUserId: form.ownerUserId || null,
      })
    }
    accounts.value ??= []
    replace(result)
    initial.value = JSON.stringify(form)
    editorOpen.value = false
  } catch (e) {
    if (!e.cancelled) formError.value = e.message
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <div>
    <p class="text-body-secondary">
      Show events from Apple iCloud calendars or any calendar that offers an ICS link (Google, Outlook, school and sports calendars).
      Imported events are read-only here and refresh every {{ session.household?.calendarSyncMinutes || 15 }} minutes.
    </p>

    <div v-if="!accounts && !loading">
      <button type="button" class="btn btn-outline-primary" @click="load"><i class="fa-solid fa-lock-open me-1" />Manage calendar integrations</button>
    </div>
    <div v-if="loading && !accounts" class="py-3"><span class="spinner-border spinner-border-sm" /></div>
    <div v-if="error" class="alert alert-danger py-2">{{ error }}</div>

    <template v-if="accounts">
      <div v-if="!accounts.length" class="text-body-secondary mb-3">No calendars connected yet.</div>

      <div v-for="a in accounts" :key="a.id" class="border rounded-3 p-3 mb-3">
        <div class="d-flex flex-wrap align-items-center gap-2">
          <i class="fa-fw fs-4" :class="a.type === 'AppleCalDav' ? 'fa-brands fa-apple' : 'fa-solid fa-link'" />
          <div class="me-auto min-w-0">
            <div class="fw-semibold text-truncate">{{ a.name }}</div>
            <div class="small text-body-secondary text-truncate">{{ a.type === 'AppleCalDav' ? a.username : a.serverUrl }}</div>
          </div>
          <span class="badge" :class="status(a).cls">{{ status(a).text }}</span>
        </div>
        <div v-if="a.lastError" class="small text-danger mt-2"><i class="fa-solid fa-circle-exclamation me-1" />{{ a.lastError }}</div>

        <ul v-if="a.calendars.length" class="list-group list-group-flush mt-2">
          <li v-for="c in a.calendars" :key="c.id" class="list-group-item px-0 d-flex flex-wrap align-items-center gap-2">
            <div class="form-check form-switch mb-0 me-auto d-flex align-items-center gap-2">
              <input
                :id="`cal-${c.id}`"
                class="form-check-input"
                type="checkbox"
                role="switch"
                :checked="c.enabled"
                :disabled="!!busy[a.id]"
                @change="updateCalendar(a, c, { enabled: $event.target.checked })"
              />
              <label class="form-check-label d-flex align-items-center gap-2" :for="`cal-${c.id}`">
                <span v-if="c.remoteColor" class="color-dot" :style="{ background: c.remoteColor }" />
                {{ c.displayName }}
                <span v-if="c.enabled" class="small text-body-secondary">({{ c.eventCount }} events)</span>
              </label>
            </div>
            <select
              class="form-select form-select-sm owner-select"
              :value="c.ownerUserId || ''"
              :disabled="!!busy[a.id]"
              aria-label="Belongs to"
              @change="updateCalendar(a, c, { ownerUserId: $event.target.value || null })"
            >
              <option value="">Whole family</option>
              <option v-for="m in session.members" :key="m.id" :value="m.id">{{ m.name }}</option>
            </select>
            <div v-if="c.lastError && c.enabled" class="small text-danger w-100">{{ c.lastError }}</div>
          </li>
        </ul>
        <div v-else-if="a.type === 'AppleCalDav'" class="small text-body-secondary mt-2">No calendars found yet. Use “Find calendars”.</div>

        <div class="d-flex flex-wrap gap-2 mt-3">
          <button type="button" class="btn btn-sm btn-outline-primary" :disabled="!!busy[a.id]" @click="syncNow(a)">
            <i class="fa-solid fa-arrows-rotate me-1" :class="{ 'fa-spin': busy[a.id] === 'sync' }" />Sync now
          </button>
          <button v-if="a.type === 'AppleCalDav'" type="button" class="btn btn-sm btn-outline-secondary" :disabled="!!busy[a.id]" @click="discover(a)">
            <i class="fa-solid fa-magnifying-glass me-1" :class="{ 'fa-spin': busy[a.id] === 'discover' }" />Find calendars
          </button>
          <button type="button" class="btn btn-sm btn-outline-secondary" :disabled="!!busy[a.id]" @click="openEdit(a)">
            <i class="fa-solid fa-pen me-1" />Edit
          </button>
          <button type="button" class="btn btn-sm btn-outline-danger ms-auto" :disabled="!!busy[a.id]" @click="removing = a">
            <i class="fa-solid fa-trash me-1" />Remove
          </button>
        </div>
      </div>

      <div class="d-flex flex-wrap gap-2">
        <button type="button" class="btn btn-primary" @click="openAdd('AppleCalDav')"><i class="fa-brands fa-apple me-1" />Add Apple iCloud</button>
        <button type="button" class="btn btn-outline-primary" @click="openAdd('IcsUrl')"><i class="fa-solid fa-link me-1" />Add calendar link (ICS)</button>
      </div>
    </template>

    <!-- Add / edit -->
    <AppModal
      v-model="editorOpen"
      :title="editing ? `Edit ${editing.name}` : form.type === 'AppleCalDav' ? 'Connect Apple iCloud' : 'Add calendar link'"
      :dismissible="!dirty"
    >
      <form id="ext-cal-form" @submit.prevent="save">
        <div class="mb-3">
          <label class="form-label" for="ext-name">Name</label>
          <input id="ext-name" v-model="form.name" class="form-control" maxlength="100" required :placeholder="form.type === 'IcsUrl' ? 'e.g. School calendar' : ''" />
        </div>

        <template v-if="form.type === 'AppleCalDav'">
          <div v-if="!editing" class="alert alert-info small">
            <strong>Use an app-specific password</strong>, not your Apple ID password:
            <ol class="mb-0 mt-1 ps-3">
              <li>Go to <a href="https://appleid.apple.com" target="_blank" rel="noopener">appleid.apple.com</a> and sign in.</li>
              <li>Open <em>Sign-In and Security</em> → <em>App-Specific Passwords</em>.</li>
              <li>Create one named “Family Organizer” and paste it below.</li>
            </ol>
          </div>
          <div class="mb-3">
            <label class="form-label" for="ext-user">Apple ID (email)</label>
            <input id="ext-user" v-model="form.username" class="form-control" autocomplete="off" autocapitalize="off" :required="!editing" />
          </div>
          <div class="mb-3">
            <label class="form-label" for="ext-pass">App-specific password</label>
            <input
              id="ext-pass"
              v-model="form.password"
              type="password"
              class="form-control"
              autocomplete="new-password"
              :required="!editing"
              :placeholder="editing ? 'Leave blank to keep the current password' : 'xxxx-xxxx-xxxx-xxxx'"
            />
          </div>
          <template v-if="!editing">
            <button type="button" class="btn btn-link btn-sm px-0" @click="showAdvanced = !showAdvanced">Other CalDAV server…</button>
            <div v-if="showAdvanced" class="mb-3">
              <label class="form-label" for="ext-server">Server address</label>
              <input id="ext-server" v-model="form.serverUrl" class="form-control" placeholder="https://caldav.icloud.com/" />
              <div class="form-text">For Nextcloud, Fastmail and other CalDAV servers. Leave blank for iCloud.</div>
            </div>
          </template>
        </template>

        <template v-else-if="!editing">
          <div class="mb-3">
            <label class="form-label" for="ext-url">Calendar address (ICS / webcal)</label>
            <input id="ext-url" v-model="form.serverUrl" class="form-control" required placeholder="https://… or webcal://…" />
            <div class="form-text">In Google Calendar use “Secret address in iCal format”; in Outlook “Publish calendar → ICS”.</div>
          </div>
        </template>

        <div v-if="!editing" class="mb-3">
          <label class="form-label" for="ext-owner">Belongs to</label>
          <select id="ext-owner" v-model="form.ownerUserId" class="form-select">
            <option :value="null">Whole family</option>
            <option v-for="m in session.members" :key="m.id" :value="m.id">{{ m.name }}</option>
          </select>
          <div v-if="form.type === 'AppleCalDav'" class="form-text">You can choose a person per calendar after connecting.</div>
        </div>

        <div v-if="editing" class="form-check form-switch">
          <input id="ext-enabled" v-model="form.enabled" class="form-check-input" type="checkbox" role="switch" />
          <label class="form-check-label" for="ext-enabled">Sync this account</label>
        </div>

        <div v-if="formError" class="alert alert-danger mt-3 mb-0 py-2">{{ formError }}</div>
      </form>
      <template #footer>
        <button type="button" class="btn btn-outline-secondary" @click="editorOpen = false">Cancel</button>
        <button type="submit" form="ext-cal-form" class="btn btn-primary" :disabled="saving">
          <span v-if="saving" class="spinner-border spinner-border-sm me-2" />{{ editing ? 'Save' : 'Connect' }}
        </button>
      </template>
    </AppModal>

    <AppModal :model-value="!!removing" title="Remove calendar account?" size="sm" @update:model-value="!$event && (removing = null)">
      <p class="mb-0">Events imported from <strong>{{ removing?.name }}</strong> will be removed from the family calendar.</p>
      <template #footer>
        <button type="button" class="btn btn-outline-secondary" @click="removing = null">Cancel</button>
        <button type="button" class="btn btn-danger" @click="remove">Remove</button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.owner-select {
  width: auto;
  min-width: 150px;
}
.min-w-0 {
  min-width: 0;
}
</style>
