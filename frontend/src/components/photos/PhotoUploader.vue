<script setup>
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { photosApi } from '@/api/photos'

// Upload queue with per-file progress and errors. Files are uploaded one at a time so a login/PIN prompt
// (if nobody is logged in) appears once and large batches don't overwhelm the server.
const emit = defineEmits(['uploaded'])

const MAX_BYTES = 25 * 1024 * 1024
const ACCEPT = '.jpg,.jpeg,.png,.webp,.heic,.heif,image/jpeg,image/png,image/webp,image/heic,image/heif'
const ALLOWED = /\.(jpe?g|png|webp|heic|heif)$/i

const queue = ref([]) // { id, name, size, progress, status: 'waiting'|'uploading'|'done'|'error', error }
const dragging = ref(false)
const input = ref(null)
let running = false
let nextId = 1
let dragDepth = 0

const busy = computed(() => queue.value.some((q) => q.status === 'waiting' || q.status === 'uploading'))
const hasFinished = computed(() => queue.value.some((q) => q.status === 'done' || q.status === 'error'))

function pick() {
  input.value?.click()
}

function addFiles(fileList) {
  for (const file of Array.from(fileList || [])) {
    const item = { id: nextId++, file, name: file.name, size: file.size, progress: 0, status: 'waiting', error: '' }
    if (!ALLOWED.test(file.name)) Object.assign(item, { status: 'error', error: 'Not a supported photo type.' })
    else if (file.size > MAX_BYTES) Object.assign(item, { status: 'error', error: 'Larger than 25 MB.' })
    queue.value.push(item)
  }
  run()
}

async function run() {
  if (running) return
  running = true
  try {
    let item
    while ((item = queue.value.find((q) => q.status === 'waiting'))) {
      item.status = 'uploading'
      try {
        const result = await photosApi.upload(item.file, (p) => (item.progress = p))
        if (result?.error) Object.assign(item, { status: 'error', error: result.error })
        else {
          Object.assign(item, { status: 'done', progress: 1 })
          emit('uploaded', result.photo)
        }
      } catch (e) {
        Object.assign(item, { status: 'error', error: e.cancelled ? 'Cancelled — log in to upload.' : e.message })
      }
      item.file = null
    }
  } finally {
    running = false
  }
}

function clearFinished() {
  queue.value = queue.value.filter((q) => q.status === 'waiting' || q.status === 'uploading')
}

function onChange(e) {
  addFiles(e.target.files)
  e.target.value = ''
}

// Page-wide drag & drop.
function hasFiles(e) {
  return Array.from(e.dataTransfer?.types || []).includes('Files')
}
function onDragEnter(e) {
  if (!hasFiles(e)) return
  dragDepth++
  dragging.value = true
}
function onDragLeave() {
  dragDepth = Math.max(0, dragDepth - 1)
  if (!dragDepth) dragging.value = false
}
function onDragOver(e) {
  if (hasFiles(e)) e.preventDefault()
}
function onDrop(e) {
  if (!hasFiles(e)) return
  e.preventDefault()
  dragDepth = 0
  dragging.value = false
  addFiles(e.dataTransfer.files)
}

onMounted(() => {
  window.addEventListener('dragenter', onDragEnter)
  window.addEventListener('dragleave', onDragLeave)
  window.addEventListener('dragover', onDragOver)
  window.addEventListener('drop', onDrop)
})
onUnmounted(() => {
  window.removeEventListener('dragenter', onDragEnter)
  window.removeEventListener('dragleave', onDragLeave)
  window.removeEventListener('dragover', onDragOver)
  window.removeEventListener('drop', onDrop)
})

function formatSize(bytes) {
  return bytes > 1024 * 1024 ? `${(bytes / 1024 / 1024).toFixed(1)} MB` : `${Math.round(bytes / 1024)} KB`
}

defineExpose({ pick })
</script>

<template>
  <div>
    <input ref="input" type="file" class="d-none" multiple :accept="ACCEPT" @change="onChange" />

    <div v-if="queue.length" class="fo-card mb-3">
      <div class="d-flex justify-content-between align-items-center mb-2">
        <span class="fw-semibold"><i class="fa-solid fa-cloud-arrow-up me-2" />Uploads</span>
        <button v-if="hasFinished && !busy" type="button" class="btn btn-sm btn-link" @click="clearFinished">Clear</button>
      </div>
      <ul class="list-unstyled mb-0 upload-list">
        <li v-for="q in queue" :key="q.id" class="py-1">
          <div class="d-flex align-items-center gap-2 small">
            <i
              class="fa-solid fa-fw"
              :class="{
                'fa-clock text-body-secondary': q.status === 'waiting',
                'fa-spinner fa-spin text-primary': q.status === 'uploading',
                'fa-circle-check text-success': q.status === 'done',
                'fa-circle-exclamation text-danger': q.status === 'error',
              }"
            />
            <span class="text-truncate flex-grow-1">{{ q.name }}</span>
            <span class="text-body-secondary text-nowrap">{{ formatSize(q.size) }}</span>
          </div>
          <div v-if="q.status === 'uploading'" class="progress mt-1" style="height: 6px">
            <div class="progress-bar" :style="{ width: Math.round(q.progress * 100) + '%' }" />
          </div>
          <div v-if="q.status === 'uploading' && q.progress >= 1" class="small text-body-secondary">Processing…</div>
          <div v-if="q.error" class="small text-danger">{{ q.error }}</div>
        </li>
      </ul>
    </div>

    <Teleport to="body">
      <div v-if="dragging" class="drop-overlay">
        <div class="drop-box">
          <i class="fa-solid fa-images fa-3x mb-3" />
          <div class="fs-4">Drop photos to upload</div>
        </div>
      </div>
    </Teleport>
  </div>
</template>

<style scoped>
.upload-list {
  max-height: 240px;
  overflow-y: auto;
}
.drop-overlay {
  position: fixed;
  inset: 0;
  z-index: 1070;
  background: rgba(13, 110, 253, 0.15);
  backdrop-filter: blur(2px);
  display: flex;
  align-items: center;
  justify-content: center;
  pointer-events: none;
}
.drop-box {
  border: 3px dashed var(--bs-primary);
  border-radius: 1.5rem;
  padding: 3rem 4rem;
  background: var(--bs-body-bg);
  color: var(--bs-primary);
  text-align: center;
}
</style>
