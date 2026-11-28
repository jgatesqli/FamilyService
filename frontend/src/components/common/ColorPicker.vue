<script setup>
import { MEMBER_COLORS } from '@/utils/format'

const model = defineModel({ type: String, default: '#1971c2' })
defineProps({ id: { type: String, default: undefined } })
</script>

<template>
  <div class="d-flex flex-wrap align-items-center gap-2">
    <button
      v-for="c in MEMBER_COLORS"
      :key="c"
      type="button"
      class="swatch"
      :class="{ active: model?.toLowerCase() === c }"
      :style="{ background: c }"
      :aria-label="`Color ${c}`"
      @click="model = c"
    />
    <input :id="id" v-model="model" type="color" class="form-control form-control-color" title="Custom color" />
  </div>
</template>

<style scoped>
.swatch {
  width: 34px;
  height: 34px;
  border-radius: 50%;
  border: 3px solid transparent;
  outline: 1px solid var(--bs-border-color);
}
.swatch.active {
  border-color: var(--bs-body-bg);
  outline: 3px solid var(--bs-primary);
}
</style>
