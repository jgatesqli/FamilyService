<script setup>
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import { useSession } from '@/stores/session'

// Toggle family members on/off (v-model = array of user ids). None selected = whole family.
const model = defineModel({ type: Array, default: () => [] })
const session = useSession()

function toggle(id) {
  model.value = model.value.includes(id) ? model.value.filter((x) => x !== id) : [...model.value, id]
}
</script>

<template>
  <div class="d-flex flex-wrap gap-2">
    <button
      v-for="m in session.members"
      :key="m.id"
      type="button"
      class="member-toggle btn d-flex align-items-center gap-2"
      :class="{ selected: model.includes(m.id) }"
      :style="model.includes(m.id) ? { borderColor: m.color, background: m.color + '22' } : null"
      :aria-pressed="model.includes(m.id)"
      @click="toggle(m.id)"
    >
      <MemberAvatar :member="m" :size="28" />
      <span>{{ m.name }}</span>
      <i v-if="model.includes(m.id)" class="fa-solid fa-check small" :style="{ color: m.color }" />
    </button>
  </div>
  <div class="form-text">{{ model.length ? '' : 'No one selected — shown as a whole-family event.' }}</div>
</template>

<style scoped>
.member-toggle {
  border: 2px solid var(--bs-border-color);
  border-radius: 2rem;
  padding: 0.3rem 0.8rem 0.3rem 0.35rem;
  min-height: 44px;
}
</style>
