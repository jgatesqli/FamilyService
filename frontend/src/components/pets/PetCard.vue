<script setup>
import { computed, ref } from 'vue'
import PetSprite from './PetSprite.vue'
import { TRICKS } from './catalog'

// A store card for one pet (a species in one skin). It stands still until hovered (then walks in place);
// tapping it opens the showcase with its tricks.
const props = defineProps({
  pet: { type: Object, required: true }, // a STORE_PETS entry
  price: { type: Number, default: null },
  // Why adopting isn't possible right now (shown instead of the button), e.g. "You have Max".
  blockedReason: { type: String, default: '' },
})
const emit = defineEmits(['adopt', 'show'])

const hovered = ref(false)
const trickCount = computed(() => (TRICKS[props.pet.species] || []).length)
</script>

<template>
  <div
    class="fo-card pet-card"
    role="button"
    tabindex="0"
    @mouseenter="hovered = true"
    @mouseleave="hovered = false"
    @click="emit('show', pet)"
    @keydown.enter="emit('show', pet)"
  >
    <div class="pet-portrait">
      <PetSprite :species="pet.species" :skin="pet.skin" :walking="hovered" :size="120" />
    </div>
    <div class="fw-semibold fs-5">{{ pet.skinName }}</div>
    <div class="small text-body-secondary flex-grow-1">{{ pet.blurb }}</div>
    <div class="small text-primary-emphasis mt-1"><i class="fa-solid fa-wand-magic-sparkles me-1" />{{ trickCount }} tricks · tap to see</div>
    <div class="d-flex justify-content-between align-items-center mt-2">
      <span class="price"><i class="fa-solid fa-coins me-1" />{{ price ?? '—' }}</span>
      <span v-if="blockedReason" class="small text-body-secondary text-end">{{ blockedReason }}</span>
      <button v-else type="button" class="btn btn-sm btn-primary" :disabled="price == null" @click.stop="emit('adopt', pet)">Adopt</button>
    </div>
  </div>
</template>

<style scoped>
.pet-card {
  display: flex;
  flex-direction: column;
  cursor: pointer;
  transition: transform 0.15s ease;
}
.pet-card:hover {
  transform: translateY(-2px);
}
.pet-portrait {
  display: flex;
  justify-content: center;
  padding: 0.75rem 0 0.5rem;
  margin-bottom: 0.5rem;
  border-radius: 0.5rem;
  background: var(--bs-tertiary-bg);
}
.price {
  font-weight: 600;
  color: var(--bs-warning-text-emphasis);
}
</style>
