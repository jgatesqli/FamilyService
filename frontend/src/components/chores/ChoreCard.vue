<script setup>
import { computed, ref } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import CoinAmount from '@/components/common/CoinAmount.vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import { choresApi } from '@/api/chores'
import { useSession } from '@/stores/session'
import { formatDate, formatTime } from '@/utils/format'
import { isoDay } from './useChores'

// One chore with its workflow buttons. Actions call the API directly (the API client handles
// "who are you?" and PIN prompts on family displays) and emit "changed" with the updated chore.
const props = defineProps({
  chore: { type: Object, required: true },
  compact: { type: Boolean, default: false },
  showAssignee: { type: Boolean, default: true },
})
const emit = defineEmits(['changed', 'open'])

const session = useSession()
const busy = ref('')
const error = ref('')
const celebrate = ref(false)

const assignee = computed(() => session.memberById(props.chore.assigneeUserId))
const color = computed(() => session.memberColor(props.chore.assigneeUserId))

const status = computed(() => {
  const c = props.chore
  if (c.isOverdue) return { key: 'overdue', label: 'Overdue', icon: 'fa-triangle-exclamation', cls: 'text-bg-danger' }
  if (c.status === 'Completed') return { key: 'completed', label: 'Waiting for check', icon: 'fa-hourglass-half', cls: 'text-bg-warning' }
  if (c.status === 'Verified') return { key: 'verified', label: 'Done', icon: 'fa-circle-check', cls: 'text-bg-success' }
  return { key: 'assigned', label: 'To do', icon: 'fa-circle', cls: 'text-bg-secondary' }
})

const dueText = computed(() => {
  const c = props.chore
  if (!c.dueDate) return c.dueTime ? formatTime(c.dueTime) : ''
  let day
  if (c.dueDate === isoDay(0)) day = 'Today'
  else if (c.dueDate === isoDay(1)) day = 'Tomorrow'
  else if (c.dueDate === isoDay(-1)) day = 'Yesterday'
  else day = formatDate(c.dueDate)
  return c.dueTime ? `${day} · ${formatTime(c.dueTime)}` : day
})

async function run(kind, action) {
  busy.value = kind
  error.value = ''
  try {
    const updated = await action()
    if (kind === 'complete') {
      celebrate.value = true
      setTimeout(() => (celebrate.value = false), 1400)
    }
    emit('changed', updated)
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    busy.value = ''
  }
}

const complete = () => run('complete', () => choresApi.complete(props.chore.id))
const verify = () => run('verify', () => choresApi.verify(props.chore.id))

// "Not yet" asks for an optional note explaining what's left to do.
const returnOpen = ref(false)
const returnNote = ref('')
function openReturn() {
  returnNote.value = ''
  returnOpen.value = true
}
async function confirmReturn() {
  returnOpen.value = false
  await run('return', () => choresApi.returnChore(props.chore.id, returnNote.value))
}
</script>

<template>
  <div class="chore-card" :class="[`status-${status.key}`, { compact }]" :style="{ '--member': color }">
    <div class="chore-main" role="button" tabindex="0" @click="emit('open', chore)" @keydown.enter="emit('open', chore)">
      <MemberAvatar v-if="showAssignee" :member="assignee" :size="compact ? 32 : 40" />
      <div class="flex-grow-1 min-w-0">
        <div class="chore-title" :class="{ done: chore.status === 'Verified' }">{{ chore.title }}</div>
        <div class="chore-meta small text-body-secondary">
          <span v-if="showAssignee && assignee" class="me-2">{{ assignee.name }}</span>
          <span v-if="dueText" class="me-2" :class="{ 'text-danger fw-semibold': chore.isOverdue }">
            <i class="fa-regular fa-clock me-1" />{{ dueText }}
          </span>
          <span v-if="chore.recurrenceSummary" class="me-2" :title="chore.recurrenceSummary">
            <i class="fa-solid fa-repeat me-1" /><span v-if="!compact">{{ chore.recurrenceSummary }}</span>
          </span>
        </div>
        <div v-if="chore.status === 'Assigned' && chore.returnNote" class="small text-warning-emphasis mt-1">
          <i class="fa-solid fa-rotate-left me-1" />{{ chore.returnNote }}
        </div>
      </div>
      <CoinAmount v-if="chore.coins" :amount="chore.coins" plus pill class="flex-shrink-0" />
      <span class="badge rounded-pill status-pill" :class="status.cls">
        <i class="fa-solid me-1" :class="status.icon" /><span :class="{ 'd-none d-sm-inline': compact }">{{ status.label }}</span>
      </span>
    </div>

    <div v-if="chore.canComplete || chore.canVerify" class="chore-actions">
      <button v-if="chore.canComplete" type="button" class="btn btn-success btn-touch flex-grow-1" :disabled="!!busy" @click="complete">
        <span v-if="busy === 'complete'" class="spinner-border spinner-border-sm me-1" />
        <i v-else class="fa-solid fa-check me-1" />Done
      </button>
      <template v-if="chore.canVerify">
        <button type="button" class="btn btn-success btn-touch flex-grow-1" :disabled="!!busy" @click="verify">
          <span v-if="busy === 'verify'" class="spinner-border spinner-border-sm me-1" />
          <i v-else class="fa-solid fa-thumbs-up me-1" />Looks good
        </button>
        <button type="button" class="btn btn-outline-warning btn-touch flex-grow-1" :disabled="!!busy" @click="openReturn">
          <span v-if="busy === 'return'" class="spinner-border spinner-border-sm me-1" />
          <i v-else class="fa-solid fa-rotate-left me-1" />Not yet
        </button>
      </template>
    </div>
    <div v-if="error" class="small text-danger px-3 pb-2">{{ error }}</div>

    <Transition name="pop">
      <div v-if="celebrate" class="celebrate" aria-hidden="true"><i class="fa-solid fa-circle-check" /></div>
    </Transition>

    <AppModal v-model="returnOpen" title="Not done yet?" size="sm" :fullscreen-mobile="false" :z-index="1075">
      <label class="form-label" :for="`rn-${chore.id}`">What still needs doing? (optional)</label>
      <textarea :id="`rn-${chore.id}`" v-model="returnNote" class="form-control" rows="3" maxlength="500" placeholder="e.g. The pans still need washing" />
      <template #footer>
        <button type="button" class="btn btn-outline-secondary" @click="returnOpen = false">Cancel</button>
        <button type="button" class="btn btn-warning" @click="confirmReturn"><i class="fa-solid fa-rotate-left me-1" />Send back</button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.chore-card {
  position: relative;
  background: var(--bs-body-bg);
  border: 1px solid var(--bs-border-color);
  border-left: 6px solid var(--member);
  border-radius: var(--fo-sketch-radius-alt);
  overflow: hidden;
}
[data-bs-theme='dark'] .chore-card {
  background: #1b1f26;
}
.chore-card.status-overdue {
  border-color: var(--bs-danger-border-subtle);
  border-left-color: var(--member);
}
.chore-card.status-verified {
  opacity: 0.75;
}
.chore-main {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  padding: 0.75rem 0.9rem;
  cursor: pointer;
}
.compact .chore-main {
  padding: 0.5rem 0.75rem;
}
.min-w-0 {
  min-width: 0;
}
.chore-title {
  font-weight: 600;
  font-size: 1.05rem;
  overflow-wrap: anywhere;
}
.chore-title.done {
  text-decoration: line-through;
  text-decoration-color: var(--bs-success);
}
.status-pill {
  flex-shrink: 0;
  font-weight: 500;
}
.chore-actions {
  display: flex;
  gap: 0.5rem;
  padding: 0 0.75rem 0.75rem;
}
.compact .chore-actions {
  padding: 0 0.5rem 0.5rem;
}
.chore-actions .btn {
  font-weight: 600;
}
.celebrate {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  background: rgba(var(--bs-success-rgb), 0.15);
  color: var(--bs-success);
  font-size: 3rem;
  pointer-events: none;
}
.pop-enter-active {
  animation: pop 0.5s ease-out;
}
.pop-leave-active {
  transition: opacity 0.6s ease;
}
.pop-leave-to {
  opacity: 0;
}
@keyframes pop {
  0% {
    transform: scale(0.3);
    opacity: 0;
  }
  60% {
    transform: scale(1.15);
    opacity: 1;
  }
  100% {
    transform: scale(1);
  }
}
</style>
