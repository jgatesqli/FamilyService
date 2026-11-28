<script setup>
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import { photosApi, photoUrl } from '@/api/photos'
import { useSession } from '@/stores/session'
import { useDirtyGuard, useModalGuard } from '@/composables/useUiGuards'
import { formatDate, formatDateTime } from '@/utils/format'

// Full-screen photo viewer: swipe / arrow keys to move, caption + slideshow toggle + delete for the
// uploader or a parent.
const props = defineProps({
  photos: { type: Array, required: true },
  index: { type: Number, default: null }, // null = closed
})
const emit = defineEmits(['update:index', 'changed', 'deleted'])

const session = useSession()
const open = computed(() => props.index !== null && props.index >= 0 && props.index < props.photos.length)
const photo = computed(() => (open.value ? props.photos[props.index] : null))

const caption = ref('')
const include = ref(true)
const saving = ref(false)
const error = ref('')
const confirmingDelete = ref(false)
const showInfo = ref(true)

useModalGuard(open)
const dirty = computed(() => !!photo.value && (caption.value || '') !== (photo.value.caption || ''))
useDirtyGuard(dirty)

const canEdit = computed(
  () => !!session.user && !!photo.value && (session.isParent || photo.value.uploadedByUserId === session.user.id),
)

watch(
  photo,
  (p) => {
    caption.value = p?.caption || ''
    include.value = p?.includeInScreensaver ?? true
    error.value = ''
    confirmingDelete.value = false
  },
  { immediate: true },
)

function close() {
  emit('update:index', null)
}

function go(delta) {
  if (!open.value) return
  const n = props.photos.length
  emit('update:index', (props.index + delta + n) % n)
}

async function save() {
  saving.value = true
  error.value = ''
  try {
    const updated = await photosApi.update(photo.value.id, { caption: caption.value, includeInScreensaver: include.value })
    emit('changed', updated)
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    saving.value = false
  }
}

async function toggleInclude() {
  include.value = !include.value
  await save()
}

async function remove() {
  saving.value = true
  error.value = ''
  try {
    const id = photo.value.id
    await photosApi.remove(id)
    emit('deleted', id)
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    saving.value = false
    confirmingDelete.value = false
  }
}

function onKey(e) {
  if (!open.value || e.target?.tagName === 'INPUT') return
  if (e.key === 'ArrowRight') go(1)
  else if (e.key === 'ArrowLeft') go(-1)
  else if (e.key === 'Escape') close()
}

// Swipe left/right to navigate, down to close.
let touchStart = null
function onTouchStart(e) {
  const t = e.touches[0]
  touchStart = { x: t.clientX, y: t.clientY }
}
function onTouchEnd(e) {
  if (!touchStart) return
  const t = e.changedTouches[0]
  const dx = t.clientX - touchStart.x
  const dy = t.clientY - touchStart.y
  touchStart = null
  if (Math.abs(dx) > 50 && Math.abs(dx) > Math.abs(dy)) go(dx < 0 ? 1 : -1)
  else if (dy > 90 && Math.abs(dy) > Math.abs(dx)) close()
}

onMounted(() => document.addEventListener('keydown', onKey))
onUnmounted(() => document.removeEventListener('keydown', onKey))
</script>

<template>
  <Teleport to="body">
    <Transition name="fade">
      <div v-if="open" class="lightbox" role="dialog" aria-modal="true" aria-label="Photo viewer">
        <div class="lb-stage" @touchstart.passive="onTouchStart" @touchend="onTouchEnd" @click.self="close">
          <img :key="photo.id" :src="photoUrl(photo.id)" :alt="photo.caption || photo.originalFileName" class="lb-img" />
          <button v-if="photos.length > 1" type="button" class="lb-nav lb-prev" aria-label="Previous photo" @click="go(-1)">
            <i class="fa-solid fa-chevron-left" />
          </button>
          <button v-if="photos.length > 1" type="button" class="lb-nav lb-next" aria-label="Next photo" @click="go(1)">
            <i class="fa-solid fa-chevron-right" />
          </button>
        </div>

        <div class="lb-top">
          <span class="small opacity-75">{{ index + 1 }} / {{ photos.length }}</span>
          <div class="d-flex gap-2">
            <button type="button" class="btn btn-dark btn-touch" :aria-pressed="showInfo" title="Details" @click="showInfo = !showInfo">
              <i class="fa-solid fa-circle-info" />
            </button>
            <button type="button" class="btn btn-dark btn-touch" title="Close" @click="close"><i class="fa-solid fa-xmark" /></button>
          </div>
        </div>

        <div v-if="showInfo" class="lb-info" data-bs-theme="dark">
          <div class="small opacity-75 mb-2">
            <span v-if="photo.takenAt"><i class="fa-solid fa-camera me-1" />{{ formatDate(photo.takenAt, { dateStyle: 'medium' }) }} · </span>
            Added by {{ photo.uploadedByName || 'someone' }} · {{ formatDateTime(photo.uploadedAtUtc) }}
          </div>
          <template v-if="canEdit">
            <form class="d-flex gap-2" @submit.prevent="save">
              <input v-model="caption" class="form-control" maxlength="300" placeholder="Add a caption" />
              <button type="submit" class="btn btn-primary" :disabled="saving || !dirty">Save</button>
            </form>
            <div class="d-flex flex-wrap align-items-center gap-3 mt-2">
              <div class="form-check form-switch mb-0">
                <input :id="`ss-${photo.id}`" class="form-check-input" type="checkbox" :checked="include" :disabled="saving" @change="toggleInclude" />
                <label class="form-check-label" :for="`ss-${photo.id}`">Show in screensaver</label>
              </div>
              <div class="ms-auto">
                <button v-if="!confirmingDelete" type="button" class="btn btn-outline-danger btn-sm" @click="confirmingDelete = true">
                  <i class="fa-solid fa-trash me-1" />Delete
                </button>
                <template v-else>
                  <span class="me-2 small">Delete this photo?</span>
                  <button type="button" class="btn btn-danger btn-sm me-1" :disabled="saving" @click="remove">Delete</button>
                  <button type="button" class="btn btn-secondary btn-sm" @click="confirmingDelete = false">Keep</button>
                </template>
              </div>
            </div>
          </template>
          <div v-else-if="photo.caption" class="fs-5">{{ photo.caption }}</div>
          <div v-if="error" class="text-danger small mt-2">{{ error }}</div>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<style scoped>
.lightbox {
  position: fixed;
  inset: 0;
  z-index: 1060;
  background: rgba(0, 0, 0, 0.95);
  color: #fff;
  display: flex;
  flex-direction: column;
}
.lb-stage {
  position: relative;
  flex: 1;
  min-height: 0;
  display: flex;
  align-items: center;
  justify-content: center;
}
.lb-img {
  max-width: 100%;
  max-height: 100%;
  object-fit: contain;
  user-select: none;
}
.lb-top {
  position: absolute;
  top: 0;
  left: 0;
  right: 0;
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 0.75rem 1rem;
  padding-top: max(0.75rem, env(safe-area-inset-top));
  background: linear-gradient(rgba(0, 0, 0, 0.6), transparent);
}
.lb-nav {
  position: absolute;
  top: 50%;
  transform: translateY(-50%);
  width: 56px;
  height: 56px;
  border-radius: 50%;
  border: none;
  background: rgba(255, 255, 255, 0.15);
  color: #fff;
  font-size: 1.4rem;
}
.lb-nav:hover {
  background: rgba(255, 255, 255, 0.3);
}
.lb-prev {
  left: 1rem;
}
.lb-next {
  right: 1rem;
}
.lb-info {
  padding: 1rem;
  padding-bottom: max(1rem, env(safe-area-inset-bottom));
  background: rgba(20, 20, 20, 0.9);
  max-width: 900px;
  width: 100%;
  margin: 0 auto;
}
@media (max-width: 576px) {
  .lb-nav {
    display: none;
  }
}
</style>
