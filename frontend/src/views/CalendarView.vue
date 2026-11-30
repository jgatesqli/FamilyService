<script setup>
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import FullCalendar from '@fullcalendar/vue3'
import dayGridPlugin from '@fullcalendar/daygrid'
import listPlugin from '@fullcalendar/list'
import interactionPlugin from '@fullcalendar/interaction'
import CalendarFilterChips from '@/components/calendar/CalendarFilterChips.vue'
import DayChores from '@/components/calendar/DayChores.vue'
import DayMeals from '@/components/calendar/DayMeals.vue'
import WeatherTodayPanel from '@/components/weather/WeatherTodayPanel.vue'
import EventDetailModal from '@/components/calendar/EventDetailModal.vue'
import EventEditorModal from '@/components/calendar/EventEditorModal.vue'
import WeatherDayChip from '@/components/weather/WeatherDayChip.vue'
import { calendarApi, overlayApi } from '@/api/calendar'
import { useSession } from '@/stores/session'
import { useWeather } from '@/stores/weather'
import { useRealtime } from '@/composables/useRealtime'
import { addDays, contrastText, toDateString, toLocalIso } from '@/utils/format'

const session = useSession()
const router = useRouter()
useWeather()

// ---- Views ----------------------------------------------------------------
// No hour-by-hour grids: the day is a list (meals, events, chores) and the rest are plain calendars.
const VIEWS = [
  { key: 'listDay', label: 'Today', icon: 'fa-calendar-day' },
  { key: 'dayGridWeek', label: 'This Week', icon: 'fa-calendar-week' },
  { key: 'twoWeeks', label: 'Next 2 Weeks', icon: 'fa-table-cells' },
  { key: 'dayGridMonth', label: 'Month', icon: 'fa-calendar' },
  { key: 'listWeek', label: 'List', icon: 'fa-list', phoneOnly: true },
]

const isPhone = ref(window.matchMedia('(max-width: 767.98px)').matches)
const mq = window.matchMedia('(max-width: 767.98px)')
const onMq = (e) => (isPhone.value = e.matches)
onMounted(() => mq.addEventListener('change', onMq))
onUnmounted(() => mq.removeEventListener('change', onMq))

function readStored(key, fallback) {
  try {
    const v = localStorage.getItem(key)
    return v ? JSON.parse(v) : fallback
  } catch {
    return fallback
  }
}
function store(key, value) {
  try {
    localStorage.setItem(key, JSON.stringify(value))
  } catch {
    /* ignore */
  }
}

// Views saved before the time grids were removed map to their replacements.
const RENAMED_VIEWS = { timeGridDay: 'listDay', timeGridWeek: 'dayGridWeek' }
const view = ref(readStored('fo.calendar.view', isPhone.value ? 'listWeek' : 'dayGridWeek'))
view.value = RENAMED_VIEWS[view.value] || view.value
if (!VIEWS.some((v) => v.key === view.value)) view.value = 'dayGridWeek'
const visibleViews = computed(() => VIEWS.filter((v) => !v.phoneOnly || isPhone.value || view.value === v.key))

const hidden = ref(readStored('fo.calendar.hidden', []))
watch(hidden, (v) => store('fo.calendar.hidden', v), { deep: true })

const fc = ref(null)
const api = () => fc.value?.getApi()
const title = ref('')
const range = ref(null) // { start: Date, end: Date } (end exclusive)

function setView(key) {
  view.value = key
  store('fo.calendar.view', key)
  api()?.changeView(key)
}

// ---- Data -----------------------------------------------------------------
const occurrences = ref([])
const meals = ref([])
const chores = ref([])
const loading = ref(false)
const error = ref('')
let loadSeq = 0

const isDayView = computed(() => view.value === 'listDay')
const dayKey = computed(() => (range.value ? toDateString(range.value.start) : toDateString(new Date())))

async function load() {
  if (!range.value) return
  const seq = ++loadSeq
  const from = toDateString(range.value.start)
  const to = toDateString(addDays(range.value.end, -1))
  loading.value = true
  error.value = ''
  try {
    const [events, mealList, choreList] = await Promise.all([
      calendarApi.events(from, to),
      overlayApi.meals(from, to),
      isDayView.value ? overlayApi.chores(from, to) : Promise.resolve([]),
    ])
    if (seq !== loadSeq) return
    occurrences.value = events
    meals.value = Array.isArray(mealList) ? mealList : []
    chores.value = Array.isArray(choreList) ? choreList : []
  } catch (e) {
    if (seq === loadSeq && !e.cancelled) error.value = e.message
  } finally {
    if (seq === loadSeq) loading.value = false
  }
}

useRealtime(['calendar', 'meals', 'chores', 'users'], load)

// ---- Mapping to FullCalendar events ------------------------------------------
const familyColor = computed(() => session.household?.familyColor || '#6c757d')
const mealColor = computed(() => session.household?.mealColor || '#f59f00')

function isVisible(o) {
  if (!o.memberIds.length) return !hidden.value.includes('family')
  return o.memberIds.some((id) => !hidden.value.includes(id))
}

const MEAL_TIMES = { Breakfast: '08:00', Lunch: '12:00', Snack: '15:00', Dinner: '18:00' }

const fcEvents = computed(() => {
  const list = occurrences.value.filter(isVisible).map((o) => {
    const color = o.memberIds.length ? session.memberColor(o.memberIds[0]) : familyColor.value
    return {
      id: o.id,
      title: o.title,
      start: o.start,
      end: o.end,
      allDay: o.isAllDay,
      backgroundColor: color,
      borderColor: color,
      textColor: contrastText(color),
      extendedProps: { kind: 'event', occurrence: o },
    }
  })

  // The day view shows meals in their own card above the events.
  if (!hidden.value.includes('meals') && !isDayView.value) {
    for (const m of meals.value) {
      const name = m.displayName || m.title || m.mealType
      const time = m.time?.slice(0, 5)
      const ev = {
        id: `meal:${m.id}`,
        title: `🍽 ${name}`,
        backgroundColor: mealColor.value,
        borderColor: mealColor.value,
        textColor: contrastText(mealColor.value),
        extendedProps: { kind: 'meal', meal: m },
      }
      if (time) {
        const start = `${m.date}T${time}:00`
        const end = new Date(`${m.date}T${time}:00`)
        end.setHours(end.getHours() + 1)
        list.push({ ...ev, start, end: toLocalIso(end), allDay: false })
      } else {
        list.push({ ...ev, start: m.date, allDay: true, extendedProps: { ...ev.extendedProps, suggestedTime: MEAL_TIMES[m.mealType] } })
      }
    }
  }
  return list
})

// ---- Interaction ------------------------------------------------------------
const canCreate = computed(() => !session.user || session.isParent)

const detailOpen = ref(false)
const detailOccurrence = ref(null)

const editorOpen = ref(false)
const editorEvent = ref(null)
const editorScope = ref('Series')
const editorOccurrence = ref(null)
const editorDefaults = ref(null)

function openCreate(defaults = null) {
  editorEvent.value = null
  editorScope.value = 'Series'
  editorOccurrence.value = null
  editorDefaults.value = defaults
  editorOpen.value = true
}

async function onEdit({ occurrence, scope }) {
  try {
    editorEvent.value = await calendarApi.get(occurrence.eventId)
  } catch (e) {
    if (!e.cancelled) error.value = e.message
    return
  }
  editorScope.value = scope
  editorOccurrence.value = scope === 'Occurrence' ? occurrence : null
  editorDefaults.value = null
  detailOpen.value = false
  await nextTick()
  editorOpen.value = true
}

function onEventClick(info) {
  const { kind, occurrence } = info.event.extendedProps
  if (kind === 'meal') {
    router.push({ name: 'meals' })
    return
  }
  detailOccurrence.value = occurrence
  detailOpen.value = true
}

function onDateClick(info) {
  if (!canCreate.value) return
  if (info.allDay) {
    openCreate({ start: `${toDateString(info.date)}T00:00:00`, end: `${toDateString(addDays(info.date, 1))}T00:00:00`, allDay: true })
  } else {
    const end = new Date(info.date)
    end.setHours(end.getHours() + 1)
    openCreate({ start: toLocalIso(info.date), end: toLocalIso(end), allDay: false })
  }
}

function onSelect(info) {
  if (!canCreate.value) return
  api()?.unselect()
  openCreate({ start: toLocalIso(info.start), end: toLocalIso(info.end), allDay: info.allDay })
}

// ---- FullCalendar options ------------------------------------------------------
const isListView = computed(() => view.value.startsWith('list'))

const options = computed(() => ({
  plugins: [dayGridPlugin, listPlugin, interactionPlugin],
  initialView: view.value,
  headerToolbar: false,
  height: isListView.value ? 'auto' : '100%',
  firstDay: session.household?.weekStartsOn ?? 0,
  expandRows: true,
  dayMaxEventRows: 4,
  eventDisplay: 'block',
  displayEventEnd: false,
  eventTimeFormat: { hour: 'numeric', minute: '2-digit', meridiem: 'short' },
  selectable: canCreate.value,
  selectMirror: true,
  selectLongPressDelay: 350,
  longPressDelay: 350,
  noEventsContent: 'Nothing on the calendar.',
  views: {
    // Two rows of seven days (this week and next) rather than 14 narrow columns.
    twoWeeks: { type: 'dayGrid', duration: { weeks: 2 } },
    // A single week has room to list every event in full.
    dayGridWeek: { dayHeaderFormat: { weekday: 'short', day: 'numeric' }, dayMaxEventRows: false },
    listDay: { listDayFormat: false, listDaySideFormat: false },
    listWeek: { listDayFormat: { weekday: 'long', month: 'short', day: 'numeric' }, listDaySideFormat: false },
  },
  events: fcEvents.value,
  eventClick: onEventClick,
  dateClick: onDateClick,
  select: onSelect,
  datesSet: (info) => {
    title.value = info.view.title
    const changed = !range.value || +range.value.start !== +info.start || +range.value.end !== +info.end
    range.value = { start: info.start, end: info.end }
    if (view.value !== info.view.type) view.value = info.view.type
    if (changed) load()
  },
}))

// Leaving the day view no longer needs chores; entering it does.
watch(isDayView, () => load())

function memberDots(occurrence) {
  return (occurrence?.memberIds || []).slice(1).map((id) => session.memberColor(id))
}
</script>

<template>
  <div class="calendar-page">
    <!-- Toolbar -->
    <div class="d-flex flex-wrap align-items-center gap-2 mb-2">
      <div class="btn-group">
        <button type="button" class="btn btn-outline-secondary btn-touch" aria-label="Previous" @click="api()?.prev()">
          <i class="fa-solid fa-chevron-left" />
        </button>
        <button type="button" class="btn btn-outline-secondary btn-touch" @click="api()?.today()">Today</button>
        <button type="button" class="btn btn-outline-secondary btn-touch" aria-label="Next" @click="api()?.next()">
          <i class="fa-solid fa-chevron-right" />
        </button>
      </div>
      <h2 class="h5 mb-0 me-auto text-truncate">
        {{ title }}
        <span v-if="loading" class="spinner-border spinner-border-sm ms-2 text-body-secondary" />
      </h2>
      <div class="btn-group view-switch" role="group" aria-label="Calendar view">
        <button
          v-for="v in visibleViews"
          :key="v.key"
          type="button"
          class="btn btn-touch"
          :class="view === v.key ? 'btn-primary' : 'btn-outline-primary'"
          @click="setView(v.key)"
        >
          <i class="fa-solid d-md-none" :class="v.icon" /><span class="d-none d-md-inline">{{ v.label }}</span>
        </button>
      </div>
      <button v-if="canCreate" type="button" class="btn btn-success btn-touch" @click="openCreate()">
        <i class="fa-solid fa-plus" /><span class="d-none d-sm-inline ms-1">Event</span>
      </button>
    </div>

    <CalendarFilterChips v-model="hidden" class="mb-2" />
    <div v-if="error" class="alert alert-danger py-2">{{ error }}</div>

    <div class="row g-3">
      <div :class="isDayView ? 'col-lg-8 d-flex flex-column gap-3' : 'col-12'">
        <DayMeals v-if="isDayView && !hidden.includes('meals')" :meals="meals.filter((m) => m.date === dayKey)" />
        <div class="fo-card p-2 calendar-shell" :class="{ 'list-mode': isListView }">
          <FullCalendar ref="fc" :options="options">
            <template #eventContent="arg">
              <div class="fo-event">
                <span v-if="arg.timeText && !arg.event.allDay" class="fo-event-time">{{ arg.timeText }}</span>
                <span class="fo-event-title">{{ arg.event.title }}</span>
                <span
                  v-for="(c, i) in memberDots(arg.event.extendedProps.occurrence)"
                  :key="i"
                  class="fo-event-dot"
                  :style="{ background: c }"
                />
                <i v-if="arg.event.extendedProps.occurrence?.isRecurring" class="fa-solid fa-repeat fo-event-icon" />
                <i v-if="arg.event.extendedProps.occurrence?.isExternal" class="fa-solid fa-link fo-event-icon" />
              </div>
            </template>
            <template #dayCellContent="arg">
              <div class="d-flex align-items-center justify-content-between w-100 gap-1">
                <WeatherDayChip :date="toDateString(arg.date)" />
                <span class="ms-auto">{{ arg.dayNumberText }}</span>
              </div>
            </template>
          </FullCalendar>
        </div>
        <DayChores v-if="isDayView" :chores="chores" />
      </div>
      <div v-if="isDayView" class="col-lg-4">
        <section class="fo-card">
          <div class="fo-section-title">Weather</div>
          <WeatherTodayPanel :date="dayKey" :hours="10" />
        </section>
      </div>
    </div>

    <EventDetailModal v-model="detailOpen" :occurrence="detailOccurrence" @edit="onEdit" @deleted="load" />
    <EventEditorModal
      v-model="editorOpen"
      :event="editorEvent"
      :scope="editorScope"
      :occurrence="editorOccurrence"
      :defaults="editorDefaults"
      @saved="load"
    />
  </div>
</template>

<style scoped>
.calendar-shell {
  height: calc(100dvh - 215px);
  min-height: 520px;
}
.calendar-shell.list-mode {
  height: auto;
  min-height: 0;
}
.view-switch .btn {
  white-space: nowrap;
}

/* Theme FullCalendar with Bootstrap's variables so light/dark both work. */
.calendar-shell :deep(.fc) {
  --fc-border-color: var(--bs-border-color);
  --fc-page-bg-color: var(--bs-body-bg);
  --fc-neutral-bg-color: var(--bs-tertiary-bg);
  --fc-today-bg-color: rgba(var(--bs-primary-rgb), 0.08);
  --fc-list-event-hover-bg-color: var(--bs-tertiary-bg);
  --fc-now-indicator-color: var(--bs-danger);
  --fc-event-border-color: transparent;
  height: 100%;
}
.calendar-shell :deep(.fc-col-header-cell-cushion),
.calendar-shell :deep(.fc-daygrid-day-number),
.calendar-shell :deep(.fc-list-day-text),
.calendar-shell :deep(.fc-list-day-side-text) {
  color: var(--bs-body-color);
  text-decoration: none;
}
.calendar-shell :deep(.fc-daygrid-day-top) {
  flex-direction: row;
  padding: 0 0.25rem;
}
.calendar-shell :deep(.fc-daygrid-day-number) {
  width: 100%;
}
.calendar-shell :deep(.fc-day-today .fc-daygrid-day-number span.ms-auto) {
  background: var(--bs-primary);
  color: #fff;
  border-radius: var(--fo-sketch-radius);
  padding: 0 0.45rem;
}
.calendar-shell :deep(.fc-event) {
  border-radius: 0.4rem;
  cursor: pointer;
}
/* Sketchy paints table cells white, which shows through the grid in dark mode. */
.calendar-shell :deep(.fc td),
.calendar-shell :deep(.fc th) {
  background-color: transparent;
}
.calendar-shell.list-mode :deep(.fc-list-empty-cushion) {
  margin: 1.5rem 0;
}
/* List views already show the time in their own column. */
.calendar-shell :deep(.fc-list-event) .fo-event-time {
  display: none;
}
.fo-event {
  display: flex;
  align-items: center;
  gap: 0.3rem;
  overflow: hidden;
  padding: 0.05rem 0.25rem;
  font-size: 0.85rem;
  line-height: 1.25;
}
.fo-event-time {
  font-weight: 600;
  flex-shrink: 0;
}
.fo-event-title {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  flex-grow: 1;
}
.fo-event-dot {
  width: 0.6rem;
  height: 0.6rem;
  border-radius: 50%;
  border: 1px solid rgba(255, 255, 255, 0.8);
  flex-shrink: 0;
}
.fo-event-icon {
  font-size: 0.65rem;
  opacity: 0.8;
  flex-shrink: 0;
}
/* List view rows inherit the body color rather than the event color. */
.calendar-shell :deep(.fc-list-event) .fo-event {
  color: var(--bs-body-color);
}
</style>
