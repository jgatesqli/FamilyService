<script setup>
import { computed, onMounted, reactive, ref } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import ColorPicker from '@/components/common/ColorPicker.vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import { usersApi } from '@/api/auth'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'
import { MEMBER_COLORS } from '@/utils/format'

const session = useSession()
const users = ref([])
const loading = ref(true)
const error = ref('')

async function load() {
  error.value = ''
  try {
    users.value = await usersApi.list()
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    loading.value = false
  }
}
onMounted(load)
useRealtime('users', load)

// ---- Add / edit ----------------------------------------------------------
const editing = ref(null) // null | 'new' | user
const form = reactive({})
const formError = ref('')
const busy = ref(false)
const editorOpen = computed({ get: () => !!editing.value, set: (v) => !v && (editing.value = null) })

function openNew() {
  Object.assign(form, {
    name: '',
    color: MEMBER_COLORS[users.value.length % MEMBER_COLORS.length],
    avatar: '',
    pin: '',
    isParent: false,
    isAdmin: false,
    isActive: true,
    sortOrder: users.value.length,
    username: '',
    password: '',
  })
  formError.value = ''
  editing.value = 'new'
}

function openEdit(u) {
  Object.assign(form, { ...u, avatar: u.avatar || '', username: u.username || '', pin: '', password: '' })
  formError.value = ''
  editing.value = u
}

async function save() {
  busy.value = true
  formError.value = ''
  try {
    if (editing.value === 'new') {
      await usersApi.create({
        name: form.name,
        color: form.color,
        avatar: form.avatar || null,
        pin: form.pin,
        isParent: form.isParent,
        isAdmin: form.isAdmin,
        username: form.isAdmin ? form.username : null,
        password: form.isAdmin ? form.password : null,
      })
    } else {
      // A new admin needs a password before the admin flag can be saved.
      if (form.isAdmin && !editing.value.hasPassword && form.password) await usersApi.setPassword(form.id, form.password)
      await usersApi.update(form.id, {
        name: form.name,
        color: form.color,
        avatar: form.avatar || null,
        isParent: form.isParent,
        isAdmin: form.isAdmin,
        isActive: form.isActive,
        sortOrder: Number(form.sortOrder) || 0,
        username: form.isAdmin ? form.username : null,
      })
    }
    editing.value = null
    await load()
    session.loadMembers()
  } catch (e) {
    if (!e.cancelled) formError.value = e.message
  } finally {
    busy.value = false
  }
}

// ---- Reset PIN / password ---------------------------------------------------
const credTarget = ref(null)
const credKind = ref('pin')
const credValue = ref('')
const credError = ref('')
const credDone = ref('')
const credOpen = computed({ get: () => !!credTarget.value, set: (v) => !v && (credTarget.value = null) })

function openCred(u, kind) {
  credTarget.value = u
  credKind.value = kind
  credValue.value = ''
  credError.value = ''
}

async function saveCred() {
  credError.value = ''
  try {
    if (credKind.value === 'pin') await usersApi.resetPin(credTarget.value.id, credValue.value)
    else await usersApi.setPassword(credTarget.value.id, credValue.value)
    credDone.value = `${credKind.value === 'pin' ? 'PIN' : 'Password'} updated for ${credTarget.value.name}.`
    credTarget.value = null
    load()
  } catch (e) {
    if (!e.cancelled) credError.value = e.message
  }
}

async function unlock(u) {
  await usersApi.unlock(u.id)
  load()
}
</script>

<template>
  <div class="mx-auto" style="max-width: 1000px">
    <div class="d-flex justify-content-between align-items-center mb-3">
      <h1 class="h4 mb-0">Family members</h1>
      <button type="button" class="btn btn-primary" @click="openNew"><i class="fa-solid fa-user-plus me-1" /> Add member</button>
    </div>
    <div v-if="error" class="alert alert-danger">{{ error }}</div>
    <div v-if="credDone" class="alert alert-success alert-dismissible">
      {{ credDone }}
      <button type="button" class="btn-close" @click="credDone = ''" />
    </div>
    <div v-if="loading" class="text-center py-5"><span class="spinner-border" /></div>

    <div class="row g-3">
      <div v-for="u in users" :key="u.id" class="col-md-6">
        <div class="fo-card h-100 d-flex gap-3" :class="{ 'opacity-50': !u.isActive }">
          <MemberAvatar :member="u" :size="56" />
          <div class="flex-grow-1 min-w-0">
            <div class="d-flex align-items-center gap-2 flex-wrap">
              <span class="fw-semibold fs-5">{{ u.name }}</span>
              <span v-if="u.isAdmin" class="badge text-bg-dark">Admin</span>
              <span v-if="u.isParent" class="badge text-bg-primary">Parent</span>
              <span v-if="!u.isActive" class="badge text-bg-secondary">Inactive</span>
              <span v-if="u.isLockedOut" class="badge text-bg-danger">Locked</span>
            </div>
            <div v-if="u.username" class="small text-body-secondary">Username: {{ u.username }}</div>
            <div class="d-flex flex-wrap gap-2 mt-2">
              <button type="button" class="btn btn-sm btn-outline-primary" @click="openEdit(u)"><i class="fa-solid fa-pen me-1" />Edit</button>
              <button type="button" class="btn btn-sm btn-outline-secondary" @click="openCred(u, 'pin')"><i class="fa-solid fa-key me-1" />Reset PIN</button>
              <button v-if="u.isAdmin" type="button" class="btn btn-sm btn-outline-secondary" @click="openCred(u, 'password')">
                <i class="fa-solid fa-lock me-1" />Set password
              </button>
              <button v-if="u.isLockedOut" type="button" class="btn btn-sm btn-outline-danger" @click="unlock(u)">Unlock</button>
            </div>
          </div>
        </div>
      </div>
    </div>

    <AppModal v-model="editorOpen" :title="editing === 'new' ? 'Add family member' : `Edit ${form.name}`" :dismissible="false">
      <form id="user-form" @submit.prevent="save">
        <div class="row g-3">
          <div class="col-8">
            <label class="form-label" for="u-name">Name</label>
            <input id="u-name" v-model="form.name" class="form-control" maxlength="50" required />
          </div>
          <div class="col-4">
            <label class="form-label" for="u-av">Emoji</label>
            <input id="u-av" v-model="form.avatar" class="form-control" maxlength="4" />
          </div>
          <div class="col-12">
            <label class="form-label">Color</label>
            <ColorPicker v-model="form.color" />
          </div>
          <div v-if="editing === 'new'" class="col-6">
            <label class="form-label" for="u-pin">4-digit PIN</label>
            <input id="u-pin" v-model="form.pin" type="password" inputmode="numeric" maxlength="4" class="form-control" required autocomplete="off" />
          </div>
          <div class="col-12 d-flex flex-wrap gap-4">
            <div class="form-check form-switch">
              <input id="u-parent" v-model="form.isParent" class="form-check-input" type="checkbox" :disabled="form.isAdmin" />
              <label class="form-check-label" for="u-parent">Parent <span class="text-body-secondary small">(can assign &amp; verify chores)</span></label>
            </div>
            <div class="form-check form-switch">
              <input id="u-admin" v-model="form.isAdmin" class="form-check-input" type="checkbox" />
              <label class="form-check-label" for="u-admin">Administrator</label>
            </div>
            <div v-if="editing !== 'new'" class="form-check form-switch">
              <input id="u-active" v-model="form.isActive" class="form-check-input" type="checkbox" />
              <label class="form-check-label" for="u-active">Active</label>
            </div>
          </div>
          <template v-if="form.isAdmin">
            <div class="col-sm-6">
              <label class="form-label" for="u-user">Username</label>
              <input id="u-user" v-model="form.username" class="form-control" autocapitalize="off" required />
            </div>
            <div v-if="editing === 'new' || !editing.hasPassword" class="col-sm-6">
              <label class="form-label" for="u-pass">Password</label>
              <input id="u-pass" v-model="form.password" type="password" class="form-control" autocomplete="new-password" required minlength="8" />
            </div>
          </template>
          <div v-if="editing !== 'new'" class="col-4">
            <label class="form-label" for="u-sort">Sort order</label>
            <input id="u-sort" v-model.number="form.sortOrder" type="number" class="form-control" />
          </div>
        </div>
        <div v-if="formError" class="alert alert-danger mt-3 py-2">{{ formError }}</div>
      </form>
      <template #footer>
        <button type="button" class="btn btn-outline-secondary" @click="editing = null">Cancel</button>
        <button type="submit" form="user-form" class="btn btn-primary" :disabled="busy">Save</button>
      </template>
    </AppModal>

    <AppModal v-model="credOpen" :title="credKind === 'pin' ? `Reset PIN for ${credTarget?.name}` : `Set password for ${credTarget?.name}`" size="sm">
      <form id="cred-form" @submit.prevent="saveCred">
        <input
          v-model="credValue"
          :type="credKind === 'pin' ? 'password' : 'password'"
          :inputmode="credKind === 'pin' ? 'numeric' : 'text'"
          :maxlength="credKind === 'pin' ? 4 : 200"
          class="form-control form-control-lg"
          :placeholder="credKind === 'pin' ? 'New 4-digit PIN' : 'New password (8+ characters)'"
          autocomplete="new-password"
          required
        />
        <div v-if="credError" class="text-danger small mt-2">{{ credError }}</div>
      </form>
      <template #footer>
        <button type="submit" form="cred-form" class="btn btn-primary">Save</button>
      </template>
    </AppModal>
  </div>
</template>
