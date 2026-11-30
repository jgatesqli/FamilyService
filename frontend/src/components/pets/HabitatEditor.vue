<script setup>
import { computed, ref } from 'vue'
import PetDecoration from './PetDecoration.vue'
import PetPlayground from './PetPlayground.vue'
import { usePets } from '@/stores/pets'

// Customize mode for a habitat. Tap a tray item to put it in the scene, drag it sideways to move it, tap it to
// select it (tap again to flip it), and use the toolbar to move it to the front or back or put it back in the
// tray. The pets keep wandering, for fun. "Done" emits the layout: [{ decorationId, x, lane, flipped }].
const props = defineProps({
  habitat: { type: Object, required: true },
  tray: { type: Array, required: true }, // the owner's decorations not placed anywhere
  walkers: { type: Array, required: true },
  size: { type: Number, default: 150 },
  height: { type: Number, default: 240 },
  busy: { type: Boolean, default: false },
})
const emit = defineEmits(['save', 'cancel'])
const pets = usePets()

const placed = ref(props.habitat.decorations.map((d) => ({ ...d })))
const inTray = ref(props.tray.map((d) => ({ ...d })))
const selected = ref(null)
const playground = ref(null)
const overlay = ref(null)

const slots = computed(() => props.habitat.decorationSlots)
const full = computed(() => placed.value.length >= slots.value)
const isSmall = (d) => !!pets.decoration(d.itemId)?.small
const nameOf = (d) => pets.decoration(d.itemId)?.name || d.itemId
const decoSize = computed(() => playground.value?.decoSize || props.size)

// The tray groups identical items: "Bush ×2".
const trayGroups = computed(() => {
  const groups = new Map()
  for (const d of inTray.value) {
    if (!groups.has(d.itemId)) groups.set(d.itemId, [])
    groups.get(d.itemId).push(d)
  }
  return [...groups.entries()].map(([itemId, items]) => ({ itemId, items }))
})

function place(itemId) {
  if (full.value) return
  const i = inTray.value.findIndex((d) => d.itemId === itemId)
  if (i < 0) return
  const [d] = inTray.value.splice(i, 1)
  // Spread new items out a little so they don't land on top of each other.
  Object.assign(d, { x: 20 + ((placed.value.length * 23) % 60), lane: 'back', flipped: false })
  placed.value.push(d)
  selected.value = d.id
}

function remove(d) {
  placed.value = placed.value.filter((p) => p.id !== d.id)
  inTray.value.push(d)
  selected.value = null
}

// ---- Dragging --------------------------------------------------------------------
let drag = null
function onPointerDown(e, d) {
  e.preventDefault()
  e.currentTarget.setPointerCapture(e.pointerId)
  drag = { d, startX: e.clientX, startPct: d.x, moved: false }
}
function onPointerMove(e) {
  if (!drag) return
  const rect = overlay.value.getBoundingClientRect()
  const dx = e.clientX - drag.startX
  if (Math.abs(dx) > 5) drag.moved = true
  if (drag.moved) drag.d.x = Math.min(100, Math.max(0, drag.startPct + (dx / rect.width) * 100))
}
function onPointerUp() {
  if (!drag) return
  const { d, moved } = drag
  drag = null
  if (moved) selected.value = d.id
  else if (selected.value === d.id) d.flipped = !d.flipped
  else selected.value = d.id
}

const current = computed(() => placed.value.find((d) => d.id === selected.value) || null)

function save() {
  emit('save', placed.value.map((d) => ({ decorationId: d.id, x: Math.round(d.x * 10) / 10, lane: d.lane, flipped: d.flipped })))
}
</script>

<template>
  <div class="editor">
    <div class="position-relative">
      <PetPlayground ref="playground" :pets="walkers" :size="size" :height="height" :background="habitat.background" />
      <div ref="overlay" class="overlay" @pointermove="onPointerMove" @pointerup="onPointerUp" @pointercancel="onPointerUp" @click.self="selected = null">
        <div
          v-for="d in placed"
          :key="d.id"
          class="item"
          :class="[d.lane, { selected: selected === d.id }]"
          :style="{ left: `${d.x}%` }"
          @pointerdown="onPointerDown($event, d)"
        >
          <PetDecoration :item="d.itemId" :size="decoSize" :flipped="d.flipped" />
        </div>
      </div>
    </div>

    <div class="d-flex flex-wrap align-items-center gap-2 mt-2 toolbar">
      <template v-if="current">
        <span class="fw-semibold me-1">{{ nameOf(current) }}</span>
        <button type="button" class="btn btn-sm btn-outline-secondary" @click="current.flipped = !current.flipped">
          <i class="fa-solid fa-left-right me-1" />Flip
        </button>
        <div class="btn-group btn-group-sm" role="group" aria-label="Lane">
          <button type="button" class="btn" :class="current.lane === 'back' ? 'btn-secondary' : 'btn-outline-secondary'" @click="current.lane = 'back'">Behind pets</button>
          <button
            type="button"
            class="btn"
            :class="current.lane === 'front' ? 'btn-secondary' : 'btn-outline-secondary'"
            :disabled="!isSmall(current)"
            :title="isSmall(current) ? '' : 'Only small things fit in front'"
            @click="current.lane = 'front'"
          >
            In front
          </button>
        </div>
        <button type="button" class="btn btn-sm btn-outline-danger" @click="remove(current)"><i class="fa-solid fa-trash me-1" />Back to tray</button>
      </template>
      <span v-else class="small text-body-secondary">Drag things sideways to move them. Tap one to flip it or change it.</span>
      <span class="ms-auto small" :class="full ? 'text-danger' : 'text-body-secondary'">{{ placed.length }} / {{ slots }} spots used</span>
    </div>

    <div class="tray mt-2">
      <div class="small fw-semibold mb-1">Your decorations</div>
      <div v-if="!trayGroups.length" class="small text-body-secondary">
        Nothing in your tray. Buy decorations in the <RouterLink :to="{ name: 'store', hash: '#habitat' }">Pet Store</RouterLink>.
      </div>
      <div class="d-flex flex-wrap gap-2">
        <button
          v-for="g in trayGroups"
          :key="g.itemId"
          type="button"
          class="tray-item"
          :disabled="full"
          :title="full ? 'No spots left. Make room for more.' : `Add ${nameOf(g.items[0])}`"
          @click="place(g.itemId)"
        >
          <div class="tray-art"><PetDecoration :item="g.itemId" :size="48" /></div>
          <div class="small text-truncate">{{ nameOf(g.items[0]) }}<template v-if="g.items.length > 1"> ×{{ g.items.length }}</template></div>
        </button>
      </div>
    </div>

    <div class="d-flex justify-content-end gap-2 mt-3">
      <button type="button" class="btn btn-outline-secondary" :disabled="busy" @click="emit('cancel')">Cancel</button>
      <button type="button" class="btn btn-primary" :disabled="busy" @click="save">
        <span v-if="busy" class="spinner-border spinner-border-sm me-1" />Done
      </button>
    </div>
  </div>
</template>

<style scoped>
.overlay {
  position: absolute;
  inset: 0;
  z-index: 1100;
  border: 2px dashed rgba(112, 72, 232, 0.6);
  border-radius: 0.75rem;
  touch-action: none;
}
.item {
  position: absolute;
  transform: translateX(-50%);
  cursor: grab;
  touch-action: none;
  border-radius: 0.4rem;
}
.item.back {
  bottom: 22px;
}
.item.front {
  bottom: 0;
}
.item.selected {
  outline: 2px solid #7048e8;
  outline-offset: 2px;
  background: rgba(112, 72, 232, 0.12);
}
.item:active {
  cursor: grabbing;
}
.tray-item {
  width: 84px;
  padding: 0.35rem;
  border: 1px solid var(--bs-border-color);
  border-radius: 0.5rem;
  background: var(--bs-tertiary-bg);
  color: inherit;
}
.tray-item:disabled {
  opacity: 0.5;
}
.tray-art {
  display: flex;
  align-items: flex-end;
  justify-content: center;
  height: 56px;
}
</style>
