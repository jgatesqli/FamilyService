<script setup>
import { ref, watch, onMounted, onUnmounted } from 'vue'

// Large on-screen keypad for 4-digit PINs. Emits "submit" with the PIN once 4 digits are entered.
const props = defineProps({
  error: { type: String, default: '' },
  busy: { type: Boolean, default: false },
  length: { type: Number, default: 4 },
})
const emit = defineEmits(['submit'])

const pin = ref('')

function press(digit) {
  if (props.busy || pin.value.length >= props.length) return
  pin.value += digit
  if (pin.value.length === props.length) emit('submit', pin.value)
}

function backspace() {
  pin.value = pin.value.slice(0, -1)
}

function clear() {
  pin.value = ''
}

// Clear after a failed attempt so the user can retype.
watch(
  () => props.error,
  (e) => {
    if (e) pin.value = ''
  },
)

// Physical keyboards work too.
function onKeydown(e) {
  if (/^\d$/.test(e.key)) press(e.key)
  else if (e.key === 'Backspace') backspace()
}
onMounted(() => document.addEventListener('keydown', onKeydown))
onUnmounted(() => document.removeEventListener('keydown', onKeydown))

defineExpose({ clear })
</script>

<template>
  <div class="pin-pad mx-auto">
    <div class="d-flex justify-content-center gap-3 mb-3" aria-live="polite">
      <span v-for="i in length" :key="i" class="pin-dot" :class="{ filled: pin.length >= i }" />
    </div>
    <div v-if="error" class="text-danger text-center small mb-2" role="alert">{{ error }}</div>
    <div class="pin-grid">
      <button v-for="d in ['1', '2', '3', '4', '5', '6', '7', '8', '9']" :key="d" type="button" class="btn btn-outline-secondary pin-key" :disabled="busy" @click="press(d)">
        {{ d }}
      </button>
      <button type="button" class="btn btn-link pin-key text-secondary" :disabled="busy" aria-label="Clear" @click="clear">
        <i class="fa-solid fa-xmark" />
      </button>
      <button type="button" class="btn btn-outline-secondary pin-key" :disabled="busy" @click="press('0')">0</button>
      <button type="button" class="btn btn-link pin-key text-secondary" :disabled="busy" aria-label="Backspace" @click="backspace">
        <i class="fa-solid fa-delete-left" />
      </button>
    </div>
    <div v-if="busy" class="text-center mt-2"><span class="spinner-border spinner-border-sm" /></div>
  </div>
</template>

<style scoped>
.pin-pad {
  max-width: 300px;
}
.pin-dot {
  width: 18px;
  height: 18px;
  border-radius: 50%;
  border: 2px solid var(--bs-secondary);
}
.pin-dot.filled {
  background: var(--bs-primary);
  border-color: var(--bs-primary);
}
.pin-grid {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
  gap: 0.75rem;
}
.pin-key {
  height: 68px;
  font-size: 1.75rem;
  border-radius: var(--fo-sketch-radius);
}
</style>
