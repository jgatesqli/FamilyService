<script setup>
// "Sparky reached level 12!" with a burst of stars, and any trick just learned. Tap anywhere to close.
// celebration: { name, level, tricks: [{ id, name }] } or null.
defineProps({ celebration: { type: Object, default: null } })
const emit = defineEmits(['close'])
</script>

<template>
  <Transition name="pop">
    <div v-if="celebration" class="level-up" role="status" @click="emit('close')">
      <div class="level-up-card">
        <div class="stars" aria-hidden="true">
          <i v-for="n in 8" :key="n" class="fa-solid fa-star" :style="{ '--a': `${n * 45}deg` }" />
        </div>
        <div class="level-up-title">Level {{ celebration.level }}!</div>
        <div class="fs-5">{{ celebration.name }} reached level {{ celebration.level }}!</div>
        <div v-for="t in celebration.tricks" :key="t.id" class="mt-2 fw-semibold">
          <i class="fa-solid fa-wand-magic-sparkles me-1" />New trick: {{ t.name }}
        </div>
      </div>
    </div>
  </Transition>
</template>

<style scoped>
.level-up {
  position: fixed;
  inset: 0;
  z-index: 1080;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 1rem;
  background: rgba(0, 0, 0, 0.35);
}
.level-up-card {
  position: relative;
  max-width: 420px;
  padding: 2rem 2.5rem;
  border-radius: 1.25rem;
  background: var(--bs-body-bg);
  text-align: center;
  box-shadow: 0 10px 40px rgba(0, 0, 0, 0.35);
}
.level-up-title {
  font-size: 2.6rem;
  font-weight: 800;
  color: #7048e8;
}
.stars {
  position: absolute;
  left: 50%;
  top: 50%;
  pointer-events: none;
}
.stars i {
  position: absolute;
  color: #fcc419;
  font-size: 1.4rem;
  animation: star-burst 1.2s ease-out forwards;
}
@keyframes star-burst {
  from {
    opacity: 1;
    transform: rotate(var(--a)) translateY(0) scale(0.5);
  }
  to {
    opacity: 0;
    transform: rotate(var(--a)) translateY(-160px) scale(1.2);
  }
}
.pop-enter-active {
  transition: opacity 0.2s ease;
}
.pop-enter-active .level-up-card {
  animation: pop-in 0.4s cubic-bezier(0.34, 1.56, 0.64, 1);
}
.pop-leave-active {
  transition: opacity 0.3s ease;
}
.pop-enter-from,
.pop-leave-to {
  opacity: 0;
}
@keyframes pop-in {
  from {
    transform: scale(0.6);
  }
  to {
    transform: scale(1);
  }
}
@media (prefers-reduced-motion: reduce) {
  .stars {
    display: none;
  }
}
</style>
