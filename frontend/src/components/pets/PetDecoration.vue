<script setup>
import { computed } from 'vue'

// A habitat decoration drawn in SVG, standing on the ground (its bottom edge). size is the pet size in the scene;
// each item is sized relative to it so a tree towers over a pet and a rock doesn't.
const props = defineProps({
  item: { type: String, required: true },
  size: { type: Number, default: 110 },
  flipped: { type: Boolean, default: false },
})

// w, h: size as a fraction of the pet size; vw, vh: the drawing's viewBox.
const SHAPES = {
  'small-rock': { w: 0.35, h: 0.2, vw: 70, vh: 40 },
  'big-rock': { w: 0.8, h: 0.55, vw: 80, vh: 55 },
  bush: { w: 0.6, h: 0.45, vw: 80, vh: 60 },
  flowers: { w: 0.45, h: 0.4, vw: 60, vh: 54 },
  mushroom: { w: 0.35, h: 0.4, vw: 50, vh: 56 },
  log: { w: 0.75, h: 0.3, vw: 100, vh: 40 },
  cactus: { w: 0.45, h: 0.75, vw: 60, vh: 100 },
  hydrant: { w: 0.3, h: 0.5, vw: 40, vh: 66 },
  fence: { w: 1.3, h: 0.5, vw: 130, vh: 50 },
  web: { w: 0.9, h: 0.9, vw: 100, vh: 100 },
  snowman: { w: 0.6, h: 0.95, vw: 60, vh: 95 },
  'pine-tree': { w: 1.0, h: 1.9, vw: 60, vh: 114 },
  'oak-tree': { w: 1.4, h: 1.8, vw: 100, vh: 128 },
  'palm-tree': { w: 1.2, h: 1.9, vw: 80, vh: 126 },
  pond: { w: 1.4, h: 0.3, vw: 140, vh: 30 },
  'pet-house': { w: 1.0, h: 0.95, vw: 100, vh: 95 },
}
const shape = computed(() => SHAPES[props.item] || SHAPES['small-rock'])
const width = computed(() => Math.round(shape.value.w * props.size))
const height = computed(() => Math.round(shape.value.h * props.size))
</script>

<template>
  <svg
    class="decoration"
    :viewBox="`0 0 ${shape.vw} ${shape.vh}`"
    :width="width"
    :height="height"
    preserveAspectRatio="xMidYMax meet"
    :style="flipped ? { transform: 'scaleX(-1)' } : null"
    aria-hidden="true"
  >
    <g v-if="item === 'small-rock'">
      <path d="M6 40 Q4 22 22 16 Q40 8 56 18 Q68 26 64 40 Z" fill="#9aa1a8" />
      <path d="M18 22 Q30 15 42 18" stroke="#c3c8cd" stroke-width="3" fill="none" stroke-linecap="round" />
    </g>
    <g v-else-if="item === 'big-rock'">
      <path d="M2 55 Q0 30 18 18 Q34 4 54 10 Q76 18 78 40 L78 55 Z" fill="#868e96" />
      <path d="M20 22 Q34 12 50 15" stroke="#adb5bd" stroke-width="4" fill="none" stroke-linecap="round" />
      <path d="M50 35 l8 6 M30 40 l-6 6" stroke="#6c757d" stroke-width="2.5" stroke-linecap="round" />
    </g>
    <g v-else-if="item === 'bush'">
      <circle cx="22" cy="40" r="18" fill="#2f9e44" />
      <circle cx="58" cy="40" r="18" fill="#2f9e44" />
      <circle cx="40" cy="28" r="22" fill="#37b24d" />
      <rect x="6" y="44" width="68" height="16" rx="8" fill="#2b8a3e" />
      <circle cx="32" cy="22" r="5" fill="#51cf66" />
    </g>
    <g v-else-if="item === 'flowers'">
      <path v-for="x in [12, 24, 36, 48]" :key="x" :d="`M${x} 54 Q${x + 2} 38 ${x} 26`" stroke="#2f9e44" stroke-width="3" fill="none" />
      <g v-for="(f, i) in [[12, 22, '#f06595'], [24, 18, '#fcc419'], [36, 24, '#845ef7'], [48, 20, '#ff6b6b']]" :key="i">
        <circle v-for="a in [0, 72, 144, 216, 288]" :key="a" :cx="f[0] + 6 * Math.cos((a * Math.PI) / 180)" :cy="f[1] + 6 * Math.sin((a * Math.PI) / 180)" r="4.5" :fill="f[2]" />
        <circle :cx="f[0]" :cy="f[1]" r="3.5" fill="#fff3bf" />
      </g>
      <ellipse cx="30" cy="52" rx="26" ry="4" fill="#2b8a3e" />
    </g>
    <g v-else-if="item === 'mushroom'">
      <rect x="18" y="26" width="14" height="30" rx="6" fill="#f8f0e3" />
      <path d="M2 30 Q4 4 25 4 Q46 4 48 30 Z" fill="#e03131" />
      <circle cx="16" cy="16" r="4" fill="#fff" />
      <circle cx="31" cy="11" r="3" fill="#fff" />
      <circle cx="37" cy="22" r="3.5" fill="#fff" />
    </g>
    <g v-else-if="item === 'log'">
      <rect x="8" y="6" width="84" height="34" rx="6" fill="#8d5a2b" />
      <path d="M20 14 h40 M30 26 h50" stroke="#6f4520" stroke-width="2.5" stroke-linecap="round" />
      <ellipse cx="88" cy="23" rx="10" ry="17" fill="#c08a52" />
      <ellipse cx="88" cy="23" rx="5" ry="9" fill="#a06d3a" />
    </g>
    <g v-else-if="item === 'cactus'">
      <rect x="22" y="10" width="16" height="90" rx="8" fill="#2f9e44" />
      <path d="M22 52 h-8 a6 6 0 0 1 -6 -6 v-18 a5 5 0 0 1 10 0 v14 h4" fill="#2f9e44" />
      <path d="M38 42 h8 a6 6 0 0 0 6 -6 v-14 a5 5 0 0 0 -10 0 v10 h-4" fill="#2f9e44" />
      <path d="M30 18 v76" stroke="#2b8a3e" stroke-width="2" />
      <circle cx="30" cy="10" r="4" fill="#f06595" />
    </g>
    <g v-else-if="item === 'hydrant'">
      <rect x="8" y="58" width="24" height="8" rx="2" fill="#a51111" />
      <rect x="10" y="20" width="20" height="40" rx="4" fill="#e03131" />
      <rect x="2" y="32" width="36" height="9" rx="4" fill="#c92a2a" />
      <path d="M10 20 Q20 4 30 20 Z" fill="#c92a2a" />
      <circle cx="20" cy="8" r="3" fill="#a51111" />
      <circle cx="20" cy="46" r="4" fill="#fa5252" />
    </g>
    <g v-else-if="item === 'fence'">
      <rect x="0" y="18" width="130" height="6" fill="#f1f3f5" stroke="#ced4da" />
      <rect x="0" y="36" width="130" height="6" fill="#f1f3f5" stroke="#ced4da" />
      <path v-for="x in [4, 28, 52, 76, 100, 124]" :key="x" :d="`M${x - 1} 50 V8 l7 -7 l7 7 V50 Z`" :transform="`translate(-6 0)`" fill="#f8f9fa" stroke="#ced4da" />
    </g>
    <g v-else-if="item === 'web'" fill="none" stroke="#adb5bd" stroke-width="1.6">
      <path d="M0 0 L100 100 M0 0 L100 40 M0 0 L40 100 M0 0 L100 0 M0 0 L0 100" />
      <path v-for="r in [20, 40, 60, 80]" :key="r" :d="`M${r} 0 Q${r * 0.75} ${r * 0.35} ${r * 0.85} ${r * 0.85} Q${r * 0.35} ${r * 0.75} 0 ${r}`" />
    </g>
    <g v-else-if="item === 'snowman'">
      <circle cx="30" cy="74" r="20" fill="#f8f9fa" stroke="#dee2e6" />
      <circle cx="30" cy="42" r="15" fill="#f8f9fa" stroke="#dee2e6" />
      <circle cx="30" cy="17" r="11" fill="#f8f9fa" stroke="#dee2e6" />
      <rect x="20" y="2" width="20" height="6" fill="#343a40" />
      <rect x="15" y="7" width="30" height="3" fill="#343a40" />
      <circle cx="26" cy="15" r="1.6" fill="#343a40" />
      <circle cx="34" cy="15" r="1.6" fill="#343a40" />
      <path d="M30 19 l9 2 l-9 2 Z" fill="#f76707" />
      <path d="M18 28 Q30 34 42 28 l2 4 Q30 40 16 32 Z" fill="#e03131" />
      <circle cx="30" cy="40" r="1.8" fill="#343a40" />
      <circle cx="30" cy="48" r="1.8" fill="#343a40" />
    </g>
    <g v-else-if="item === 'pine-tree'">
      <rect x="25" y="96" width="10" height="18" fill="#8d5a2b" />
      <path d="M30 4 L50 40 H10 Z" fill="#2b8a3e" />
      <path d="M30 26 L56 70 H4 Z" fill="#2f9e44" />
      <path d="M30 50 L60 100 H0 Z" fill="#37b24d" />
    </g>
    <g v-else-if="item === 'oak-tree'">
      <path d="M42 128 L44 70 Q34 60 28 62 M58 128 L56 70 Q68 58 72 62" fill="#8d5a2b" stroke="#8d5a2b" stroke-width="3" />
      <rect x="42" y="66" width="16" height="62" fill="#8d5a2b" />
      <circle cx="30" cy="50" r="26" fill="#2f9e44" />
      <circle cx="70" cy="50" r="26" fill="#2f9e44" />
      <circle cx="50" cy="30" r="30" fill="#37b24d" />
      <circle cx="40" cy="22" r="8" fill="#51cf66" />
    </g>
    <g v-else-if="item === 'palm-tree'">
      <path d="M38 126 Q34 80 44 30" stroke="#a9773e" stroke-width="9" fill="none" stroke-linecap="round" />
      <path d="M44 30 Q20 14 2 34 Q22 24 44 32" fill="#2f9e44" />
      <path d="M44 30 Q66 12 80 30 Q60 24 44 32" fill="#37b24d" />
      <path d="M44 30 Q34 2 14 6 Q34 12 44 30" fill="#2b8a3e" />
      <path d="M44 30 Q58 2 74 8 Q56 14 44 30" fill="#2f9e44" />
      <circle cx="42" cy="36" r="4" fill="#8d5a2b" />
      <circle cx="49" cy="35" r="4" fill="#8d5a2b" />
    </g>
    <g v-else-if="item === 'pond'">
      <ellipse cx="70" cy="18" rx="68" ry="11" fill="#74c0fc" stroke="#4dabf7" stroke-width="2" />
      <ellipse cx="54" cy="15" rx="30" ry="4" fill="#a5d8ff" />
      <path d="M96 18 a7 4 0 1 0 0.1 0 Z M96 18 l7 -2" fill="#40c057" />
      <circle cx="40" cy="20" r="2.5" fill="#f783ac" />
    </g>
    <g v-else-if="item === 'pet-house'">
      <rect x="14" y="40" width="72" height="55" fill="#e8590c" />
      <path d="M4 44 L50 6 L96 44 Z" fill="#a61e4d" />
      <path d="M36 95 V70 a14 14 0 0 1 28 0 V95 Z" fill="#5c2d0e" />
      <rect x="40" y="48" width="20" height="8" rx="2" fill="#fff3bf" />
    </g>
  </svg>
</template>

<style scoped>
.decoration {
  display: block;
  overflow: visible;
}
</style>
