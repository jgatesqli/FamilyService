<script setup>
import { computed, ref, watch } from 'vue'
import AppModal from '@/components/common/AppModal.vue'
import ChoreCard from './ChoreCard.vue'
import ChoreEditor from './ChoreEditor.vue'
import { choresApi } from '@/api/chores'
import { useRealtime } from '@/composables/useRealtime'
import { useSession } from '@/stores/session'
import { formatDate, formatDateTime } from '@/utils/format'

// Chore details: description, workflow buttons, history timeline, and edit/delete for parents.
const props = defineProps({
  modelValue: { type: Boolean, default: false },
  choreId: { type: String, default: null },
})
const emit = defineEmits(['update:modelValue', 'changed'])

const session = useSession()
const detail = ref(null)
const loading = ref(false)
const error = ref('')
const confirmDelete = ref(false)
const editorOpen = ref(false)
const editorMode = ref('instance')

const chore = computed(() => detail.value?.chore)
const assignedBy = computed(() => chore.value && session.memberById(chore.value.assignedByUserId))

async function load() {
  if (!props.choreId || !props.modelValue) return
  loading.value = true
  error.value = ''
  try {
    detail.value = await choresApi.get(props.choreId)
  } catch (e) {
    if (e.status === 404) close()
    else error.value = e.message
  } finally {
    loading.value = false
  }
}

watch(
  () => [props.modelValue, props.choreId],
  ([open]) => {
    confirmDelete.value = false
    if (open) load()
    else detail.value = null
  },
  { immediate: true },
)
useRealtime('chores', load)

function close() {
  emit('update:modelValue', false)
}

function edit(mode) {
  editorMode.value = mode
  editorOpen.value = true
}

async function remove(scope) {
  error.value = ''
  try {
    if (scope === 'series') await choresApi.removeSeries(chore.value.seriesId)
    else await choresApi.remove(chore.value.id)
    emit('changed')
    close()
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  }
}

function onChanged() {
  emit('changed')
  load()
}

const ACTIONS = {
  Created: { icon: 'fa-plus', label: 'Assigned', cls: 'text-primary' },
  Edited: { icon: 'fa-pen', label: 'Edited', cls: 'text-secondary' },
  Reassigned: { icon: 'fa-right-left', label: 'Reassigned', cls: 'text-primary' },
  Completed: { icon: 'fa-check', label: 'Marked done', cls: 'text-warning' },
  Verified: { icon: 'fa-thumbs-up', label: 'Verified', cls: 'text-success' },
  Returned: { icon: 'fa-rotate-left', label: 'Sent back', cls: 'text-danger' },
}
</script>

<template>
  <AppModal :model-value="modelValue" :title="chore?.title || 'Chore'" size="lg" @update:model-value="emit('update:modelValue', $event)">
    <div v-if="loading && !detail" class="text-center py-4"><span class="spinner-border" /></div>
    <template v-else-if="chore">
      <ChoreCard :chore="chore" @changed="onChanged" />

      <p v-if="chore.description" class="mt-3 mb-0" style="white-space: pre-line">{{ chore.description }}</p>
      <div class="small text-body-secondary mt-2">
        Assigned by {{ assignedBy?.name || 'someone' }}
        <template v-if="chore.dueDate"> · due {{ formatDate(chore.dueDate, { weekday: 'long', month: 'long', day: 'numeric' }) }}</template>
      </div>

      <h3 class="fo-section-title mt-4">History</h3>
      <ol class="timeline list-unstyled mb-0">
        <li v-for="a in detail.activity" :key="a.id" class="timeline-item">
          <span class="timeline-icon" :class="ACTIONS[a.action]?.cls"><i class="fa-solid" :class="ACTIONS[a.action]?.icon" /></span>
          <div>
            <div>
              <strong>{{ a.actorName || 'Someone' }}</strong> {{ (ACTIONS[a.action]?.label || a.action).toLowerCase() }}
              <span class="small text-body-secondary ms-1">{{ formatDateTime(a.timestampUtc) }}</span>
            </div>
            <div v-if="a.note" class="small text-body-secondary">{{ a.note }}</div>
          </div>
        </li>
      </ol>

      <div v-if="error" class="alert alert-danger py-2 mt-3 mb-0">{{ error }}</div>
    </template>
    <div v-else-if="error" class="alert alert-danger">{{ error }}</div>

    <template v-if="chore?.canEdit" #footer>
      <template v-if="!confirmDelete">
        <button type="button" class="btn btn-outline-danger me-auto" @click="confirmDelete = true"><i class="fa-solid fa-trash me-1" />Delete</button>
        <button v-if="chore.seriesId && chore.repeat" type="button" class="btn btn-outline-primary" @click="edit('series')">
          <i class="fa-solid fa-repeat me-1" />Edit repeating
        </button>
        <button type="button" class="btn btn-primary" @click="edit('instance')">
          <i class="fa-solid fa-pen me-1" />{{ chore.seriesId && chore.repeat ? 'Edit this one' : 'Edit' }}
        </button>
      </template>
      <template v-else>
        <span class="me-auto fw-semibold">Delete this chore?</span>
        <button type="button" class="btn btn-outline-secondary" @click="confirmDelete = false">Cancel</button>
        <button type="button" class="btn btn-danger" @click="remove('instance')">{{ chore.seriesId && chore.repeat ? 'Just this one' : 'Delete' }}</button>
        <button v-if="chore.seriesId && chore.repeat" type="button" class="btn btn-danger" @click="remove('series')">Stop repeating</button>
      </template>
    </template>
  </AppModal>

  <ChoreEditor v-model="editorOpen" :chore="chore" :mode="editorMode" :z-index="1070" @saved="onChanged" />
</template>

<style scoped>
.timeline-item {
  display: flex;
  gap: 0.75rem;
  padding: 0.4rem 0;
  position: relative;
}
.timeline-item:not(:last-child)::before {
  content: '';
  position: absolute;
  left: 15px;
  top: 2.2rem;
  bottom: -0.4rem;
  border-left: 2px solid var(--bs-border-color);
}
.timeline-icon {
  width: 32px;
  height: 32px;
  border-radius: 50%;
  background: var(--bs-tertiary-bg);
  display: inline-flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
}
</style>
