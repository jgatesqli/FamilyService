<script setup>
import { computed, ref, watch } from 'vue'
import AppModal from './AppModal.vue'
import PinPad from './PinPad.vue'
import MemberPicker from './MemberPicker.vue'
import MemberAvatar from './MemberAvatar.vue'
import { useAuthPrompt } from '@/stores/authPrompt'
import { useSession } from '@/stores/session'
import { startRealtime } from '@/composables/useRealtime'

// Global prompt answering the API client's auth challenges (see api/client.js).
const prompt = useAuthPrompt()
const session = useSession()

const open = computed({
  get: () => !!prompt.mode,
  set: (v) => {
    if (!v) prompt.cancel()
  },
})

const selected = ref(null)
const error = ref('')
const busy = ref(false)
const username = ref('')
const password = ref('')

watch(
  () => prompt.mode,
  () => {
    selected.value = null
    error.value = ''
    busy.value = false
    password.value = ''
    username.value = ''
  },
)

const title = computed(() => {
  if (prompt.title) return prompt.title
  if (prompt.mode === 'login') return selected.value ? `Hi ${selected.value.name}! Enter your PIN` : 'Who are you?'
  if (prompt.mode === 'pin') return 'Confirm with your PIN'
  return 'Administrator password'
})

async function loginWithPin(pin) {
  busy.value = true
  error.value = ''
  try {
    await session.loginPin(selected.value.id, pin)
    startRealtime()
    prompt.finish({ userId: selected.value.id, pin })
  } catch (e) {
    error.value = e.message
  } finally {
    busy.value = false
  }
}

// The server checks the PIN when the original request is retried.
function confirmPin(pin) {
  prompt.finish({ pin })
}

async function unlockAdmin() {
  busy.value = true
  error.value = ''
  try {
    await session.loginPassword(username.value, password.value)
    startRealtime()
    prompt.finish(true)
  } catch (e) {
    error.value = e.message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <AppModal v-model="open" :title="title" :z-index="1080" :fullscreen-mobile="false">
    <template v-if="prompt.mode === 'login'">
      <MemberPicker v-if="!selected" :members="session.members" @select="selected = $event" />
      <template v-else>
        <div class="text-center mb-3">
          <MemberAvatar :member="selected" :size="56" />
        </div>
        <PinPad :error="error" :busy="busy" @submit="loginWithPin" />
        <div class="text-center mt-3">
          <button type="button" class="btn btn-link" @click="selected = null">Not {{ selected.name }}?</button>
        </div>
      </template>
    </template>

    <template v-else-if="prompt.mode === 'pin'">
      <div class="text-center mb-3">
        <MemberAvatar :member="session.user" :size="56" />
        <div class="mt-2 text-body-secondary">{{ session.user?.name }}</div>
      </div>
      <PinPad :error="error" :busy="busy" @submit="confirmPin" />
    </template>

    <form v-else-if="prompt.mode === 'password'" @submit.prevent="unlockAdmin">
      <p class="text-body-secondary small">Admin settings need the administrator username and password.</p>
      <div class="mb-3">
        <label class="form-label" for="ap-user">Username</label>
        <input id="ap-user" v-model="username" class="form-control form-control-lg" autocomplete="username" autocapitalize="off" required />
      </div>
      <div class="mb-3">
        <label class="form-label" for="ap-pass">Password</label>
        <input id="ap-pass" v-model="password" type="password" class="form-control form-control-lg" autocomplete="current-password" required />
      </div>
      <div v-if="error" class="alert alert-danger py-2">{{ error }}</div>
      <button type="submit" class="btn btn-primary btn-lg w-100" :disabled="busy">
        <span v-if="busy" class="spinner-border spinner-border-sm me-2" />Unlock
      </button>
    </form>
  </AppModal>
</template>
