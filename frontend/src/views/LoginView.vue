<script setup>
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import MemberPicker from '@/components/common/MemberPicker.vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import PinPad from '@/components/common/PinPad.vue'
import { useSession } from '@/stores/session'
import { startRealtime } from '@/composables/useRealtime'

const session = useSession()
const router = useRouter()
const route = useRoute()

const selected = ref(null)
const error = ref('')
const busy = ref(false)
const adminMode = ref(false)
const username = ref('')
const password = ref('')

function done() {
  startRealtime()
  router.replace(route.query.redirect || { name: 'home' })
}

async function loginPin(pin) {
  busy.value = true
  error.value = ''
  try {
    await session.loginPin(selected.value.id, pin)
    done()
  } catch (e) {
    error.value = e.message
  } finally {
    busy.value = false
  }
}

async function loginPassword() {
  busy.value = true
  error.value = ''
  try {
    await session.loginPassword(username.value, password.value)
    done()
  } catch (e) {
    error.value = e.message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div class="login-page d-flex align-items-center justify-content-center p-3">
    <div class="fo-card login-card w-100 p-4">
      <div class="text-center mb-4">
        <img src="/favicon.svg" alt="" width="56" height="56" class="mb-2" />
        <h1 class="h3 mb-0">{{ session.householdName || 'Family Organizer' }}</h1>
      </div>

      <template v-if="adminMode">
        <form @submit.prevent="loginPassword">
          <h2 class="h5 mb-3">Administrator login</h2>
          <div class="mb-3">
            <label class="form-label" for="login-user">Username</label>
            <input id="login-user" v-model="username" class="form-control form-control-lg" autocomplete="username" autocapitalize="off" required />
          </div>
          <div class="mb-3">
            <label class="form-label" for="login-pass">Password</label>
            <input id="login-pass" v-model="password" type="password" class="form-control form-control-lg" autocomplete="current-password" required />
          </div>
          <div v-if="error" class="alert alert-danger py-2">{{ error }}</div>
          <button type="submit" class="btn btn-primary btn-lg w-100" :disabled="busy">Log in</button>
        </form>
        <div class="text-center mt-3">
          <button type="button" class="btn btn-link" @click="(adminMode = false), (error = '')">Use a PIN instead</button>
        </div>
      </template>

      <template v-else-if="!selected">
        <h2 class="h5 text-center mb-3">Who are you?</h2>
        <MemberPicker :members="session.members" @select="selected = $event" />
        <div class="text-center mt-4">
          <button type="button" class="btn btn-link btn-sm" @click="(adminMode = true), (error = '')">Administrator login</button>
        </div>
      </template>

      <template v-else>
        <div class="text-center mb-3">
          <MemberAvatar :member="selected" :size="72" />
          <h2 class="h5 mt-2">Hi {{ selected.name }}! Enter your PIN</h2>
        </div>
        <PinPad :error="error" :busy="busy" @submit="loginPin" />
        <div class="text-center mt-3">
          <button type="button" class="btn btn-link" @click="(selected = null), (error = '')">Not {{ selected.name }}?</button>
        </div>
      </template>
    </div>
  </div>
</template>

<style scoped>
.login-page {
  min-height: 100vh;
}
.login-card {
  max-width: 640px;
}
</style>
