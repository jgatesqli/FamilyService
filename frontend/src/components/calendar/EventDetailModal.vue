<script setup>
import { computed, ref, watch } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import { calendarApi } from '@/api/calendar'
import { useSession } from '@/stores/session'
import { describeRule } from './recurrence'
import { addDays, formatDate, formatTime, parseDate } from '@/utils/format'

// Shows an occurrence; parents can edit or delete it (choosing "this event" or "all events" for series).
const open = defineModel({ type: Boolean, default: false })
const props = defineProps({
  occurrence: { type: Object, default: null }, // CalendarOccurrenceDto
})
const emit = defineEmits(['edit', 'deleted'])

const session = useSession()
const pending = ref(null) // 'edit' | 'delete' while choosing a scope
const confirmDelete = ref(null) // scope awaiting confirmation
const busy = ref(false)
const error = ref('')

watch(open, (v) => {
  if (v) {
    pending.value = null
    confirmDelete.value = null
    error.value = ''
  }
})

const o = computed(() => props.occurrence)
// Logged-out family displays may try (the API will ask who you are); children can't edit.
const canEdit = computed(() => o.value && !o.value.isExternal && (!session.user || session.isParent))
const members = computed(() => (o.value?.memberIds || []).map((id) => session.memberById(id)).filter(Boolean))
const color = computed(() => (members.value[0]?.color || o.value?.sourceColor || session.household?.familyColor || '#6c757d'))

const when = computed(() => {
  const x = o.value
  if (!x) return ''
  if (x.isAllDay) {
    const first = parseDate(x.start)
    const last = addDays(parseDate(x.end), -1)
    return last > first ? `${formatDate(first)} – ${formatDate(last)}` : formatDate(first, { weekday: 'long', month: 'long', day: 'numeric' })
  }
  const sameDay = x.start.slice(0, 10) === x.end.slice(0, 10)
  return sameDay
    ? `${formatDate(x.start, { weekday: 'long', month: 'long', day: 'numeric' })} · ${formatTime(x.start)} – ${formatTime(x.end)}`
    : `${formatDate(x.start)} ${formatTime(x.start)} – ${formatDate(x.end)} ${formatTime(x.end)}`
})

function startEdit() {
  if (o.value.isRecurring) pending.value = 'edit'
  else emit('edit', { occurrence: o.value, scope: 'Series' })
}

function chooseScope(scope) {
  if (pending.value === 'edit') emit('edit', { occurrence: o.value, scope })
  else confirmDelete.value = scope
  pending.value = null
}

function startDelete() {
  if (o.value.isRecurring) pending.value = 'delete'
  else confirmDelete.value = 'Series'
}

async function doDelete() {
  busy.value = true
  error.value = ''
  try {
    const scope = confirmDelete.value
    await calendarApi.remove(o.value.eventId, scope, scope === 'Occurrence' ? o.value.occurrenceStart : undefined)
    open.value = false
    emit('deleted')
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <AppModal v-model="open" :fullscreen-mobile="false">
    <template #header>
      <div class="d-flex align-items-center gap-2 min-w-0">
        <span class="color-bar" :style="{ background: color }" />
        <h5 class="modal-title text-truncate">{{ o?.title }}</h5>
      </div>
    </template>

    <template v-if="o">
      <p class="mb-2"><i class="fa-regular fa-clock fa-fw me-2 text-body-secondary" />{{ when }}</p>
      <p v-if="o.isRecurring" class="mb-2"><i class="fa-solid fa-repeat fa-fw me-2 text-body-secondary" />{{ describeRule(o.recurrenceRule) }}</p>
      <p v-if="o.location" class="mb-2"><i class="fa-solid fa-location-dot fa-fw me-2 text-body-secondary" />{{ o.location }}</p>
      <div class="d-flex align-items-center flex-wrap gap-2 mb-2">
        <i class="fa-solid fa-user-group fa-fw me-1 text-body-secondary" />
        <template v-if="members.length">
          <span v-for="m in members" :key="m.id" class="d-inline-flex align-items-center gap-1 me-2">
            <MemberAvatar :member="m" :size="26" />{{ m.name }}
          </span>
        </template>
        <span v-else>Whole family</span>
      </div>
      <p v-if="o.isExternal" class="mb-2 small text-body-secondary">
        <i class="fa-solid fa-link fa-fw me-2" />From the <strong>{{ o.sourceName }}</strong> calendar (read-only here)
      </p>
      <p v-if="o.description" class="mt-3 mb-0 description">{{ o.description }}</p>

      <div v-if="pending" class="alert alert-secondary mt-3 mb-0">
        <div class="mb-2 fw-semibold">{{ pending === 'edit' ? 'Change' : 'Delete' }} which events?</div>
        <div class="d-flex flex-wrap gap-2">
          <button type="button" class="btn btn-outline-primary btn-touch" @click="chooseScope('Occurrence')">Just this one</button>
          <button type="button" class="btn btn-outline-primary btn-touch" @click="chooseScope('Series')">All events in the series</button>
          <button type="button" class="btn btn-link" @click="pending = null">Cancel</button>
        </div>
      </div>

      <div v-if="confirmDelete" class="alert alert-danger mt-3 mb-0">
        <div class="mb-2">
          {{ confirmDelete === 'Occurrence' ? 'Delete this occurrence?' : o.isRecurring ? 'Delete every event in this series?' : 'Delete this event?' }}
        </div>
        <div class="d-flex gap-2">
          <button type="button" class="btn btn-danger btn-touch" :disabled="busy" @click="doDelete">Delete</button>
          <button type="button" class="btn btn-outline-secondary btn-touch" @click="confirmDelete = null">Keep it</button>
        </div>
      </div>
      <div v-if="error" class="text-danger small mt-2">{{ error }}</div>
    </template>

    <template v-if="canEdit && !pending && !confirmDelete" #footer>
      <button type="button" class="btn btn-outline-danger btn-touch me-auto" @click="startDelete"><i class="fa-solid fa-trash me-1" />Delete</button>
      <button type="button" class="btn btn-primary btn-touch px-4" @click="startEdit"><i class="fa-solid fa-pen me-1" />Edit</button>
    </template>
  </AppModal>
</template>

<style scoped>
.color-bar {
  width: 6px;
  height: 1.6rem;
  border-radius: 3px;
  flex-shrink: 0;
}
.min-w-0 {
  min-width: 0;
}
.description {
  white-space: pre-wrap;
}
</style>
