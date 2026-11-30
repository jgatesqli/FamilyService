<script setup>
import { computed, reactive, ref, watch } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import { choresApi } from '@/api/chores'
import { useSession } from '@/stores/session'
import { useDirtyGuard } from '@/composables/useUiGuards'
import { isoDay, WEEKDAYS } from './useChores'

// Create a chore, edit one chore, or edit a whole repeating chore (mode "series").
const props = defineProps({
  modelValue: { type: Boolean, default: false },
  chore: { type: Object, default: null },
  mode: { type: String, default: 'instance' }, // 'instance' | 'series'
  defaultAssigneeId: { type: String, default: null },
  zIndex: { type: Number, default: 1055 },
})
const emit = defineEmits(['update:modelValue', 'saved'])

const session = useSession()
const COIN_PRESETS = [0, 1, 5, 10, 25]
const form = reactive({})
const repeat = reactive({})
const templates = ref([])
const templateId = ref('')
const saveAsTemplate = ref(false)
const error = ref('')
const busy = ref(false)
let initial = ''

const isNew = computed(() => !props.chore)
const showRepeat = computed(() => isNew.value || props.mode === 'series')
const title = computed(() => (isNew.value ? 'New chore' : props.mode === 'series' ? 'Edit repeating chore' : 'Edit chore'))
const snapshot = () => JSON.stringify({ form, repeat })

function reset() {
  const c = props.chore
  Object.assign(form, {
    title: c?.title || '',
    description: c?.description || '',
    assigneeUserId: c?.assigneeUserId || props.defaultAssigneeId || session.user?.id || session.members[0]?.id || null,
    dueDate: c ? c.dueDate || '' : isoDay(0),
    dueTime: c?.dueTime ? c.dueTime.slice(0, 5) : '',
    coins: c?.coins ?? 0,
  })
  const r = props.mode === 'series' && c?.repeat ? c.repeat : null
  Object.assign(repeat, {
    frequency: r?.frequency || 'none',
    interval: r?.interval || 1,
    weekdays: r?.weekdays ? [...r.weekdays] : [],
    monthDay: r?.monthDay ?? null,
    endDate: r?.endDate || '',
  })
  templateId.value = ''
  saveAsTemplate.value = false
  error.value = ''
  initial = snapshot()
}

async function loadTemplates() {
  try {
    templates.value = await choresApi.listTemplates()
  } catch {
    templates.value = []
  }
}

watch(
  () => props.modelValue,
  (open) => {
    if (!open) return
    reset()
    if (isNew.value) loadTemplates()
  },
  { immediate: true },
)

const dirty = computed(() => props.modelValue && snapshot() !== initial)
useDirtyGuard(dirty)

function applyTemplate() {
  const t = templates.value.find((x) => x.id === templateId.value)
  if (!t) return
  form.title = t.title
  form.description = t.description || ''
  form.coins = t.coins ?? 0
}

function toggleDay(code) {
  const i = repeat.weekdays.indexOf(code)
  if (i >= 0) repeat.weekdays.splice(i, 1)
  else repeat.weekdays.push(code)
}

// When switching to weekly/monthly, preselect the start date's weekday / day of month.
watch(
  () => repeat.frequency,
  (f) => {
    const start = form.dueDate ? new Date(`${form.dueDate}T00:00:00`) : new Date()
    if (f === 'weekly' && !repeat.weekdays.length) repeat.weekdays.push(WEEKDAYS[start.getDay()].code)
    if (f === 'monthly' && repeat.monthDay == null) repeat.monthDay = start.getDate()
  },
)

const intervalUnit = computed(() => ({ daily: 'day', weekly: 'week', monthly: 'month' })[repeat.frequency] || '')

function close() {
  emit('update:modelValue', false)
}

async function save() {
  error.value = ''
  if (!form.title.trim()) return (error.value = 'Give the chore a name.')
  if (!form.assigneeUserId) return (error.value = 'Choose who the chore is for.')
  if (repeat.frequency === 'weekly' && !repeat.weekdays.length) return (error.value = 'Pick at least one day of the week.')

  const body = {
    title: form.title.trim(),
    description: form.description.trim() || null,
    assigneeUserId: form.assigneeUserId,
    dueDate: form.dueDate || null,
    dueTime: form.dueTime ? `${form.dueTime}:00` : null,
    coins: Math.max(0, Math.round(Number(form.coins) || 0)),
    repeat:
      showRepeat.value && repeat.frequency !== 'none'
        ? {
            frequency: repeat.frequency,
            interval: Number(repeat.interval) || 1,
            weekdays: repeat.frequency === 'weekly' ? repeat.weekdays : null,
            monthDay: repeat.frequency === 'monthly' ? Number(repeat.monthDay) : null,
            endDate: repeat.endDate || null,
          }
        : null,
  }

  busy.value = true
  try {
    if (isNew.value) await choresApi.create(body)
    else if (props.mode === 'series') await choresApi.updateSeries(props.chore.seriesId, body)
    else await choresApi.update(props.chore.id, body)

    if (saveAsTemplate.value) {
      try {
        await choresApi.createTemplate({ title: body.title, description: body.description, coins: body.coins })
      } catch {
        /* the chore itself was saved; a failed template is not worth an error */
      }
    }
    initial = snapshot()
    emit('saved')
    close()
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <AppModal :model-value="modelValue" :title="title" size="lg" :dismissible="!dirty" :z-index="zIndex" @update:model-value="emit('update:modelValue', $event)">
    <form id="chore-editor" @submit.prevent="save">
      <div v-if="isNew && templates.length" class="mb-3">
        <label class="form-label" for="ce-template">Start from a saved chore</label>
        <select id="ce-template" v-model="templateId" class="form-select" @change="applyTemplate">
          <option value="">—</option>
          <option v-for="t in templates" :key="t.id" :value="t.id">{{ t.title }}</option>
        </select>
      </div>

      <div class="mb-3">
        <label class="form-label" for="ce-title">Chore</label>
        <input id="ce-title" v-model="form.title" class="form-control form-control-lg" maxlength="200" placeholder="e.g. Empty the dishwasher" required />
      </div>
      <div class="mb-3">
        <label class="form-label" for="ce-desc">Details (optional)</label>
        <textarea id="ce-desc" v-model="form.description" class="form-control" rows="2" maxlength="2000" />
      </div>

      <div class="mb-3">
        <label class="form-label d-block">Who's doing it?</label>
        <div class="assignee-grid">
          <button
            v-for="m in session.members"
            :key="m.id"
            type="button"
            class="btn assignee"
            :class="{ active: form.assigneeUserId === m.id }"
            @click="form.assigneeUserId = m.id"
          >
            <MemberAvatar :member="m" :size="36" />
            <span class="text-truncate">{{ m.name }}</span>
          </button>
        </div>
      </div>

      <div class="row g-3 mb-3">
        <div class="col-sm-6">
          <label class="form-label" for="ce-date">{{ showRepeat && repeat.frequency !== 'none' ? 'Starting' : 'Due date' }}</label>
          <input id="ce-date" v-model="form.dueDate" type="date" class="form-control" :required="showRepeat && repeat.frequency !== 'none'" />
        </div>
        <div class="col-sm-6">
          <label class="form-label" for="ce-time">Due time (optional)</label>
          <div class="input-group">
            <input id="ce-time" v-model="form.dueTime" type="time" class="form-control" />
            <button v-if="form.dueTime" type="button" class="btn btn-outline-secondary" aria-label="Clear time" @click="form.dueTime = ''">
              <i class="fa-solid fa-xmark" />
            </button>
          </div>
        </div>
      </div>

      <div class="mb-3">
        <label class="form-label" for="ce-coins"><i class="fa-solid fa-coins text-warning me-1" />Coin reward</label>
        <div class="d-flex flex-wrap align-items-center gap-2">
          <input id="ce-coins" v-model.number="form.coins" type="number" min="0" max="1000" step="1" class="form-control" style="width: 110px" />
          <button
            v-for="n in COIN_PRESETS"
            :key="n"
            type="button"
            class="btn btn-sm"
            :class="form.coins === n ? 'btn-warning' : 'btn-outline-secondary'"
            @click="form.coins = n"
          >
            {{ n || 'None' }}
          </button>
        </div>
        <div class="form-text">Earned when a parent checks the chore off.</div>
      </div>

      <fieldset v-if="showRepeat" class="border rounded-3 p-3 mb-3">
        <legend class="float-none w-auto px-2 fs-6 mb-0"><i class="fa-solid fa-repeat me-1" />Repeat</legend>
        <div class="btn-group flex-wrap w-100 mb-3" role="group">
          <template v-for="f in ['none', 'daily', 'weekly', 'monthly']" :key="f">
            <input :id="`rf-${f}`" v-model="repeat.frequency" type="radio" class="btn-check" :value="f" :disabled="mode === 'series' && f === 'none'" />
            <label class="btn btn-outline-primary" :for="`rf-${f}`">{{ { none: 'Never', daily: 'Daily', weekly: 'Weekly', monthly: 'Monthly' }[f] }}</label>
          </template>
        </div>

        <template v-if="repeat.frequency !== 'none'">
          <div class="d-flex align-items-center gap-2 mb-3">
            <span>Every</span>
            <input v-model.number="repeat.interval" type="number" min="1" max="365" class="form-control" style="width: 90px" />
            <span>{{ intervalUnit }}{{ repeat.interval > 1 ? 's' : '' }}</span>
          </div>

          <div v-if="repeat.frequency === 'weekly'" class="mb-3">
            <div class="d-flex flex-wrap gap-2">
              <button
                v-for="d in WEEKDAYS"
                :key="d.code"
                type="button"
                class="btn day-toggle"
                :class="repeat.weekdays.includes(d.code) ? 'btn-primary' : 'btn-outline-secondary'"
                @click="toggleDay(d.code)"
              >
                {{ d.short }}
              </button>
            </div>
          </div>

          <div v-if="repeat.frequency === 'monthly'" class="mb-3">
            <label class="form-label" for="ce-mday">On day</label>
            <select id="ce-mday" v-model.number="repeat.monthDay" class="form-select" style="max-width: 220px">
              <option v-for="d in 31" :key="d" :value="d">{{ d }}</option>
              <option :value="-1">Last day of the month</option>
            </select>
          </div>

          <div>
            <label class="form-label" for="ce-end">Ends (optional)</label>
            <input id="ce-end" v-model="repeat.endDate" type="date" class="form-control" style="max-width: 220px" :min="form.dueDate || undefined" />
          </div>
        </template>
      </fieldset>

      <div v-if="mode === 'series'" class="alert alert-info py-2 small">
        Upcoming chores that aren't done yet will be updated. Finished chores keep their history.
      </div>

      <div v-if="isNew" class="form-check mb-2">
        <input id="ce-savetpl" v-model="saveAsTemplate" class="form-check-input" type="checkbox" />
        <label class="form-check-label" for="ce-savetpl">Save as a reusable chore</label>
      </div>

      <div v-if="error" class="alert alert-danger py-2 mb-0">{{ error }}</div>
    </form>
    <template #footer>
      <button type="button" class="btn btn-outline-secondary btn-lg" @click="close">Cancel</button>
      <button type="submit" form="chore-editor" class="btn btn-primary btn-lg" :disabled="busy">
        <span v-if="busy" class="spinner-border spinner-border-sm me-1" />{{ isNew ? 'Assign chore' : 'Save' }}
      </button>
    </template>
  </AppModal>
</template>

<style scoped>
.assignee-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(140px, 1fr));
  gap: 0.5rem;
}
.assignee {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0.5rem;
  border-radius: var(--fo-sketch-radius);
  border: 2px solid var(--bs-border-color);
  background: var(--bs-tertiary-bg);
  min-height: 52px;
}
.assignee.active {
  border-color: var(--bs-primary);
  background: var(--bs-primary-bg-subtle);
}
.day-toggle {
  min-width: 56px;
  min-height: 44px;
}
</style>
