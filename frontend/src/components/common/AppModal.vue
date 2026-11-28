<script setup>
import { computed, onUnmounted, watch } from 'vue'
import { useModalGuard } from '@/composables/useUiGuards'

// Lightweight Bootstrap-styled modal driven by v-model (no Bootstrap JS needed).
const props = defineProps({
  modelValue: { type: Boolean, default: false },
  title: { type: String, default: '' },
  size: { type: String, default: '' }, // '', 'sm', 'lg', 'xl'
  // Close when clicking the backdrop / pressing Escape. Turn off for forms with unsaved input.
  dismissible: { type: Boolean, default: true },
  fullscreenMobile: { type: Boolean, default: true },
  zIndex: { type: Number, default: 1055 },
})
const emit = defineEmits(['update:modelValue', 'close'])

useModalGuard(computed(() => props.modelValue))

function close() {
  emit('update:modelValue', false)
  emit('close')
}

function onKeydown(e) {
  if (e.key === 'Escape' && props.dismissible) close()
}

watch(
  () => props.modelValue,
  (open) => {
    if (open) {
      document.addEventListener('keydown', onKeydown)
      document.body.classList.add('modal-open')
    } else {
      document.removeEventListener('keydown', onKeydown)
      document.body.classList.remove('modal-open')
    }
  },
  { immediate: true },
)

onUnmounted(() => {
  document.removeEventListener('keydown', onKeydown)
  document.body.classList.remove('modal-open')
})
</script>

<template>
  <Teleport to="body">
    <Transition name="fade">
      <div
        v-if="modelValue"
        class="modal d-block app-modal"
        :style="{ zIndex }"
        tabindex="-1"
        role="dialog"
        aria-modal="true"
        @click.self="dismissible && close()"
      >
        <div
          class="modal-dialog modal-dialog-centered modal-dialog-scrollable"
          :class="[size ? `modal-${size}` : '', fullscreenMobile ? 'modal-fullscreen-sm-down' : '']"
        >
          <div class="modal-content shadow-lg">
            <div v-if="title || $slots.header" class="modal-header">
              <slot name="header">
                <h5 class="modal-title">{{ title }}</h5>
              </slot>
              <button type="button" class="btn-close" aria-label="Close" @click="close" />
            </div>
            <div class="modal-body">
              <slot />
            </div>
            <div v-if="$slots.footer" class="modal-footer">
              <slot name="footer" />
            </div>
          </div>
        </div>
      </div>
    </Transition>
    <div v-if="modelValue" class="modal-backdrop fade show" :style="{ zIndex: zIndex - 5 }" />
  </Teleport>
</template>
