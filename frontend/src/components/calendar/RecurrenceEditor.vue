<script setup>
import { computed, ref, watch } from 'vue'
import { WEEKDAYS, buildRule, dateToUntil, describeRule, parseRule, untilToDate } from './recurrence'

// Edits an RRULE string (v-model). Empty string = does not repeat.
const model = defineModel({ type: String, default: '' })
const props = defineProps({
  // "YYYY-MM-DD" of the first occurrence, used for sensible weekly/monthly defaults.
  startDate: { type: String, default: '' },
})

const mode = ref('none') // none | DAILY | WEEKLY | MONTHLY | YEARLY | custom
const interval = ref(1)
const weekdays = ref([])
const endMode = ref('never') // never | until | count
const until = ref('')
const count = ref(10)
const custom = ref('')

function startWeekday() {
  if (!props.startDate) return 'MO'
  return WEEKDAYS[new Date(`${props.startDate}T00:00:00`).getDay()].code
}

// Load from the model once (and when it is replaced from outside).
let syncing = false
function load(rule) {
  syncing = true
  const p = parseRule(rule)
  const simple = ['FREQ', 'INTERVAL', 'BYDAY', 'UNTIL', 'COUNT', 'WKST']
  if (!rule) mode.value = 'none'
  else if (!['DAILY', 'WEEKLY', 'MONTHLY', 'YEARLY'].includes(p.FREQ) || Object.keys(p).some((k) => !simple.includes(k)) || (p.BYDAY && p.FREQ !== 'WEEKLY'))
    mode.value = 'custom'
  else mode.value = p.FREQ
  interval.value = Number(p.INTERVAL || 1)
  weekdays.value = p.BYDAY ? p.BYDAY.split(',') : [startWeekday()]
  endMode.value = p.UNTIL ? 'until' : p.COUNT ? 'count' : 'never'
  until.value = untilToDate(p.UNTIL)
  count.value = Number(p.COUNT || 10)
  custom.value = rule || ''
  syncing = false
}
load(model.value)
watch(model, (v) => {
  if (v !== current.value) load(v)
})

const current = computed(() => {
  if (mode.value === 'none') return ''
  if (mode.value === 'custom') return custom.value.trim().replace(/^RRULE:/i, '')
  return buildRule({
    FREQ: mode.value,
    INTERVAL: interval.value > 1 ? interval.value : '',
    BYDAY: mode.value === 'WEEKLY' && weekdays.value.length ? WEEKDAYS.map((w) => w.code).filter((c) => weekdays.value.includes(c)).join(',') : '',
    UNTIL: endMode.value === 'until' ? dateToUntil(until.value) : '',
    COUNT: endMode.value === 'count' ? count.value : '',
  })
})

watch(current, (v) => {
  if (!syncing && v !== model.value) model.value = v
})

function toggleDay(code) {
  weekdays.value = weekdays.value.includes(code) ? weekdays.value.filter((d) => d !== code) : [...weekdays.value, code]
}

const unitLabel = computed(() => ({ DAILY: 'days', WEEKLY: 'weeks', MONTHLY: 'months', YEARLY: 'years' })[mode.value] || '')
</script>

<template>
  <div class="recurrence-editor">
    <select v-model="mode" class="form-select" aria-label="Repeat">
      <option value="none">Does not repeat</option>
      <option value="DAILY">Daily</option>
      <option value="WEEKLY">Weekly</option>
      <option value="MONTHLY">Monthly</option>
      <option value="YEARLY">Yearly</option>
      <option value="custom">Custom rule…</option>
    </select>

    <template v-if="mode !== 'none' && mode !== 'custom'">
      <div class="d-flex align-items-center gap-2 mt-2">
        <span>Every</span>
        <input v-model.number="interval" type="number" min="1" max="99" class="form-control" style="width: 80px" />
        <span>{{ unitLabel }}</span>
      </div>

      <div v-if="mode === 'WEEKLY'" class="d-flex flex-wrap gap-1 mt-2" role="group" aria-label="Days of the week">
        <button
          v-for="w in WEEKDAYS"
          :key="w.code"
          type="button"
          class="btn day-btn"
          :class="weekdays.includes(w.code) ? 'btn-primary' : 'btn-outline-secondary'"
          :aria-pressed="weekdays.includes(w.code)"
          @click="toggleDay(w.code)"
        >
          {{ w.short }}
        </button>
      </div>

      <div class="d-flex flex-wrap align-items-center gap-2 mt-2">
        <span>Ends</span>
        <select v-model="endMode" class="form-select" style="width: auto">
          <option value="never">never</option>
          <option value="until">on date</option>
          <option value="count">after</option>
        </select>
        <input v-if="endMode === 'until'" v-model="until" type="date" class="form-control" style="width: auto" />
        <template v-if="endMode === 'count'">
          <input v-model.number="count" type="number" min="1" max="999" class="form-control" style="width: 90px" />
          <span>times</span>
        </template>
      </div>
    </template>

    <div v-if="mode === 'custom'" class="mt-2">
      <input v-model="custom" class="form-control font-monospace" placeholder="FREQ=MONTHLY;BYDAY=1SA" />
      <div class="form-text">An iCalendar RRULE, e.g. <code>FREQ=MONTHLY;BYDAY=1SA</code> (first Saturday of every month).</div>
    </div>

    <div v-if="current" class="form-text"><i class="fa-solid fa-repeat me-1" />{{ describeRule(current) }}</div>
  </div>
</template>

<style scoped>
.day-btn {
  min-width: 52px;
  min-height: 44px;
}
</style>
