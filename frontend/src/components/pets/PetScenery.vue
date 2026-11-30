<script setup>
import { computed } from 'vue'
import { useWeather } from '@/stores/weather'

// The sky and ground behind a habitat. background is a theme id (see BACKGROUNDS); 'auto' follows the live
// weather (rain, snow, clouds), the season and day/night. Rain, snow and leaves are light CSS particles that stop
// for "reduce motion".
const props = defineProps({
  background: { type: String, default: 'auto' },
})

const weather = useWeather()

const RAIN = (c) => (c >= 51 && c <= 67) || (c >= 80 && c <= 82) || c >= 95
const SNOW = (c) => (c >= 71 && c <= 77) || c === 85 || c === 86
const CLOUDY = (c) => c === 3 || c === 45 || c === 48

function season(month) {
  if (month === 11 || month <= 1) return 'winter'
  if (month <= 4) return 'sunny' // spring
  if (month <= 7) return 'summer'
  return 'fall'
}

/** { theme, night, clouds } for the background setting right now. */
const scene = computed(() => {
  if (props.background !== 'auto') return { theme: props.background, night: false, clouds: props.background === 'rainy' }
  const current = weather.current
  const code = current?.weatherCode
  const night = current ? !current.isDay : new Date().getHours() < 6 || new Date().getHours() >= 20
  if (code != null && RAIN(code)) return { theme: 'rainy', night, clouds: true }
  if (code != null && SNOW(code)) return { theme: 'snowy', night, clouds: true }
  return { theme: season(new Date().getMonth()), night, clouds: code != null && CLOUDY(code) }
})

// Particles: positions and timings are random but fixed per render so they don't jump around.
const rand = (min, max) => min + Math.random() * (max - min)
const particles = computed(() => {
  const kind = { rainy: 'rain', snowy: 'snow', fall: 'leaf' }[scene.value.theme]
  if (!kind) return []
  const count = kind === 'rain' ? 40 : kind === 'snow' ? 30 : 12
  return Array.from({ length: count }, (_, i) => ({
    id: i,
    kind,
    style: {
      left: `${rand(0, 100)}%`,
      animationDelay: `${-rand(0, 8)}s`,
      animationDuration: `${kind === 'rain' ? rand(0.6, 1) : kind === 'snow' ? rand(5, 9) : rand(6, 10)}s`,
      '--drift': `${rand(-40, 40)}px`,
      '--leaf': ['#e8590c', '#f08c00', '#c92a2a', '#fab005'][i % 4],
    },
  }))
})

// Summer flowers dotted in the grass, and bare trees on the winter horizon.
const flowers = Array.from({ length: 14 }, (_, i) => ({ id: i, left: `${(i * 7.3 + rand(0, 4)) % 100}%`, bottom: `${rand(4, 30)}%`, color: ['#f06595', '#fcc419', '#fff', '#845ef7'][i % 4] }))
const trees = [8, 27, 61, 84]
</script>

<template>
  <div class="scenery" :class="[`theme-${scene.theme}`, { night: scene.night }]" aria-hidden="true">
    <div class="sky" />
    <div v-if="!scene.night && (scene.theme === 'sunny' || scene.theme === 'summer') && !scene.clouds" class="sun" />
    <template v-if="scene.night">
      <div class="moon" />
      <div v-for="s in 12" :key="s" class="star" :style="{ left: `${(s * 37) % 100}%`, top: `${(s * 13) % 45}%` }" />
    </template>
    <template v-if="scene.clouds">
      <div class="cloud" style="left: 8%; top: 10%" />
      <div class="cloud small" style="left: 46%; top: 4%" />
      <div class="cloud" style="left: 74%; top: 14%" />
    </template>
    <svg v-if="scene.theme === 'winter'" class="bare-trees" viewBox="0 0 100 20" preserveAspectRatio="none">
      <path v-for="x in trees" :key="x" :d="`M${x} 20 V8 M${x} 12 l-3 -4 M${x} 10 l3 -5 M${x} 14 l2.5 -2`" />
    </svg>
    <div class="ground" />
    <template v-if="scene.theme === 'summer'">
      <span v-for="f in flowers" :key="f.id" class="flower" :style="{ left: f.left, bottom: f.bottom, background: f.color }" />
    </template>
    <div v-if="scene.theme === 'rainy'" class="puddle" style="left: 20%" />
    <div v-if="scene.theme === 'rainy'" class="puddle" style="left: 66%" />
    <span v-for="p in particles" :key="p.id" class="particle" :class="p.kind" :style="p.style" />
  </div>
</template>

<style scoped>
.scenery {
  position: absolute;
  inset: 0;
  overflow: hidden;
  pointer-events: none;
  --sky-top: #a5d8ff;
  --sky-bottom: #e7f5ff;
  --ground-top: #8ce99a;
  --ground-bottom: #69db7c;
}
.sky {
  position: absolute;
  inset: 0;
  background: linear-gradient(to bottom, var(--sky-top), var(--sky-bottom));
}
.ground {
  position: absolute;
  left: 0;
  right: 0;
  bottom: 0;
  height: 38%;
  background: linear-gradient(to bottom, var(--ground-top), var(--ground-bottom));
}
.theme-summer {
  --sky-top: #74c0fc;
  --sky-bottom: #fff3bf;
  --ground-top: #69db7c;
  --ground-bottom: #40c057;
}
.theme-rainy {
  --sky-top: #868e96;
  --sky-bottom: #ced4da;
  --ground-top: #5c940d;
  --ground-bottom: #4c7a0b;
}
.theme-snowy {
  --sky-top: #adb5bd;
  --sky-bottom: #e9ecef;
  --ground-top: #f8f9fa;
  --ground-bottom: #dee2e6;
}
.theme-fall {
  --sky-top: #ffc078;
  --sky-bottom: #fff4e6;
  --ground-top: #d9a05b;
  --ground-bottom: #b7791f;
}
.theme-winter {
  --sky-top: #d0ebff;
  --sky-bottom: #f1f3f5;
  --ground-top: #e7f5ff;
  --ground-bottom: #d0ebff;
}
.night {
  --sky-top: #0b1d3a;
  --sky-bottom: #24395e;
}
.night .ground {
  filter: brightness(0.55);
}
.sun {
  position: absolute;
  right: 8%;
  top: 8%;
  width: 46px;
  height: 46px;
  border-radius: 50%;
  background: #ffd43b;
  box-shadow: 0 0 24px 8px rgba(255, 212, 59, 0.55);
}
.moon {
  position: absolute;
  right: 10%;
  top: 8%;
  width: 34px;
  height: 34px;
  border-radius: 50%;
  box-shadow: -9px 4px 0 0 #fff3bf;
}
.star {
  position: absolute;
  width: 3px;
  height: 3px;
  border-radius: 50%;
  background: #fff;
  opacity: 0.8;
}
.cloud {
  position: absolute;
  width: 90px;
  height: 26px;
  border-radius: 20px;
  background: rgba(255, 255, 255, 0.85);
}
.cloud::before,
.cloud::after {
  content: '';
  position: absolute;
  border-radius: 50%;
  background: inherit;
}
.cloud::before {
  left: 14px;
  top: -16px;
  width: 36px;
  height: 36px;
}
.cloud::after {
  left: 40px;
  top: -24px;
  width: 44px;
  height: 44px;
}
.cloud.small {
  transform: scale(0.7);
}
.theme-rainy .cloud,
.theme-snowy .cloud {
  background: rgba(222, 226, 230, 0.95);
}
.night .cloud {
  background: rgba(134, 142, 150, 0.6);
}
.bare-trees {
  position: absolute;
  left: 0;
  right: 0;
  bottom: 36%;
  width: 100%;
  height: 22%;
  stroke: #868e96;
  stroke-width: 0.6;
  stroke-linecap: round;
  fill: none;
}
.flower {
  position: absolute;
  width: 6px;
  height: 6px;
  border-radius: 50%;
}
.puddle {
  position: absolute;
  bottom: 8%;
  width: 18%;
  height: 7%;
  border-radius: 50%;
  background: rgba(116, 192, 252, 0.55);
}
.particle {
  position: absolute;
  top: -10%;
  animation-name: fall;
  animation-timing-function: linear;
  animation-iteration-count: infinite;
}
.particle.rain {
  width: 2px;
  height: 14px;
  background: rgba(165, 216, 255, 0.85);
  animation-name: rain;
}
.particle.snow {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: #fff;
  box-shadow: 0 0 2px rgba(0, 0, 0, 0.15);
}
.particle.leaf {
  width: 10px;
  height: 6px;
  border-radius: 0 6px;
  background: var(--leaf);
}
@keyframes rain {
  to {
    transform: translate(-12px, 120vh);
  }
}
@keyframes fall {
  50% {
    transform: translate(var(--drift), 200px) rotate(180deg);
  }
  to {
    transform: translate(0, 400px) rotate(360deg);
  }
}
@media (prefers-reduced-motion: reduce) {
  .particle {
    display: none;
  }
}
</style>
