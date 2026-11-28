<script setup>
import MemberAvatar from './MemberAvatar.vue'

// Big tappable member tiles (login screen, "who are you?" prompts).
defineProps({
  members: { type: Array, required: true },
  selectedId: { type: String, default: null },
})
const emit = defineEmits(['select'])
</script>

<template>
  <div class="member-picker">
    <button
      v-for="m in members"
      :key="m.id"
      type="button"
      class="member-tile btn"
      :class="{ active: m.id === selectedId }"
      @click="emit('select', m)"
    >
      <MemberAvatar :member="m" :size="64" />
      <span class="mt-2 fw-semibold text-truncate w-100">{{ m.name }}</span>
    </button>
  </div>
</template>

<style scoped>
.member-picker {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(110px, 1fr));
  gap: 0.75rem;
}
.member-tile {
  display: flex;
  flex-direction: column;
  align-items: center;
  padding: 0.9rem 0.5rem;
  border-radius: var(--fo-sketch-radius);
  border: 2px solid transparent;
  background: var(--bs-tertiary-bg);
}
.member-tile:hover {
  border-color: var(--bs-border-color);
}
.member-tile.active {
  border-color: var(--bs-primary);
}
</style>
