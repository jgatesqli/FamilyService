<script setup>
import { ref, watch } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import PinPad from '@/components/common/PinPad.vue'
import { petsApi } from '@/api/pets'

// Releasing a pet is permanent: first a plain-words warning, then the person releasing enters their own PIN
// (on every device; a wrong PIN counts toward the normal lockout).
const props = defineProps({
  modelValue: { type: Boolean, default: false },
  pet: { type: Object, default: null },
})
const emit = defineEmits(['update:modelValue', 'released'])

const step = ref('confirm') // 'confirm' | 'pin'
const error = ref('')
const busy = ref(false)

watch(
  () => props.modelValue,
  (open) => {
    if (open) {
      step.value = 'confirm'
      error.value = ''
    }
  },
)

const close = () => emit('update:modelValue', false)

async function submit(pin) {
  busy.value = true
  error.value = ''
  try {
    await petsApi.release(props.pet.id, pin)
    emit('released', props.pet)
    close()
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <AppModal :model-value="modelValue" :title="pet ? `Release ${pet.name}?` : ''" size="sm" @update:model-value="emit('update:modelValue', $event)">
    <template v-if="pet && step === 'confirm'">
      <p class="fs-5 mb-2">
        Releasing {{ pet.name }} is <strong>permanent</strong>.
      </p>
      <p class="mb-0">{{ pet.name }} and all their levels will be gone forever and you won't get any coins back.</p>
    </template>
    <template v-else-if="pet">
      <p class="text-center mb-2">Enter <strong>your</strong> PIN to release {{ pet.name }}.</p>
      <PinPad :error="error" :busy="busy" @submit="submit" />
      <div v-if="error" class="text-danger small text-center mt-2">{{ error }}</div>
    </template>
    <template #footer>
      <button type="button" class="btn btn-primary" autofocus @click="close">Cancel</button>
      <button v-if="step === 'confirm'" type="button" class="btn btn-outline-danger" @click="step = 'pin'">Release forever</button>
    </template>
  </AppModal>
</template>
