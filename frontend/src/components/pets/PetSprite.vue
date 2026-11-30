<script setup>
import { computed } from 'vue'
import { colorsOf } from './skins'

// A side-view pet drawn in SVG, facing right unless flip is set. walking animates the legs (or wheels);
// idle pets still blink and wag. mood 'sad' droops the head and tail. trick plays a trick animation
// once (2s); remount the sprite (change its key) to play it again.
const props = defineProps({
  species: { type: String, required: true },
  walking: { type: Boolean, default: false },
  mood: { type: String, default: 'happy' },
  trick: { type: String, default: null },
  flip: { type: Boolean, default: false },
  skin: { type: String, default: null },
  size: { type: Number, default: 110 },
})

const INK = '#2b2b2b'
// The skin's palette: c.main, c.dark, c.light, ... (see skins.js).
const c = computed(() => colorsOf(props.species, props.skin))

// Snake body segments, tail to neck: [x, y, radius].
const SNAKE = [
  [20, 86, 3.5],
  [27, 85, 4.5],
  [35, 84, 5.5],
  [44, 84, 6.5],
  [53, 84, 7.5],
  [62, 84, 8],
  [71, 83, 8.5],
]

// Spider legs: [where it joins the body, knee, foot] x positions; the back two reach back, the front two forward.
const SPIDER_LEGS = [
  [50, 32, 20],
  [56, 44, 36],
  [66, 80, 88],
  [70, 90, 102],
]
const legPath = ([attach, knee, foot], shift) => `M${attach + shift} 66 Q${knee + shift} 40 ${foot + shift} 92`

// The 'speak' trick's speech bubble: what each pet says and where its head is (x in the viewBox).
const SPEECH = {
  cat: { x: 92, text: 'Meow!' },
  dog: { x: 96, text: 'Woof!' },
  monkey: { x: 90, text: 'Ooh-ooh!' },
  fuzzling: { x: 66, text: 'Squee!' },
  dragon: { x: 92, text: 'Rawr!' },
  truck: { x: 70, text: 'HONK!' },
  frog: { x: 80, text: 'Ribbit!' },
  spider: { x: 76, text: 'Hi there!' },
  snake: { x: 90, text: 'Hsss!' },
}

// Drawn outside the flipped group so its text never reads backwards.
const bubble = computed(() => {
  const speech = props.trick === 'speak' && SPEECH[props.species]
  if (!speech) return null
  return { x: props.flip ? 120 - speech.x : speech.x, text: speech.text }
})

const SPARKLES = [
  [18, 22, 0],
  [104, 14, 0.3],
  [10, 66, 0.6],
  [112, 60, 0.15],
  [60, 6, 0.45],
]
</script>

<template>
  <svg
    class="pet"
    :class="[species, trick && `trick-${trick}`, { walking, sad: mood === 'sad' }]"
    viewBox="0 0 120 100"
    :width="size"
    :height="(size * 100) / 120"
    role="img"
    :aria-label="species"
  >
    <ellipse class="shadow" cx="60" cy="94" rx="34" ry="4" />

    <g :transform="flip ? 'translate(120 0) scale(-1 1)' : undefined">
      <g class="actor">
        <!-- Cat -->
        <g v-if="species === 'cat'" class="bob">
          <line class="leg leg-b" x1="44" y1="66" x2="44" y2="90" :stroke="c.dark" />
          <line class="leg leg-a" x1="76" y1="66" x2="76" y2="90" :stroke="c.dark" />
          <path class="tail" style="transform-origin: 34px 58px" d="M34 58 C 20 56, 14 42, 20 28" :stroke="c.main" stroke-width="7" fill="none" stroke-linecap="round" />
          <ellipse cx="58" cy="62" rx="27" ry="15" :fill="c.main" />
          <path d="M50 48 q2 6 0 10 M58 47 q2 6 0 10 M66 48 q2 6 0 10" :stroke="c.dark" stroke-width="2.5" fill="none" stroke-linecap="round" />
          <line class="leg leg-a" x1="38" y1="68" x2="38" y2="91" :stroke="c.main" />
          <line class="leg leg-b" x1="70" y1="68" x2="70" y2="91" :stroke="c.main" />
          <g class="head" style="transform-origin: 78px 52px">
            <polygon points="76,32 78,13 91,26" :fill="c.main" />
            <polygon points="79,28 80,19 87,25" :fill="c.pink" />
            <polygon points="89,25 101,12 103,33" :fill="c.main" />
            <polygon points="93,25 99,17 100,29" :fill="c.pink" />
            <circle cx="89" cy="40" r="16" :fill="c.main" />
            <ellipse cx="92" cy="46" rx="8" ry="5.5" :fill="c.light" />
            <circle cx="80" cy="45" r="3" :fill="c.pink" opacity="0.6" />
            <circle cx="101" cy="44" r="2.6" :fill="c.pink" opacity="0.6" />
            <g class="eyes">
              <ellipse cx="84" cy="37" rx="2.6" ry="3.4" :fill="c.eye" />
              <ellipse cx="96" cy="37" rx="2.6" ry="3.4" :fill="c.eye" />
              <template v-if="c.pupil">
                <ellipse cx="84.3" cy="37.3" rx="1.1" ry="2" :fill="c.pupil" />
                <ellipse cx="96.3" cy="37.3" rx="1.1" ry="2" :fill="c.pupil" />
              </template>
              <circle cx="85" cy="36" r="0.9" fill="#fff" />
              <circle cx="97" cy="36" r="0.9" fill="#fff" />
            </g>
            <path class="brows" d="M81 32.5 l5 -1.5 M99 32.5 l-5 -1.5" :stroke="INK" stroke-width="1.2" stroke-linecap="round" />
            <path d="M90.5 43.5 h3.5 l-1.75 2.2 z" fill="#e8708a" />
            <path v-if="mood === 'sad'" d="M89 50 q3.25 -3 6.5 0" :stroke="INK" stroke-width="1.2" fill="none" stroke-linecap="round" />
            <path v-else d="M89 47 q1.6 2.2 3.25 0 q1.6 2.2 3.25 0" :stroke="INK" stroke-width="1.2" fill="none" stroke-linecap="round" />
            <path d="M99 45.5 l11 -2 M99 47.5 l11 1.5" stroke="#8a6a50" stroke-width="0.8" stroke-linecap="round" />
          </g>
        </g>

        <!-- Dog -->
        <g v-else-if="species === 'dog'" class="bob">
          <line class="leg leg-b" x1="44" y1="66" x2="44" y2="90" :stroke="c.dark" />
          <line class="leg leg-a" x1="76" y1="66" x2="76" y2="90" :stroke="c.dark" />
          <path class="tail" style="transform-origin: 33px 57px" d="M33 57 C 24 51, 22 43, 26 35" :stroke="c.main" stroke-width="6.5" fill="none" stroke-linecap="round" />
          <ellipse cx="58" cy="62" rx="28" ry="15" :fill="c.main" />
          <ellipse cx="61" cy="69" rx="18" ry="6.5" :fill="c.light" />
          <ellipse cx="48" cy="56" rx="8" ry="5.5" :fill="c.dark" opacity="0.55" />
          <line class="leg leg-a" x1="38" y1="68" x2="38" y2="91" :stroke="c.main" />
          <line class="leg leg-b" x1="70" y1="68" x2="70" y2="91" :stroke="c.main" />
          <g class="head" style="transform-origin: 76px 52px">
            <circle cx="86" cy="40" r="15" :fill="c.main" />
            <ellipse cx="99" cy="46" rx="10.5" ry="7.5" :fill="c.light" />
            <ellipse cx="107" cy="42.5" rx="3.6" ry="2.9" :fill="INK" />
            <ellipse class="ear" cx="77" cy="41" rx="5.5" ry="11.5" :fill="c.dark" transform="rotate(14 77 41)" />
            <g class="eyes">
              <ellipse cx="86" cy="36" rx="2.6" ry="3.3" :fill="c.eye" />
              <ellipse cx="95" cy="35" rx="2.4" ry="3.1" :fill="c.eye" />
              <circle cx="87" cy="35" r="0.9" fill="#fff" />
              <circle cx="96" cy="34" r="0.9" fill="#fff" />
            </g>
            <path class="brows" d="M83 31.5 l5 -1.5 M98 30.8 l-4.5 -1.8" :stroke="INK" stroke-width="1.2" stroke-linecap="round" />
            <template v-if="mood === 'sad'">
              <path d="M97 52 q3.5 -3 7 0" :stroke="INK" stroke-width="1.2" fill="none" stroke-linecap="round" />
            </template>
            <template v-else>
              <ellipse cx="102" cy="52.5" rx="2.6" ry="3.4" fill="#f0607a" />
              <path d="M97 49.5 q3.5 3.5 8 0" :stroke="INK" stroke-width="1.2" fill="none" stroke-linecap="round" />
            </template>
            <path d="M74 48 Q 81 57 93 54.5" stroke="#e03131" stroke-width="4" fill="none" stroke-linecap="round" />
            <circle cx="84" cy="57" r="2.3" fill="#fab005" />
          </g>
        </g>

        <!-- Monkey -->
        <g v-else-if="species === 'monkey'" class="bob">
          <line class="leg leg-b" x1="44" y1="66" x2="44" y2="90" :stroke="c.dark" />
          <line class="leg leg-a" x1="76" y1="66" x2="76" y2="90" :stroke="c.dark" />
          <path class="tail slow" style="transform-origin: 34px 58px" d="M34 58 C 14 62, 8 42, 20 36 C 30 32, 32 44, 24 44" :stroke="c.main" stroke-width="5" fill="none" stroke-linecap="round" />
          <ellipse cx="58" cy="62" rx="25" ry="15" :fill="c.main" />
          <ellipse cx="62" cy="66" rx="14" ry="9" :fill="c.light" />
          <line class="leg leg-a" x1="40" y1="68" x2="40" y2="91" :stroke="c.main" />
          <line class="leg leg-b" x1="70" y1="68" x2="70" y2="91" :stroke="c.main" />
          <g class="head" style="transform-origin: 78px 50px">
            <circle cx="104" cy="35" r="6" :fill="c.main" />
            <circle cx="73" cy="39" r="7" :fill="c.main" />
            <circle cx="73" cy="39" r="4" :fill="c.light" />
            <circle cx="89" cy="38" r="15.5" :fill="c.main" />
            <path d="M84 24 q3 -6 5 0 q2 -6 5 1" :stroke="c.main" stroke-width="2.5" fill="none" stroke-linecap="round" />
            <ellipse cx="86" cy="36" rx="6" ry="6" :fill="c.face" />
            <ellipse cx="96" cy="36" rx="6" ry="6" :fill="c.face" />
            <ellipse cx="91" cy="43" rx="11" ry="8.5" :fill="c.face" />
            <g class="eyes">
              <ellipse cx="86" cy="36" rx="2.4" ry="3.1" :fill="c.eye" />
              <ellipse cx="96" cy="36" rx="2.4" ry="3.1" :fill="c.eye" />
              <circle cx="87" cy="35" r="0.8" fill="#fff" />
              <circle cx="97" cy="35" r="0.8" fill="#fff" />
            </g>
            <path class="brows" d="M83 31.5 l5 -1.5 M99 31.5 l-5 -1.5" :stroke="INK" stroke-width="1.2" stroke-linecap="round" />
            <circle cx="89.5" cy="42" r="0.9" :fill="INK" />
            <circle cx="93" cy="42" r="0.9" :fill="INK" />
            <path v-if="mood === 'sad'" d="M86.5 49 q4.5 -3.5 9 0" :stroke="INK" stroke-width="1.2" fill="none" stroke-linecap="round" />
            <path v-else d="M85.5 45.5 q5.5 5.5 11 0" :stroke="INK" stroke-width="1.2" fill="none" stroke-linecap="round" />
          </g>
        </g>

        <!-- Fuzzling: a round creature that hops instead of walking -->
        <g v-else-if="species === 'fuzzling'" class="hop">
          <ellipse cx="49" cy="90" rx="7" ry="4" :fill="c.dark" />
          <ellipse cx="73" cy="90" rx="7" ry="4" :fill="c.dark" />
          <g class="antennae" style="transform-origin: 62px 42px">
            <path d="M55 42 q-5 -13 -12 -18 M69 42 q5 -13 12 -18" :stroke="c.dark" stroke-width="2.5" fill="none" stroke-linecap="round" />
            <circle cx="43" cy="24" r="4" :fill="c.accent" />
            <circle cx="81" cy="24" r="4" :fill="c.accent" />
          </g>
          <g class="head" style="transform-origin: 60px 90px">
            <path d="M50 40 q3 -7 6 0 q3 -7 6 0 q3 -7 6 0" :fill="c.main" />
            <circle cx="60" cy="64" r="27" :fill="c.main" />
            <ellipse cx="62" cy="73" rx="15" ry="11" :fill="c.light" />
            <ellipse cx="36" cy="68" rx="4" ry="7" :fill="c.dark" transform="rotate(20 36 68)" />
            <circle cx="58" cy="66" r="3.5" :fill="c.accent" opacity="0.6" />
            <circle cx="86" cy="65" r="3" :fill="c.accent" opacity="0.6" />
            <g class="eyes">
              <ellipse cx="65" cy="57" rx="5" ry="6.5" :fill="c.eye" />
              <ellipse cx="80" cy="57" rx="5" ry="6.5" :fill="c.eye" />
              <circle cx="67" cy="54.5" r="1.8" fill="#fff" />
              <circle cx="82" cy="54.5" r="1.8" fill="#fff" />
              <circle cx="63.5" cy="59.5" r="0.9" fill="#fff" />
              <circle cx="78.5" cy="59.5" r="0.9" fill="#fff" />
            </g>
            <path class="brows" d="M60 49 l6 -2 M85 49 l-6 -2" :stroke="INK" stroke-width="1.4" stroke-linecap="round" />
            <path v-if="mood === 'sad'" d="M69 70 q3.5 -3 7 0" :stroke="INK" stroke-width="1.3" fill="none" stroke-linecap="round" />
            <path v-else d="M69 66.5 q3.5 4.5 7 0" :stroke="INK" stroke-width="1.3" fill="none" stroke-linecap="round" />
          </g>
        </g>

        <!-- Baby dragon -->
        <g v-else-if="species === 'dragon'" class="bob">
          <line class="leg leg-b" x1="46" y1="68" x2="46" y2="90" :stroke="c.dark" />
          <line class="leg leg-a" x1="74" y1="68" x2="74" y2="90" :stroke="c.dark" />
          <g class="tail slow" style="transform-origin: 35px 64px">
            <path d="M35 64 C 23 68, 13 64, 9 53" :stroke="c.main" stroke-width="7" fill="none" stroke-linecap="round" />
            <polygon points="3,53 8,43 14,51" :fill="c.dark" />
          </g>
          <polygon points="40,54 44,45 49,53 51,52 55,43 60,51 62,51 66,43 70,52" :fill="c.dark" />
          <ellipse cx="58" cy="64" rx="26" ry="14" :fill="c.main" />
          <ellipse cx="62" cy="70" rx="16" ry="6" :fill="c.light" />
          <g class="wing" style="transform-origin: 56px 52px">
            <path d="M56 52 C 50 32, 36 28, 28 34 C 36 36, 38 40, 38 45 C 43 42, 47 44, 50 49 Z" :fill="c.wing" :stroke="c.dark" stroke-width="1.5" stroke-linejoin="round" />
          </g>
          <line class="leg leg-a" x1="40" y1="70" x2="40" y2="91" :stroke="c.main" />
          <line class="leg leg-b" x1="68" y1="70" x2="68" y2="91" :stroke="c.main" />
          <g class="head" style="transform-origin: 78px 54px">
            <polygon points="80,30 77,15 86,27" :fill="c.horn" />
            <polygon points="90,27 93,13 97,29" :fill="c.horn" />
            <circle cx="88" cy="40" r="14" :fill="c.main" />
            <ellipse cx="99" cy="45" rx="9.5" ry="7" :fill="c.main" />
            <circle cx="103" cy="42" r="0.9" :fill="c.dark" />
            <circle cx="106" cy="42.5" r="0.9" :fill="c.dark" />
            <circle cx="82" cy="45" r="2.8" fill="#ff8fab" opacity="0.5" />
            <g class="eyes">
              <ellipse cx="86" cy="37" rx="2.7" ry="3.4" :fill="c.eye" />
              <ellipse cx="95" cy="36" rx="2.5" ry="3.2" :fill="c.eye" />
              <circle cx="87" cy="36" r="0.9" fill="#fff" />
              <circle cx="96" cy="35" r="0.9" fill="#fff" />
            </g>
            <path class="brows" d="M83 32.5 l5 -1.5 M98 31.8 l-4.5 -1.8" :stroke="INK" stroke-width="1.2" stroke-linecap="round" />
            <path v-if="mood === 'sad'" d="M95 51.5 q4 -3 8 0" :stroke="INK" stroke-width="1.2" fill="none" stroke-linecap="round" />
            <path v-else d="M94 48.5 q4.5 3.5 9 -0.5" :stroke="INK" stroke-width="1.2" fill="none" stroke-linecap="round" />
            <g v-if="trick === 'fire'" class="fire">
              <path d="M106 48 C 114 40, 126 40, 138 44 C 130 46, 132 50, 140 54 C 128 56, 116 56, 106 50 Z" fill="#ff922b" />
              <path class="flicker" d="M107 48.5 C 115 44, 123 44, 130 46.5 C 124 48, 124 50, 131 52 C 122 53.5, 114 53, 107 49.5 Z" fill="#ffd43b" />
            </g>
          </g>
        </g>

        <!-- Monster truck: a pickup on giant wheels with a face in the windshield -->
        <g v-else-if="species === 'truck'">
          <g class="bob">
            <rect x="44" y="16" width="4" height="18" rx="1.5" fill="#868e96" />
            <circle class="puff" cx="46" cy="13" r="3.2" fill="#ced4da" />
            <circle class="puff late" cx="46" cy="13" r="2.6" fill="#ced4da" />
            <line x1="36" y1="74" x2="42" y2="60" stroke="#868e96" stroke-width="3.5" />
            <line x1="86" y1="74" x2="80" y2="60" stroke="#868e96" stroke-width="3.5" />
            <rect x="16" y="46" width="90" height="16" rx="5" :fill="c.main" />
            <path d="M22 54 q5 -5 10 0 q5 -6 10 0 q5 -5 10 0" :stroke="c.flame" stroke-width="2.5" fill="none" stroke-linecap="round" />
            <circle cx="103" cy="51" r="3" fill="#ffe066" />
            <rect x="101" y="56" width="8" height="4" rx="1.5" fill="#868e96" />
            <g class="head" style="transform-origin: 68px 48px">
              <rect x="50" y="24" width="36" height="25" rx="7" :fill="c.dark" />
              <rect x="55" y="28" width="27" height="15" rx="4" fill="#d0ebff" />
              <g class="eyes">
                <circle cx="63" cy="36" r="4.4" fill="#fff" />
                <circle cx="75" cy="36" r="4.4" fill="#fff" />
                <circle cx="64.6" cy="36.6" r="2.3" :fill="c.eye" />
                <circle cx="76.6" cy="36.6" r="2.3" :fill="c.eye" />
              </g>
              <path class="brows" d="M59 32 l5 -1.5 M79 32 l-5 -1.5" :stroke="INK" stroke-width="1.3" stroke-linecap="round" />
              <path v-if="mood === 'sad'" d="M61 57 q7 -4 14 0" :stroke="INK" stroke-width="1.6" fill="none" stroke-linecap="round" />
              <path v-else d="M61 53 q7 6 14 0" :stroke="INK" stroke-width="1.6" fill="none" stroke-linecap="round" />
            </g>
          </g>
          <g v-for="cx in [34, 88]" :key="cx" class="wheel">
            <circle :cx="cx" cy="78" r="14" fill="#343a40" />
            <circle :cx="cx" cy="78" r="13" fill="none" stroke="#1d2125" stroke-width="3.5" stroke-dasharray="4 3" />
            <circle :cx="cx" cy="78" r="6.5" fill="#adb5bd" />
            <path :d="`M${cx} 72 v12 M${cx - 6} 78 h12`" stroke="#495057" stroke-width="2" />
          </g>
        </g>

        <!-- Frog: hops like the fuzzling -->
        <g v-else-if="species === 'frog'" class="hop">
          <ellipse cx="40" cy="84" rx="13" ry="7" :fill="c.dark" />
          <ellipse cx="58" cy="73" rx="28" ry="17" :fill="c.main" />
          <ellipse cx="66" cy="81" rx="16" ry="8" :fill="c.light" />
          <template v-if="c.spots">
            <circle cx="44" cy="66" r="3.2" :fill="c.spots" />
            <circle cx="54" cy="61" r="2.4" :fill="c.spots" />
            <circle cx="40" cy="76" r="2" :fill="c.spots" />
          </template>
          <path d="M28 88 q-4 -16 11 -17 q12 0 9 13 z" :fill="c.main" />
          <ellipse cx="33" cy="90.5" rx="10" ry="3.5" :fill="c.dark" />
          <path d="M76 82 l2 8" :stroke="c.main" stroke-width="5" stroke-linecap="round" />
          <ellipse cx="80" cy="91" rx="5.5" ry="2.6" :fill="c.dark" />
          <g class="head" style="transform-origin: 74px 72px">
            <ellipse cx="76" cy="62" rx="16" ry="11" :fill="c.main" />
            <circle cx="70" cy="51" r="9" :fill="c.main" />
            <circle cx="87" cy="51" r="9" :fill="c.main" />
            <circle cx="70" cy="50" r="6.5" fill="#fff" />
            <circle cx="87" cy="50" r="6.5" fill="#fff" />
            <g class="eyes">
              <ellipse cx="71.5" cy="50.5" rx="3" ry="3.6" :fill="c.eye" />
              <ellipse cx="88.5" cy="50.5" rx="3" ry="3.6" :fill="c.eye" />
              <circle cx="72.5" cy="49.2" r="1" fill="#fff" />
              <circle cx="89.5" cy="49.2" r="1" fill="#fff" />
            </g>
            <path class="brows" d="M65 44.5 l6 -2 M92 44.5 l-6 -2" :stroke="INK" stroke-width="1.3" stroke-linecap="round" />
            <circle cx="66" cy="63" r="2.6" fill="#ff8fab" opacity="0.5" />
            <circle cx="88" cy="62" r="2.6" fill="#ff8fab" opacity="0.5" />
            <path v-if="mood === 'sad'" d="M72 67 q6 -3.5 12 0" :stroke="INK" stroke-width="1.3" fill="none" stroke-linecap="round" />
            <path v-else d="M71 63.5 q6.5 4.5 13 0" :stroke="INK" stroke-width="1.3" fill="none" stroke-linecap="round" />
            <g v-if="trick === 'tongue'" class="tongue">
              <path d="M84 64 L119 54" stroke="#f06595" stroke-width="3" stroke-linecap="round" />
              <circle cx="119" cy="54" r="3.6" fill="#f06595" />
              <circle cx="121" cy="51" r="2.2" :fill="INK" />
              <ellipse cx="119.5" cy="48.5" rx="2" ry="1.2" fill="#d0ebff" opacity="0.9" />
              <ellipse cx="122.5" cy="48.5" rx="2" ry="1.2" fill="#d0ebff" opacity="0.9" />
            </g>
          </g>
        </g>

        <!-- Spider: eight scuttling legs and big friendly eyes -->
        <g v-else-if="species === 'spider'" class="bob">
          <line v-if="trick === 'dangle'" x1="72" y1="-20" x2="72" y2="52" stroke="#ced4da" stroke-width="1" />
          <g fill="none" stroke-width="3.2" stroke-linecap="round" stroke-linejoin="round">
            <path
              v-for="(leg, i) in SPIDER_LEGS"
              :key="`far-${i}`"
              class="sleg"
              :class="i % 2 ? 'sleg-a' : 'sleg-b'"
              :style="{ transformOrigin: `${leg[0] + 4}px 64px` }"
              :d="legPath(leg, 4)"
              :stroke="c.dark"
            />
          </g>
          <ellipse cx="46" cy="62" rx="20" ry="16" :fill="c.main" />
          <path d="M34 54 q12 -6 24 0 M32 62 q14 -6 28 0 M34 70 q12 -5 24 0" :stroke="c.accent" stroke-width="2.4" fill="none" stroke-linecap="round" />
          <g fill="none" stroke-width="3.4" stroke-linecap="round" stroke-linejoin="round">
            <path
              v-for="(leg, i) in SPIDER_LEGS"
              :key="`near-${i}`"
              class="sleg"
              :class="i % 2 ? 'sleg-b' : 'sleg-a'"
              :style="{ transformOrigin: `${leg[0]}px 66px` }"
              :d="legPath(leg, 0)"
              :stroke="c.main"
            />
          </g>
          <g class="head" style="transform-origin: 72px 76px">
            <circle cx="72" cy="64" r="14" :fill="c.main" />
            <circle cx="76" cy="52.5" r="1.6" :fill="INK" />
            <circle cx="82" cy="53.5" r="1.4" :fill="INK" />
            <circle cx="70" cy="61" r="5.6" fill="#fff" />
            <circle cx="81.5" cy="61" r="5.2" fill="#fff" />
            <g class="eyes">
              <circle cx="71.3" cy="61.6" r="3.2" :fill="c.eye" />
              <circle cx="82.6" cy="61.6" r="3" :fill="c.eye" />
              <circle cx="72.3" cy="60.3" r="1" fill="#fff" />
              <circle cx="83.5" cy="60.3" r="1" fill="#fff" />
            </g>
            <path class="brows" d="M66 54.5 l5 -1.5 M86 54.5 l-5 -1.5" :stroke="INK" stroke-width="1.2" stroke-linecap="round" />
            <circle cx="65" cy="69" r="2.4" fill="#ff8fab" opacity="0.5" />
            <path v-if="mood === 'sad'" d="M73 73 q3.5 -3 7 0" :stroke="INK" stroke-width="1.2" fill="none" stroke-linecap="round" />
            <path v-else d="M72.5 70 q4 3.5 8 0" :stroke="INK" stroke-width="1.2" fill="none" stroke-linecap="round" />
          </g>
        </g>

        <!-- Snake: body segments ripple as it slithers -->
        <g v-else-if="species === 'snake'">
          <circle
            v-for="([x, y, r], i) in SNAKE"
            :key="i"
            class="seg"
            :style="{ animationDelay: `${-i * 0.08}s` }"
            :cx="x"
            :cy="y"
            :r="r"
            :fill="i % 2 ? c.band : c.main"
          />
          <g class="head" style="transform-origin: 76px 86px">
            <path d="M74 86 q4 -10 10 -14" :stroke="c.main" stroke-width="13" fill="none" stroke-linecap="round" />
            <ellipse cx="90" cy="71" rx="13" ry="10" :fill="c.main" />
            <ellipse cx="92" cy="76" rx="9" ry="4" :fill="c.light" />
            <g class="snake-tongue" style="transform-origin: 102px 75px">
              <path d="M102 75 h7 l3 -2.5 M109 75 l3 2.5" stroke="#f03e3e" stroke-width="1.4" fill="none" stroke-linecap="round" />
            </g>
            <g class="eyes">
              <circle cx="87" cy="66.5" r="3.4" fill="#fff" />
              <circle cx="96" cy="66" r="3.2" fill="#fff" />
              <circle cx="88" cy="67" r="2" :fill="c.eye" />
              <circle cx="97" cy="66.5" r="1.9" :fill="c.eye" />
            </g>
            <path class="brows" d="M83.5 62 l4.5 -1.5 M99.5 61.5 l-4.5 -1.5" :stroke="INK" stroke-width="1.2" stroke-linecap="round" />
            <circle cx="84" cy="73" r="2.2" fill="#ff8fab" opacity="0.5" />
            <path v-if="mood === 'sad'" d="M89 76 q4 -2.5 8 0" :stroke="INK" stroke-width="1.2" fill="none" stroke-linecap="round" />
            <path v-else d="M88 73.5 q5 3.5 10 0" :stroke="INK" stroke-width="1.2" fill="none" stroke-linecap="round" />
          </g>
        </g>
      </g>
    </g>

    <g v-if="bubble" class="bubble">
      <rect :x="bubble.x - 31" y="-21" width="62" height="21" rx="10.5" fill="#fff" :stroke="INK" stroke-width="1" />
      <polygon :points="`${bubble.x - 4},-0.5 ${bubble.x + 4},-0.5 ${bubble.x},6`" fill="#fff" :stroke="INK" stroke-width="1" stroke-linejoin="round" />
      <rect :x="bubble.x - 5" y="-2" width="10" height="2" fill="#fff" />
      <text :x="bubble.x" y="-6.5" text-anchor="middle" font-size="12" font-weight="700" :fill="INK">{{ bubble.text }}</text>
    </g>

    <g v-if="trick === 'sparkle'">
      <g v-for="[x, y, delay] in SPARKLES" :key="`${x}-${y}`" :transform="`translate(${x} ${y})`">
        <path class="spark" :style="{ animationDelay: `${delay}s` }" d="M0 -6 L1.5 -1.5 L6 0 L1.5 1.5 L0 6 L-1.5 1.5 L-6 0 L-1.5 -1.5 Z" fill="#ffd43b" />
      </g>
    </g>
  </svg>
</template>

<style scoped>
.pet {
  display: block;
  overflow: visible;
}
.shadow {
  fill: rgba(0, 0, 0, 0.12);
  transform-box: fill-box;
  transform-origin: center;
}
.leg {
  stroke-width: 7.5;
  stroke-linecap: round;
  transform-box: fill-box;
  transform-origin: top center;
}
.eyes {
  transform-box: fill-box;
  transform-origin: center;
  animation: blink 4.5s infinite;
}
.brows {
  display: none;
}
.tail {
  animation: wag 0.7s ease-in-out infinite alternate;
}
.tail.slow {
  animation-duration: 1.4s;
}
.dog .tail {
  animation-duration: 0.22s;
}
.wing {
  animation: flap 1.6s ease-in-out infinite alternate;
}
.antennae {
  animation: wag 1.2s ease-in-out infinite alternate;
}
.wheel {
  transform-box: fill-box;
  transform-origin: center;
}
.puff {
  opacity: 0;
}

/* Walking */
.walking .leg-a {
  animation: step 0.5s ease-in-out infinite alternate;
}
.walking .leg-b {
  animation: step 0.5s ease-in-out infinite alternate-reverse;
}
.walking .bob {
  animation: bob 0.25s ease-in-out infinite alternate;
}
.walking .wing {
  animation-duration: 0.35s;
}
.hop {
  transform-box: fill-box;
  transform-origin: bottom center;
}
.walking .hop {
  animation: hop 0.55s ease-in-out infinite;
}
.walking .shadow {
  animation: shadow-pulse 0.25s ease-in-out infinite alternate;
}
.walking.fuzzling .shadow {
  animation-duration: 0.275s;
}
.walking .wheel,
.trick-wheelie .wheel,
.trick-jump .wheel {
  animation: spin 0.6s linear infinite;
}
.walking.truck .bob {
  animation-duration: 0.15s;
}
.walking .puff {
  animation: puff 0.9s ease-out infinite;
}
.walking .puff.late {
  animation-delay: 0.45s;
}

/* Sad: droopy head and tail, slow and heavy steps */
.sad .head {
  transform: translateY(3px) rotate(7deg);
}
.fuzzling.sad .head {
  transform: scaleY(0.94);
}
.truck.sad .head {
  transform: translateY(2px);
}
.sad .brows {
  display: inline;
}
.sad .tail {
  animation: none;
  transform: rotate(-35deg);
}
.sad .antennae {
  animation: none;
  transform: scaleY(0.75) translateY(10px);
}
.sad .wing {
  animation: none;
  transform: rotate(18deg);
}
.sad.walking .leg-a,
.sad.walking .leg-b {
  animation-duration: 0.9s;
}
.sad.walking .bob {
  animation-duration: 0.45s;
}
.sad.walking .hop {
  animation: hop-sad 1s ease-in-out infinite;
}
.sad.walking .wheel {
  animation-duration: 1.2s;
}

/* Spider legs scuttle; snake segments ripple; the snake flicks its tongue now and then. */
.sleg {
  transform-box: view-box;
}
.walking .sleg-a {
  animation: scuttle 0.22s ease-in-out infinite alternate;
}
.walking .sleg-b {
  animation: scuttle 0.22s ease-in-out infinite alternate-reverse;
}
.sad.walking .sleg-a,
.sad.walking .sleg-b {
  animation-duration: 0.5s;
}
.seg {
  transform-box: fill-box;
  transform-origin: center;
}
.walking .seg {
  animation: slither 0.5s ease-in-out infinite alternate;
}
.sad.walking .seg {
  animation-duration: 1s;
}
.snake-tongue {
  transform: scaleX(0);
  animation: flick 3.5s ease-in-out infinite;
}
.sad .snake-tongue {
  animation: none;
}

/* Tricks: each runs once over 2s. Every keyframe in an animation uses the same transform function
   list (translate, rotate, scale) so full spins interpolate instead of collapsing to no turn. */
.actor {
  transform-box: fill-box;
  transform-origin: center;
}
.trick-sit .actor {
  transform-box: view-box;
  transform-origin: 40px 92px;
  animation: sit 2s ease-in-out both;
}
.trick-speak .head {
  animation: nod 2s ease-in-out both;
}
.trick-speak.truck .bob {
  animation: honk-bounce 2s ease-in-out both;
}
.bubble {
  transform-box: fill-box;
  transform-origin: bottom center;
  animation: bubble 2s ease-out both;
}
.trick-rollover .actor {
  animation: rollover 2s ease-in-out both;
}
.trick-pounce .actor {
  transform-origin: bottom center;
  animation: pounce 2s ease-in-out both;
}
.trick-chase .actor,
.trick-twirl .actor {
  animation: twirl 2s ease-in-out both;
}
.trick-cartwheel .actor {
  animation: cartwheel 2s ease-in-out both;
}
.trick-backflip .actor {
  animation: backflip 2s ease-in-out both;
}
.trick-bounce .actor {
  transform-origin: bottom center;
  animation: super-bounce 2s ease-in-out both;
}
.trick-sparkle {
  animation: glow 2s ease-in-out both;
}
.spark {
  transform-box: fill-box;
  transform-origin: center;
  animation: twinkle 0.9s ease-in-out 2 both;
}
.trick-fly .actor {
  animation: fly 2s ease-in-out both;
}
.trick-fly .wing {
  animation: flap 0.14s ease-in-out infinite alternate;
}
.trick-fly .shadow,
.trick-jump .shadow,
.trick-backflip .shadow,
.trick-bounce .shadow {
  animation: shadow-air 2s ease-in-out both;
}
.trick-fire .head {
  animation: fire-head 2s ease-in-out both;
}
.fire {
  transform-box: view-box;
  transform-origin: 106px 49px;
  animation: fire 2s ease-out both;
}
.flicker {
  transform-box: fill-box;
  transform-origin: left center;
  animation: flicker 0.12s ease-in-out infinite alternate;
}
.trick-wheelie .actor {
  transform-box: view-box;
  transform-origin: 34px 92px;
  animation: wheelie 2s ease-in-out both;
}
.trick-wheelie .puff,
.trick-jump .puff {
  animation: puff 0.5s ease-out infinite;
}
.trick-jump .actor {
  animation: big-air 2s ease-in-out both;
}

.tongue {
  transform-box: view-box;
  transform-origin: 84px 64px;
  animation: tongue 2s ease-in-out both;
}
.trick-dangle .actor {
  transform-box: view-box;
  transform-origin: 72px -20px;
  animation: dangle 2s ease-in-out both;
}

@keyframes scuttle {
  from {
    transform: rotate(-9deg);
  }
  to {
    transform: rotate(9deg);
  }
}
@keyframes slither {
  from {
    transform: translateY(-2.5px);
  }
  to {
    transform: translateY(2.5px);
  }
}
@keyframes flick {
  0%,
  82%,
  100% {
    transform: scaleX(0);
  }
  86%,
  94% {
    transform: scaleX(1);
  }
  90% {
    transform: scaleX(0.6);
  }
}
@keyframes tongue {
  0%,
  10%,
  45%,
  55%,
  90%,
  100% {
    transform: scaleX(0);
  }
  25%,
  70% {
    transform: scaleX(1);
  }
}
@keyframes dangle {
  0%,
  100% {
    transform: translate(0, 0) rotate(0deg) scale(1, 1);
  }
  30% {
    transform: translate(0, -42px) rotate(0deg) scale(1, 1);
  }
  45% {
    transform: translate(0, -42px) rotate(10deg) scale(1, 1);
  }
  60% {
    transform: translate(0, -42px) rotate(-9deg) scale(1, 1);
  }
  75% {
    transform: translate(0, -42px) rotate(5deg) scale(1, 1);
  }
}

@keyframes step {
  from {
    transform: rotate(-22deg);
  }
  to {
    transform: rotate(22deg);
  }
}
@keyframes bob {
  from {
    transform: translateY(0);
  }
  to {
    transform: translateY(-1.8px);
  }
}
@keyframes wag {
  from {
    transform: rotate(-9deg);
  }
  to {
    transform: rotate(11deg);
  }
}
@keyframes flap {
  from {
    transform: rotate(-4deg);
  }
  to {
    transform: rotate(14deg);
  }
}
@keyframes blink {
  0%,
  94%,
  100% {
    transform: scaleY(1);
  }
  97% {
    transform: scaleY(0.1);
  }
}
@keyframes hop {
  0%,
  100% {
    transform: translateY(0) scale(1.06, 0.93);
  }
  15% {
    transform: translateY(0) scale(1, 1);
  }
  50% {
    transform: translateY(-14px) scale(0.95, 1.06);
  }
  85% {
    transform: translateY(0) scale(1, 1);
  }
}
@keyframes hop-sad {
  0%,
  100% {
    transform: translateY(0) scale(1.04, 0.95);
  }
  50% {
    transform: translateY(-4px) scale(1, 1);
  }
}
@keyframes shadow-pulse {
  to {
    opacity: 0.6;
  }
}
@keyframes spin {
  to {
    transform: rotate(360deg);
  }
}
@keyframes puff {
  from {
    opacity: 0.9;
    transform: translate(0, 0) scale(0.6);
  }
  to {
    opacity: 0;
    transform: translate(-10px, -12px) scale(1.8);
  }
}

@keyframes sit {
  0%,
  100% {
    transform: rotate(0);
  }
  20%,
  80% {
    transform: rotate(-16deg);
  }
}
@keyframes nod {
  0%,
  60%,
  100% {
    transform: rotate(0);
  }
  15%,
  45% {
    transform: rotate(-10deg);
  }
  30% {
    transform: rotate(2deg);
  }
}
@keyframes honk-bounce {
  0%,
  60%,
  100% {
    transform: translateY(0);
  }
  12%,
  36% {
    transform: translateY(-4px);
  }
  24%,
  48% {
    transform: translateY(1px);
  }
}
@keyframes bubble {
  0% {
    opacity: 0;
    transform: scale(0.3);
  }
  12%,
  80% {
    opacity: 1;
    transform: scale(1);
  }
  100% {
    opacity: 0;
    transform: scale(1);
  }
}
@keyframes rollover {
  0% {
    transform: translate(0, 0) rotate(0deg) scale(1, 1);
  }
  15% {
    transform: translate(0, -8px) rotate(0deg) scale(1, 1);
  }
  75% {
    transform: translate(0, -8px) rotate(360deg) scale(1, 1);
  }
  100% {
    transform: translate(0, 0) rotate(360deg) scale(1, 1);
  }
}
@keyframes pounce {
  0%,
  100% {
    transform: translate(0, 0) rotate(0deg) scale(1, 1);
  }
  25% {
    transform: translate(-4px, 0) rotate(0deg) scale(1.06, 0.88);
  }
  45% {
    transform: translate(16px, -24px) rotate(-10deg) scale(0.97, 1.04);
  }
  60% {
    transform: translate(28px, 0) rotate(6deg) scale(1.05, 0.92);
  }
  75% {
    transform: translate(28px, 0) rotate(0deg) scale(1, 1);
  }
}
@keyframes twirl {
  0%,
  100% {
    transform: translate(0, 0) rotate(0deg) scale(1, 1);
  }
  12.5%,
  37.5%,
  62.5%,
  87.5% {
    transform: translate(0, -4px) rotate(0deg) scale(-1, 1);
  }
  25%,
  50%,
  75% {
    transform: translate(0, 0) rotate(0deg) scale(1, 1);
  }
}
@keyframes cartwheel {
  0%,
  100% {
    transform: translate(0, 0) rotate(0deg) scale(1, 1);
  }
  45%,
  55% {
    transform: translate(26px, -6px) rotate(360deg) scale(1, 1);
  }
}
@keyframes backflip {
  0% {
    transform: translate(0, 0) rotate(0deg) scale(1, 1);
  }
  18% {
    transform: translate(0, 4px) rotate(0deg) scale(1.05, 0.88);
  }
  58% {
    transform: translate(0, -38px) rotate(-360deg) scale(1, 1);
  }
  78% {
    transform: translate(0, 0) rotate(-360deg) scale(1.05, 0.9);
  }
  100% {
    transform: translate(0, 0) rotate(-360deg) scale(1, 1);
  }
}
@keyframes super-bounce {
  0%,
  100% {
    transform: translate(0, 0) rotate(0deg) scale(1, 1);
  }
  15% {
    transform: translate(0, 0) rotate(0deg) scale(1.18, 0.78);
  }
  45% {
    transform: translate(0, -48px) rotate(0deg) scale(0.88, 1.14);
  }
  70% {
    transform: translate(0, 0) rotate(0deg) scale(1.16, 0.8);
  }
  82% {
    transform: translate(0, -12px) rotate(0deg) scale(0.97, 1.04);
  }
  92% {
    transform: translate(0, 0) rotate(0deg) scale(1.05, 0.95);
  }
}
@keyframes glow {
  0%,
  100% {
    filter: none;
  }
  30%,
  70% {
    filter: drop-shadow(0 0 6px #ffd43b) drop-shadow(0 0 12px #fcc2d7) brightness(1.12);
  }
}
@keyframes twinkle {
  0%,
  100% {
    opacity: 0;
    transform: scale(0.2) rotate(0deg);
  }
  50% {
    opacity: 1;
    transform: scale(1.2) rotate(45deg);
  }
}
@keyframes fly {
  0%,
  100% {
    transform: translate(0, 0) rotate(0deg) scale(1, 1);
  }
  25% {
    transform: translate(0, -30px) rotate(-6deg) scale(1, 1);
  }
  42% {
    transform: translate(0, -22px) rotate(-3deg) scale(1, 1);
  }
  60% {
    transform: translate(0, -32px) rotate(-6deg) scale(1, 1);
  }
  78% {
    transform: translate(0, -24px) rotate(-3deg) scale(1, 1);
  }
}
@keyframes shadow-air {
  0%,
  100% {
    transform: scale(1);
    opacity: 1;
  }
  30%,
  70% {
    transform: scale(0.55);
    opacity: 0.5;
  }
}
@keyframes fire-head {
  0%,
  100% {
    transform: rotate(0deg);
  }
  15% {
    transform: rotate(6deg);
  }
  30%,
  80% {
    transform: rotate(-6deg);
  }
}
@keyframes fire {
  0%,
  20% {
    opacity: 0;
    transform: scale(0, 0.4);
  }
  35%,
  78% {
    opacity: 1;
    transform: scale(1, 1);
  }
  100% {
    opacity: 0;
    transform: scale(1.15, 0.6);
  }
}
@keyframes flicker {
  from {
    transform: scale(0.92, 0.85);
  }
  to {
    transform: scale(1.04, 1.1);
  }
}
@keyframes wheelie {
  0%,
  100% {
    transform: rotate(0deg);
  }
  20% {
    transform: rotate(-24deg);
  }
  40% {
    transform: rotate(-18deg);
  }
  60% {
    transform: rotate(-26deg);
  }
  80% {
    transform: rotate(-20deg);
  }
}
@keyframes big-air {
  0%,
  100% {
    transform: translate(0, 0) rotate(0deg) scale(1, 1);
  }
  15% {
    transform: translate(0, 3px) rotate(0deg) scale(1.04, 0.92);
  }
  50% {
    transform: translate(0, -46px) rotate(-14deg) scale(1, 1);
  }
  72% {
    transform: translate(0, 0) rotate(5deg) scale(1.06, 0.9);
  }
  86% {
    transform: translate(0, -7px) rotate(0deg) scale(1, 1);
  }
}

@media (prefers-reduced-motion: reduce) {
  .pet *,
  .pet {
    animation: none !important;
  }
}
</style>
