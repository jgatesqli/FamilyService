<script setup>
import { computed, nextTick, reactive, ref, watch } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import MemberMultiSelect from './MemberMultiSelect.vue'
import RecurrenceEditor from './RecurrenceEditor.vue'
import { calendarApi } from '@/api/calendar'
import { useDirtyGuard } from '@/composables/useUiGuards'
import { addDays, parseDate, toDateString } from '@/utils/format'

// Create or edit an event. For a recurring event, `scope` decides whether the whole series
// ('Series') or a single occurrence ('Occurrence', identified by `occurrenceStart`) is changed.
const open = defineModel({ type: Boolean, default: false })
const props = defineProps({
  // Existing event (CalendarEventDto) when editing; null to create.
  event: { type: Object, default: null },
  scope: { type: String, default: 'Series' },
  // The occurrence being edited (CalendarOccurrenceDto) when scope = 'Occurrence'.
  occurrence: { type: Object, default: null },
  // Prefill for new events: { start: 'YYYY-MM-DDTHH:mm:ss', end, allDay }
  defaults: { type: Object, default: null },
})
const emit = defineEmits(['saved'])

const form = reactive({
  title: '',
  isAllDay: false,
  startDate: '',
  startTime: '',
  endDate: '',
  endTime: '',
  memberIds: [],
  location: '',
  description: '',
  recurrenceRule: '',
})
const initial = ref('')
const error = ref('')
const busy = ref(false)

const isNew = computed(() => !props.event)
const editingOccurrence = computed(() => props.scope === 'Occurrence' && !!props.occurrence)
const title = computed(() => (isNew.value ? 'New event' : editingOccurrence.value ? 'Edit this event' : 'Edit event'))

const pad = (n) => String(n).padStart(2, '0')
const datePart = (iso) => iso?.slice(0, 10) || ''
const timePart = (iso) => iso?.slice(11, 16) || ''

function roundedNextHour() {
  const d = new Date()
  d.setHours(d.getHours() + 1, 0, 0, 0)
  return `${toDateString(d)}T${pad(d.getHours())}:00:00`
}

let filling = false

function fill() {
  filling = true
  nextTick(() => (filling = false))
  error.value = ''
  let source
  if (editingOccurrence.value) {
    source = { ...props.event, start: props.occurrence.start, end: props.occurrence.end, recurrenceRule: '' }
  } else if (props.event) {
    source = props.event
  } else {
    const start = props.defaults?.start || roundedNextHour()
    const allDay = !!props.defaults?.allDay
    let end = props.defaults?.end
    if (!end) {
      const s = new Date(start)
      end = allDay ? `${toDateString(addDays(s, 1))}T00:00:00` : `${toDateString(s)}T${pad(Math.min(s.getHours() + 1, 23))}:${pad(s.getMinutes())}:00`
    }
    source = { title: '', start, end, isAllDay: allDay, memberIds: [], location: '', description: '', recurrenceRule: '' }
  }

  form.title = source.title || ''
  form.isAllDay = !!source.isAllDay
  form.startDate = datePart(source.start)
  form.startTime = form.isAllDay ? '09:00' : timePart(source.start)
  // All-day end is exclusive in the API; show the last day instead.
  form.endDate = form.isAllDay ? toDateString(addDays(parseDate(source.end), -1)) : datePart(source.end)
  form.endTime = form.isAllDay ? '10:00' : timePart(source.end)
  if (form.isAllDay && form.endDate < form.startDate) form.endDate = form.startDate
  form.memberIds = [...(source.memberIds || [])]
  form.location = source.location || ''
  form.description = source.description || ''
  form.recurrenceRule = source.recurrenceRule || ''
  initial.value = JSON.stringify(form)
}

watch(open, (v) => v && fill(), { immediate: true })

const dirty = computed(() => open.value && JSON.stringify(form) !== initial.value)
useDirtyGuard(dirty)

// Moving the start keeps the event's length.
watch(
  () => [form.startDate, form.startTime],
  ([d, t], [oldD, oldT]) => {
    if (filling || !oldD || !d) return
    const oldStart = new Date(`${oldD}T${oldT || '00:00'}`)
    const newStart = new Date(`${d}T${t || '00:00'}`)
    const end = new Date(`${form.endDate}T${form.endTime || '00:00'}`)
    if (Number.isNaN(oldStart) || Number.isNaN(newStart) || Number.isNaN(end)) return
    const shifted = new Date(end.getTime() + (newStart - oldStart))
    form.endDate = toDateString(shifted)
    if (!form.isAllDay) form.endTime = `${pad(shifted.getHours())}:${pad(shifted.getMinutes())}`
  },
)

function body() {
  const start = form.isAllDay ? `${form.startDate}T00:00:00` : `${form.startDate}T${form.startTime}:00`
  const end = form.isAllDay ? `${toDateString(addDays(parseDate(form.endDate), 1))}T00:00:00` : `${form.endDate}T${form.endTime}:00`
  return {
    title: form.title.trim(),
    description: form.description.trim() || null,
    location: form.location.trim() || null,
    start,
    end,
    isAllDay: form.isAllDay,
    memberIds: form.memberIds,
    recurrenceRule: editingOccurrence.value ? null : form.recurrenceRule || null,
  }
}

async function save() {
  error.value = ''
  const b = body()
  if (!b.title) return (error.value = 'Please enter a title.')
  if (!form.startDate || !form.endDate || (!form.isAllDay && (!form.startTime || !form.endTime))) return (error.value = 'Please enter the date and time.')
  if (b.end < b.start) return (error.value = 'The event must end after it starts.')

  busy.value = true
  try {
    if (isNew.value) await calendarApi.create(b)
    else if (editingOccurrence.value) await calendarApi.update(props.event.id, b, 'Occurrence', props.occurrence.occurrenceStart)
    else await calendarApi.update(props.event.id, b, 'Series')
    initial.value = JSON.stringify(form)
    open.value = false
    emit('saved')
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <AppModal v-model="open" :title="title" size="lg" :dismissible="!dirty">
    <form id="event-form" @submit.prevent="save">
      <div class="mb-3">
        <label class="form-label" for="ev-title">Title</label>
        <input id="ev-title" v-model="form.title" class="form-control form-control-lg" maxlength="200" placeholder="e.g. Soccer practice" />
      </div>

      <div class="form-check form-switch mb-3">
        <input id="ev-allday" v-model="form.isAllDay" class="form-check-input" type="checkbox" role="switch" />
        <label class="form-check-label" for="ev-allday">All day</label>
      </div>

      <div class="row g-2 mb-3">
        <div class="col-6 col-md-3">
          <label class="form-label small" for="ev-sd">{{ form.isAllDay ? 'First day' : 'Starts' }}</label>
          <input id="ev-sd" v-model="form.startDate" type="date" class="form-control" required />
        </div>
        <div v-if="!form.isAllDay" class="col-6 col-md-3">
          <label class="form-label small" for="ev-st">&nbsp;</label>
          <input id="ev-st" v-model="form.startTime" type="time" class="form-control" step="300" required />
        </div>
        <div class="col-6 col-md-3">
          <label class="form-label small" for="ev-ed">{{ form.isAllDay ? 'Last day' : 'Ends' }}</label>
          <input id="ev-ed" v-model="form.endDate" type="date" class="form-control" :min="form.startDate" required />
        </div>
        <div v-if="!form.isAllDay" class="col-6 col-md-3">
          <label class="form-label small" for="ev-et">&nbsp;</label>
          <input id="ev-et" v-model="form.endTime" type="time" class="form-control" step="300" required />
        </div>
      </div>

      <div class="mb-3">
        <label class="form-label">Who</label>
        <MemberMultiSelect v-model="form.memberIds" />
      </div>

      <div v-if="!editingOccurrence && !(event && event.recurrenceParentId)" class="mb-3">
        <label class="form-label">Repeat</label>
        <RecurrenceEditor v-model="form.recurrenceRule" :start-date="form.startDate" />
      </div>
      <div v-else-if="editingOccurrence" class="alert alert-info py-2 small">
        <i class="fa-solid fa-repeat me-1" />Only this occurrence will change. The rest of the series stays the same.
      </div>

      <div class="mb-3">
        <label class="form-label" for="ev-loc">Location</label>
        <input id="ev-loc" v-model="form.location" class="form-control" maxlength="300" />
      </div>
      <div class="mb-1">
        <label class="form-label" for="ev-desc">Notes</label>
        <textarea id="ev-desc" v-model="form.description" class="form-control" rows="3" maxlength="4000" />
      </div>

      <div v-if="error" class="alert alert-danger mt-3 mb-0 py-2">{{ error }}</div>
    </form>
    <template #footer>
      <button type="button" class="btn btn-outline-secondary btn-touch" @click="open = false">Cancel</button>
      <button type="submit" form="event-form" class="btn btn-primary btn-touch px-4" :disabled="busy">
        <span v-if="busy" class="spinner-border spinner-border-sm me-2" />Save
      </button>
    </template>
  </AppModal>
</template>
