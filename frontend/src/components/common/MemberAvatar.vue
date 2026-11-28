<script setup>
import { computed } from 'vue'
import { contrastText, initials } from '@/utils/format'

const props = defineProps({
  member: { type: Object, default: null },
  size: { type: Number, default: 36 },
  // Show a "family" avatar when no member is given.
  familyColor: { type: String, default: '#6c757d' },
})

const color = computed(() => props.member?.color || props.familyColor)
const label = computed(() => props.member?.avatar || (props.member ? initials(props.member.name) : ''))
</script>

<template>
  <span
    class="member-avatar"
    :title="member?.name || 'Family'"
    :style="{
      width: size + 'px',
      height: size + 'px',
      fontSize: (member?.avatar ? size * 0.55 : size * 0.4) + 'px',
      background: color,
      color: contrastText(color),
    }"
  >
    <template v-if="member">{{ label }}</template>
    <i v-else class="fa-solid fa-house" />
  </span>
</template>

<style scoped>
.member-avatar {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  border-radius: 50%;
  font-weight: 600;
  flex-shrink: 0;
  user-select: none;
  line-height: 1;
}
</style>
