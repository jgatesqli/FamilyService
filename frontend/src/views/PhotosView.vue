<script setup>
import { onMounted, ref } from 'vue'
import PhotoUploader from '@/components/photos/PhotoUploader.vue'
import PhotoLightbox from '@/components/photos/PhotoLightbox.vue'
import { startScreensaver } from '@/components/screensaver/useScreensaver'
import { photosApi, thumbUrl } from '@/api/photos'
import { useRealtime } from '@/composables/useRealtime'

const PAGE = 60
const photos = ref([])
const total = ref(0)
const loading = ref(true)
const loadingMore = ref(false)
const error = ref('')
const viewing = ref(null)
const uploader = ref(null)

async function load() {
  error.value = ''
  try {
    // Reload everything currently shown so realtime refreshes keep the scroll position meaningful.
    const page = await photosApi.list(0, Math.max(PAGE, photos.value.length))
    photos.value = page.items
    total.value = page.total
    if (viewing.value !== null && viewing.value >= photos.value.length) viewing.value = photos.value.length ? photos.value.length - 1 : null
  } catch (e) {
    error.value = e.message
  } finally {
    loading.value = false
  }
}

async function loadMore() {
  loadingMore.value = true
  try {
    const page = await photosApi.list(photos.value.length, PAGE)
    const known = new Set(photos.value.map((p) => p.id))
    photos.value.push(...page.items.filter((p) => !known.has(p.id)))
    total.value = page.total
  } catch (e) {
    error.value = e.message
  } finally {
    loadingMore.value = false
  }
}

function onUploaded(photo) {
  if (photo && !photos.value.some((p) => p.id === photo.id)) {
    photos.value.unshift(photo)
    total.value++
  }
}

function onChanged(updated) {
  const i = photos.value.findIndex((p) => p.id === updated.id)
  if (i >= 0) photos.value[i] = updated
}

function onDeleted(id) {
  const i = photos.value.findIndex((p) => p.id === id)
  if (i < 0) return
  photos.value.splice(i, 1)
  total.value--
  if (!photos.value.length) viewing.value = null
  else if (viewing.value >= photos.value.length) viewing.value = photos.value.length - 1
}

onMounted(load)
useRealtime('photos', load)
</script>

<template>
  <div>
    <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-3">
      <h1 class="h4 mb-0">Photos <span v-if="total" class="text-body-secondary fs-6 fw-normal">({{ total }})</span></h1>
      <div class="d-flex gap-2">
        <button type="button" class="btn btn-outline-primary btn-touch" :disabled="!photos.length" @click="startScreensaver">
          <i class="fa-solid fa-play me-1" /> Start slideshow
        </button>
        <button type="button" class="btn btn-primary btn-touch" @click="uploader?.pick()">
          <i class="fa-solid fa-upload me-1" /> Upload photos
        </button>
      </div>
    </div>

    <PhotoUploader ref="uploader" @uploaded="onUploaded" />

    <div v-if="error" class="alert alert-danger">{{ error }}</div>
    <div v-if="loading" class="text-center py-5"><span class="spinner-border" /></div>

    <div v-else-if="!photos.length" class="fo-card empty-state">
      <i class="fa-solid fa-images" />
      <p class="mb-3">No photos yet. Upload some family favorites — they'll also appear in the screensaver.</p>
      <button type="button" class="btn btn-primary" @click="uploader?.pick()"><i class="fa-solid fa-upload me-1" /> Upload photos</button>
      <div class="small mt-2">You can also drag and drop photos anywhere on this page.</div>
    </div>

    <div v-else class="photo-grid">
      <button
        v-for="(p, i) in photos"
        :key="p.id"
        type="button"
        class="photo-tile"
        :style="{ aspectRatio: p.width && p.height ? `${p.width} / ${p.height}` : '4 / 3' }"
        :title="p.caption || p.originalFileName"
        @click="viewing = i"
      >
        <img :src="thumbUrl(p.id)" :alt="p.caption || ''" loading="lazy" decoding="async" />
        <span v-if="!p.includeInScreensaver" class="tile-badge" title="Hidden from screensaver"><i class="fa-solid fa-eye-slash" /></span>
        <span v-if="p.caption" class="tile-caption">{{ p.caption }}</span>
      </button>
    </div>

    <div v-if="photos.length < total" class="text-center my-4">
      <button type="button" class="btn btn-outline-secondary" :disabled="loadingMore" @click="loadMore">
        <span v-if="loadingMore" class="spinner-border spinner-border-sm me-2" />Load more
      </button>
    </div>

    <PhotoLightbox v-model:index="viewing" :photos="photos" @changed="onChanged" @deleted="onDeleted" />
  </div>
</template>

<style scoped>
/* Masonry via CSS columns; tiles keep their aspect ratio so the layout doesn't jump while loading. */
.photo-grid {
  column-count: 2;
  column-gap: 0.6rem;
}
@media (min-width: 768px) {
  .photo-grid {
    column-count: 3;
  }
}
@media (min-width: 1200px) {
  .photo-grid {
    column-count: 5;
  }
}
.photo-tile {
  position: relative;
  display: block;
  width: 100%;
  margin: 0 0 0.6rem;
  padding: 0;
  border: none;
  border-radius: var(--fo-sketch-radius-alt);
  overflow: hidden;
  background: var(--bs-tertiary-bg);
  break-inside: avoid;
}
.photo-tile img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
  transition: transform 0.25s ease;
}
.photo-tile:hover img {
  transform: scale(1.03);
}
.tile-caption {
  position: absolute;
  left: 0;
  right: 0;
  bottom: 0;
  padding: 1.5rem 0.6rem 0.4rem;
  color: #fff;
  font-size: 0.85rem;
  text-align: left;
  background: linear-gradient(transparent, rgba(0, 0, 0, 0.7));
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}
.tile-badge {
  position: absolute;
  top: 0.4rem;
  right: 0.4rem;
  background: rgba(0, 0, 0, 0.55);
  color: #fff;
  border-radius: 999px;
  padding: 0.15rem 0.45rem;
  font-size: 0.75rem;
}
</style>
