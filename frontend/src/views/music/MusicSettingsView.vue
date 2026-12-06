<script setup>
import { onMounted, ref, watch as watchRef } from 'vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import { watchApi } from '@/api/watch'
import { useWatch } from '@/stores/watch'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'

// Music settings: who may use internet radio (parents), and finding new files in the Music folder.
// Ratings limits are shared with TV and set in TV Settings.
const watch = useWatch()
const session = useSession()

const profiles = ref([])
const error = ref('')
const savingId = ref(null)
const message = ref('')

async function loadProfiles() {
  if (!watch.ready || !session.isParent) return
  try {
    profiles.value = await watchApi.profiles()
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  }
}
onMounted(() => watch.load())
useRealtime(['watch'], () => watch.load())
watchRef(() => [watch.ready, session.isParent], loadProfiles, { immediate: true })

async function save(p) {
  savingId.value = p.userId ?? 'family'
  error.value = ''
  try {
    Object.assign(p, await watchApi.updateProfile(p.userId, { maxRatingScore: p.maxRatingScore, allowLiveTv: p.allowLiveTv, allowRadio: p.allowRadio }))
  } catch (e) {
    if (!e.cancelled) error.value = e.message
  } finally {
    savingId.value = null
  }
}

async function rescan() {
  message.value = ''
  try {
    await watchApi.rescan()
    message.value = 'Looking for new files in the media folder…'
  } catch (e) {
    if (!e.cancelled) message.value = e.message
  }
}

const member = (p) => (p.userId ? session.memberById(p.userId) : null)
</script>

<template>
  <div class="settings mx-auto">
    <section v-if="!session.isParent" class="fo-card p-3 mb-3">
      <p class="mb-0 text-body-secondary">Music settings are for parents.</p>
    </section>

    <template v-else>
      <section class="fo-card p-3 mb-3">
        <div class="fo-section-title">Radio</div>
        <p class="text-body-secondary small">
          Stations aren't rated, so radio is on or off per person. <strong>Family</strong> is the kitchen screen when nobody is logged in.
          Ratings limits for your own music are the same as for TV (TV Settings).
        </p>
        <div v-if="!watch.ready" class="text-body-secondary small">These can be changed once the media server is running.</div>
        <div v-if="error" class="alert alert-danger">{{ error }}</div>
        <div v-for="p in profiles" :key="p.userId || 'family'" class="profile-row">
          <div class="d-flex align-items-center gap-2 profile-name">
            <MemberAvatar v-if="member(p)" :member="member(p)" :size="36" />
            <span v-else class="family-icon"><i class="fa-solid fa-house-chimney" /></span>
            <span class="fw-semibold">{{ p.name }}</span>
          </div>
          <div class="form-check form-switch mb-0">
            <input :id="`radio-${p.userId || 'family'}`" v-model="p.allowRadio" class="form-check-input" type="checkbox" role="switch" @change="save(p)" />
            <label class="form-check-label" :for="`radio-${p.userId || 'family'}`">Radio</label>
          </div>
          <i v-if="savingId === (p.userId ?? 'family')" class="fa-solid fa-spinner fa-spin text-body-secondary" />
        </div>
      </section>

      <section class="fo-card p-3 mb-3">
        <div class="fo-section-title">Your music files</div>
        <p class="small text-body-secondary">
          Copy music into the media folder's <code>Music</code> folder (one folder per artist, then one per album). The media server notices new
          files on its own; this checks right away.
        </p>
        <button type="button" class="btn btn-outline-primary" :disabled="!watch.ready" @click="rescan"><i class="fa-solid fa-folder-open me-2" />Look for new files</button>
        <div v-if="message" class="alert alert-info mt-3 mb-0">{{ message }}</div>
      </section>
    </template>
  </div>
</template>

<style scoped>
.settings {
  max-width: 760px;
}
.profile-row {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.75rem 1.25rem;
  padding: 0.6rem 0;
  border-top: 1px solid var(--bs-border-color);
}
.profile-name {
  min-width: 180px;
}
.family-icon {
  width: 36px;
  height: 36px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  border-radius: 50%;
  background: var(--bs-primary-bg-subtle);
  color: var(--bs-primary);
}
</style>
