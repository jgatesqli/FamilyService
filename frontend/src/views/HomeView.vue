<script setup>
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import WeatherTodayPanel from '@/components/weather/WeatherTodayPanel.vue'
import ChoreList from '@/components/chores/ChoreList.vue'
import TodayMeals from '@/components/meals/TodayMeals.vue'
import ShoppingSummaryCard from '@/components/shopping/ShoppingSummaryCard.vue'
import PetPlayground from '@/components/pets/PetPlayground.vue'
import { calendarApi } from '@/api/calendar'
import { useChores } from '@/components/chores/useChores'
import { usePets } from '@/stores/pets'
import { useSession } from '@/stores/session'
import { useWeather } from '@/stores/weather'
import { useRealtime } from '@/composables/useRealtime'
import { addDays, formatDate, formatTime, toDateString } from '@/utils/format'

// Family dashboard. On a family display with nobody logged in it shows everyone; once a person
// logs in it leads with their own chores and events.
const session = useSession()
const weather = useWeather()

// Re-evaluate "today" every minute so the screen rolls over at midnight.
const now = ref(new Date())
let clock
onMounted(() => (clock = setInterval(() => (now.value = new Date()), 60000)))
onUnmounted(() => clearInterval(clock))
const today = computed(() => toDateString(now.value))

const me = computed(() => session.user)
const greeting = computed(() => {
  const h = now.value.getHours()
  const part = h < 12 ? 'Good morning' : h < 17 ? 'Good afternoon' : 'Good evening'
  return me.value ? `${part}, ${me.value.name}!` : `${part}!`
})

// ---- Chores ---------------------------------------------------------------
const { chores, loading: choresLoading } = useChores(() => ({ from: today.value, to: today.value, includeOverdue: true }))
const myChores = computed(() => (me.value ? chores.value.filter((c) => c.assigneeUserId === me.value.id) : []))
const otherChores = computed(() => (me.value ? chores.value.filter((c) => c.assigneeUserId !== me.value.id) : chores.value))
const awaiting = computed(() => chores.value.filter((c) => c.status === 'Completed').length)
const showEveryone = ref(false)
const choreProgress = computed(() => {
  const list = me.value ? myChores.value : chores.value
  const done = list.filter((c) => c.status !== 'Assigned').length
  return { done, total: list.length }
})

// ---- Events ---------------------------------------------------------------
const events = ref([])
const eventsError = ref('')

async function loadEvents() {
  try {
    events.value = await calendarApi.events(today.value, toDateString(addDays(now.value, 6)))
    eventsError.value = ''
  } catch (e) {
    if (!e.cancelled) eventsError.value = e.message
  }
}
onMounted(loadEvents)
watch(today, loadEvents)
const pets = usePets()
onMounted(pets.load)
useRealtime('pets', pets.load)
// Moods change overnight (a missed day makes a pet sad) without anything else changing.
watch(today, pets.load)

useRealtime('calendar', loadEvents)

// Parents see the whole family's day; kids see their own and family-wide events.
const relevant = (e) => !me.value || me.value.isParent || !e.memberIds.length || e.memberIds.includes(me.value.id)
const sortEvents = (list) => [...list].sort((a, b) => (a.isAllDay === b.isAllDay ? a.start.localeCompare(b.start) : a.isAllDay ? -1 : 1))

const todayEvents = computed(() =>
  sortEvents(events.value.filter((e) => e.start.slice(0, 10) <= today.value && e.end.slice(0, 10) >= today.value && relevant(e))),
)
const upcoming = computed(() => {
  const groups = new Map()
  for (const e of sortEvents(events.value.filter((e) => e.start.slice(0, 10) > today.value && relevant(e)))) {
    const day = e.start.slice(0, 10)
    if (!groups.has(day)) groups.set(day, [])
    groups.get(day).push(e)
  }
  return [...groups.entries()].slice(0, 4)
})

function eventTime(e) {
  if (e.isAllDay) return 'All day'
  return `${formatTime(e.start)} – ${formatTime(e.end)}`
}
function eventPast(e) {
  return !e.isAllDay && new Date(e.end) < now.value
}
function eventColor(e) {
  return e.isExternal && !e.memberIds.length && e.sourceColor ? e.sourceColor : session.memberColor(e.memberIds[0])
}
</script>

<template>
  <div class="dashboard">
    <div class="d-flex flex-wrap align-items-end justify-content-between gap-2 mb-3">
      <div>
        <h1 class="h3 mb-0">{{ greeting }}</h1>
        <div class="text-body-secondary">{{ formatDate(now, { weekday: 'long', month: 'long', day: 'numeric' }) }}</div>
      </div>
      <div v-if="choreProgress.total" class="text-end">
        <div class="small text-body-secondary">{{ me ? 'Your chores today' : 'Chores today' }}</div>
        <div class="fs-5 fw-semibold">{{ choreProgress.done }} / {{ choreProgress.total }} done</div>
      </div>
    </div>

    <!-- The family's pets wander along the top -->
    <section v-if="pets.walkers.length" class="fo-card mb-3 pets-card">
      <div class="d-flex justify-content-between align-items-center mb-2">
        <h2 class="fo-section-title mb-0"><i class="fa-solid fa-paw me-1" /> Our pets</h2>
        <RouterLink :to="{ name: 'pet' }" class="small">{{ me ? 'My pets' : 'Pets' }}</RouterLink>
      </div>
      <PetPlayground :pets="pets.walkers" :size="100" :height="170" background="auto" :rotate="4" />
    </section>

    <div class="dash-grid">
      <!-- Weather + today's schedule -->
      <section class="dash-col">
        <div v-if="weather.status !== 'not-configured'" class="fo-card mb-3">
          <WeatherTodayPanel :hours="8" />
        </div>

        <div class="fo-card mb-3">
          <div class="d-flex justify-content-between align-items-center mb-2">
            <h2 class="fo-section-title mb-0"><i class="fa-solid fa-calendar-day me-1" /> Today</h2>
            <RouterLink :to="{ name: 'calendar' }" class="small">Calendar</RouterLink>
          </div>
          <div v-if="eventsError" class="text-danger small">{{ eventsError }}</div>
          <div v-else-if="!todayEvents.length" class="text-body-secondary py-2">Nothing on the calendar today.</div>
          <ul v-else class="list-unstyled mb-0">
            <li v-for="e in todayEvents" :key="e.id" class="event-row" :class="{ past: eventPast(e) }" :style="{ '--ev': eventColor(e) }">
              <div class="event-time">{{ eventTime(e) }}</div>
              <div class="min-w-0 flex-grow-1">
                <div class="fw-semibold text-truncate">
                  {{ e.title }}
                  <i v-if="e.isRecurring" class="fa-solid fa-repeat small text-body-secondary ms-1" />
                </div>
                <div v-if="e.location" class="small text-body-secondary text-truncate">
                  <i class="fa-solid fa-location-dot me-1" />{{ e.location }}
                </div>
              </div>
              <div class="d-flex">
                <MemberAvatar v-for="id in e.memberIds.slice(0, 3)" :key="id" :member="session.memberById(id)" :size="26" class="ms-n1" />
              </div>
            </li>
          </ul>
        </div>

        <div v-if="upcoming.length" class="fo-card mb-3">
          <h2 class="fo-section-title"><i class="fa-solid fa-forward me-1" /> Coming up</h2>
          <div v-for="[day, list] in upcoming" :key="day" class="mb-2">
            <div class="small fw-semibold text-body-secondary">{{ formatDate(day) }}</div>
            <div v-for="e in list" :key="e.id" class="d-flex align-items-center gap-2 small py-1">
              <span class="color-dot" :style="{ background: eventColor(e) }" />
              <span class="text-nowrap text-body-secondary">{{ e.isAllDay ? 'All day' : formatTime(e.start) }}</span>
              <span class="text-truncate">{{ e.title }}</span>
            </div>
          </div>
        </div>
      </section>

      <!-- Chores -->
      <section class="dash-col dash-chores">
        <div class="fo-card mb-3">
          <div class="d-flex justify-content-between align-items-center mb-2">
            <h2 class="fo-section-title mb-0">
              <i class="fa-solid fa-broom me-1" /> {{ me ? 'My chores' : "Today's chores" }}
              <span v-if="awaiting && session.isParent" class="badge text-bg-warning ms-1">{{ awaiting }} to check</span>
            </h2>
            <RouterLink :to="{ name: 'chores' }" class="small">All chores</RouterLink>
          </div>
          <div v-if="choresLoading" class="text-center py-3"><span class="spinner-border spinner-border-sm" /></div>
          <template v-else-if="me">
            <ChoreList :chores="myChores" empty-text="Nothing for you today — nice! 🎉" />
            <button type="button" class="btn btn-link px-0 mt-2" @click="showEveryone = !showEveryone">
              {{ showEveryone ? 'Hide' : 'Show' }} everyone else's chores ({{ otherChores.length }})
            </button>
            <ChoreList v-if="showEveryone" :chores="otherChores" compact group-by-member :show-empty-members="false" />
          </template>
          <ChoreList v-else :chores="chores" group-by-member compact empty-text="No chores today." />
        </div>
      </section>

      <!-- Meals + shopping -->
      <section class="dash-col">
        <div class="fo-card mb-3">
          <TodayMeals :date="today" />
        </div>
        <ShoppingSummaryCard class="mb-3" />
      </section>
    </div>
  </div>
</template>

<style scoped>
.dash-grid {
  display: grid;
  gap: 0 1rem;
  /* minmax(0, …) lets wide content (e.g. the hourly weather strip) scroll instead of widening the page on phones. */
  grid-template-columns: minmax(0, 1fr);
}
@media (min-width: 992px) {
  .dash-grid {
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
  }
  .dash-chores {
    grid-row: span 2;
  }
}
@media (min-width: 1400px) {
  .dash-grid {
    grid-template-columns: minmax(0, 1fr) minmax(0, 1.4fr) minmax(0, 1fr);
  }
  .dash-chores {
    grid-row: auto;
  }
}
.event-row {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  padding: 0.55rem 0.5rem 0.55rem 0.75rem;
  border-left: 4px solid var(--ev);
  border-radius: 0.4rem;
  background: var(--bs-tertiary-bg);
  margin-bottom: 0.4rem;
}
.event-row.past {
  opacity: 0.55;
}
.event-time {
  width: 7.5rem;
  flex-shrink: 0;
  font-size: 0.9rem;
  color: var(--bs-secondary-color);
}
.min-w-0 {
  min-width: 0;
}
.ms-n1 {
  margin-left: -0.35rem;
  border: 2px solid var(--bs-body-bg);
}
</style>
