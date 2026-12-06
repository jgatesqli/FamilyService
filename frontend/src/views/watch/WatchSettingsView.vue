<script setup>
import { computed, onMounted, ref, watch as watchRef } from 'vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import { watchApi } from '@/api/watch'
import { useWatch } from '@/stores/watch'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'

// Watch settings: server status for everyone; per-member limits for parents; free channel lists for admins.
const watch = useWatch()
const session = useSession()

const ratings = ref([])
const profiles = ref([])
const profileError = ref('')
const savingId = ref(null)

const PRESETS = [
  { label: 'United States', url: 'https://iptv-org.github.io/iptv/countries/us.m3u' },
  { label: 'English, every country', url: 'https://iptv-org.github.io/iptv/languages/eng.m3u' },
  { label: 'Kids', url: 'https://iptv-org.github.io/iptv/categories/kids.m3u' },
  { label: 'News', url: 'https://iptv-org.github.io/iptv/categories/news.m3u' },
  { label: 'Movies', url: 'https://iptv-org.github.io/iptv/categories/movies.m3u' },
  { label: 'Documentary', url: 'https://iptv-org.github.io/iptv/categories/documentary.m3u' },
  { label: 'Classic', url: 'https://iptv-org.github.io/iptv/categories/classic.m3u' },
]
const playlists = ref([])
const newPlaylist = ref('')
const playlistError = ref('')
const savingPlaylists = ref(false)
const playlistsDirty = computed(() => JSON.stringify(playlists.value) !== JSON.stringify(watch.status?.channelPlaylists || []))

const actionMessage = ref('')
const vpn = ref(null)
const checkingVpn = ref(false)

onMounted(async () => {
  await watch.load()
  ratings.value = await watchApi.ratings().catch(() => [])
})
useRealtime(['watch'], () => watch.load())

watchRef(
  () => watch.status?.channelPlaylists,
  (list) => (playlists.value = [...(list || [])]),
  { immediate: true },
)
watchRef(
  () => [watch.ready, session.isParent],
  async ([ready, parent]) => {
    if (!ready || !parent) return
    try {
      profiles.value = await watchApi.profiles()
    } catch (e) {
      if (!e.cancelled) profileError.value = e.message
    }
  },
  { immediate: true },
)

const stateLabel = {
  Ready: ['text-bg-success', 'Running'],
  SettingUp: ['text-bg-info', 'Setting up'],
  NotRunning: ['text-bg-secondary', 'Not running'],
  Disabled: ['text-bg-secondary', 'Turned off'],
  NeedsReset: ['text-bg-warning', 'Needs a reset'],
  Error: ['text-bg-danger', 'Problem'],
  Unknown: ['text-bg-secondary', 'Checking'],
}

async function saveProfile(p) {
  savingId.value = p.userId ?? 'family'
  profileError.value = ''
  try {
    Object.assign(p, await watchApi.updateProfile(p.userId, { maxRatingScore: p.maxRatingScore, allowLiveTv: p.allowLiveTv }))
  } catch (e) {
    if (!e.cancelled) profileError.value = e.message
  } finally {
    savingId.value = null
  }
}

function member(p) {
  return p.userId ? session.memberById(p.userId) : null
}

function addPlaylist(url) {
  const u = (url || '').trim()
  if (u && !playlists.value.includes(u)) playlists.value.push(u)
  newPlaylist.value = ''
}

async function savePlaylists() {
  savingPlaylists.value = true
  playlistError.value = ''
  try {
    watch.status = await watchApi.updatePlaylists(playlists.value)
    actionMessage.value = 'Channel lists saved. New channels appear in a few minutes.'
  } catch (e) {
    if (!e.cancelled) playlistError.value = e.message
  } finally {
    savingPlaylists.value = false
  }
}

async function run(action, message) {
  actionMessage.value = ''
  try {
    await action()
    actionMessage.value = message
  } catch (e) {
    if (!e.cancelled) actionMessage.value = e.message
  }
}

async function checkVpn() {
  checkingVpn.value = true
  try {
    vpn.value = await watchApi.checkVpn()
  } catch (e) {
    if (!e.cancelled) vpn.value = { ok: false, error: e.message }
  } finally {
    checkingVpn.value = false
  }
}
</script>

<template>
  <div class="settings mx-auto">
    <section class="fo-card p-3 mb-3">
      <div class="fo-section-title">Watch server</div>
      <div v-if="watch.status" class="d-flex flex-wrap align-items-center gap-2">
        <span class="badge fs-6" :class="(stateLabel[watch.status.state] || stateLabel.Unknown)[0]">{{ (stateLabel[watch.status.state] || stateLabel.Unknown)[1] }}</span>
        <span v-if="watch.status.version" class="text-body-secondary">Jellyfin {{ watch.status.version }}</span>
        <span class="text-body-secondary">· TV guide {{ watch.status.guideEnabled ? 'on' : 'off' }}</span>
        <span class="text-body-secondary">· VPN {{ watch.status.vpnEnabled ? 'on' : 'off' }}</span>
      </div>
      <p v-if="watch.status?.message" class="mt-2 mb-0">{{ watch.status.message }}</p>
      <div v-if="session.isParent && watch.ready" class="d-flex flex-wrap gap-2 mt-3">
        <button type="button" class="btn btn-outline-primary" @click="run(watchApi.rescan, 'Looking for new files in the media folder…')">
          <i class="fa-solid fa-folder-open me-2" />Look for new files
        </button>
        <button type="button" class="btn btn-outline-primary" @click="run(watchApi.refreshGuide, 'Reloading channels and the TV guide. This takes a few minutes.')">
          <i class="fa-solid fa-rotate me-2" />Reload channels &amp; guide
        </button>
      </div>
      <div v-if="actionMessage" class="alert alert-info mt-3 mb-0">{{ actionMessage }}</div>
    </section>

    <section v-if="session.isParent && watch.ready" class="fo-card p-3 mb-3">
      <div class="fo-section-title">Who can watch what</div>
      <p class="text-body-secondary small">
        Everyone has their own history and limits. <strong>Family</strong> is used on the kitchen screen when nobody is logged in. Ratings use
        the US system; movies and shows above the limit are hidden. Live TV channels aren't rated, so it's on or off.
      </p>
      <div v-if="profileError" class="alert alert-danger">{{ profileError }}</div>
      <div v-for="p in profiles" :key="p.userId || 'family'" class="profile-row">
        <div class="d-flex align-items-center gap-2 profile-name">
          <MemberAvatar v-if="member(p)" :member="member(p)" :size="36" />
          <span v-else class="family-icon"><i class="fa-solid fa-house-chimney" /></span>
          <span class="fw-semibold">{{ p.name }}</span>
        </div>
        <select v-model="p.maxRatingScore" class="form-select w-auto" :aria-label="`Highest rating for ${p.name}`" @change="saveProfile(p)">
          <option v-for="r in ratings" :key="String(r.score)" :value="r.score">{{ r.score === null ? 'No limit' : `Up to ${r.label}` }}</option>
        </select>
        <div class="form-check form-switch mb-0">
          <input :id="`live-${p.userId || 'family'}`" v-model="p.allowLiveTv" class="form-check-input" type="checkbox" role="switch" @change="saveProfile(p)" />
          <label class="form-check-label" :for="`live-${p.userId || 'family'}`">Live TV</label>
        </div>
        <i v-if="savingId === (p.userId ?? 'family')" class="fa-solid fa-spinner fa-spin text-body-secondary" />
      </div>
    </section>

    <section v-if="watch.ready" class="fo-card p-3 mb-3">
      <div class="fo-section-title">Free channel lists</div>
      <p class="text-body-secondary small">
        Lists of free, public live channels from <a href="https://github.com/iptv-org/iptv/blob/master/PLAYLISTS.md" target="_blank" rel="noopener">iptv-org</a>
        (or any M3U playlist address). <template v-if="!session.isAdmin">Administrators can change these.</template>
      </p>
      <ul class="list-group mb-2">
        <li v-for="(url, i) in playlists" :key="url" class="list-group-item d-flex align-items-center gap-2">
          <span class="text-break flex-grow-1 small">{{ url }}</span>
          <button v-if="session.isAdmin" type="button" class="btn btn-sm btn-outline-danger" aria-label="Remove" @click="playlists.splice(i, 1)">
            <i class="fa-solid fa-trash" />
          </button>
        </li>
        <li v-if="!playlists.length" class="list-group-item text-body-secondary">No channel lists: Live TV will be empty.</li>
      </ul>
      <template v-if="session.isAdmin">
        <div class="d-flex flex-wrap gap-1 mb-2">
          <button
            v-for="p in PRESETS.filter((x) => !playlists.includes(x.url))"
            :key="p.url"
            type="button"
            class="btn btn-sm btn-outline-secondary"
            @click="addPlaylist(p.url)"
          >
            <i class="fa-solid fa-plus me-1" />{{ p.label }}
          </button>
        </div>
        <div class="input-group mb-2">
          <input v-model="newPlaylist" type="url" class="form-control" placeholder="https://…/playlist.m3u" @keydown.enter.prevent="addPlaylist(newPlaylist)" />
          <button type="button" class="btn btn-outline-secondary" :disabled="!newPlaylist.trim()" @click="addPlaylist(newPlaylist)">Add</button>
        </div>
        <div v-if="playlistError" class="alert alert-danger">{{ playlistError }}</div>
        <button type="button" class="btn btn-primary" :disabled="!playlistsDirty || savingPlaylists" @click="savePlaylists">Save channel lists</button>
      </template>
    </section>

    <section v-if="session.isParent" class="fo-card p-3 mb-3">
      <div class="fo-section-title">Privacy</div>
      <p class="small">
        Live channels and downloads are fetched by your server, never by family devices, so providers only see the server.
        <template v-if="watch.status?.vpnEnabled">That traffic goes through your VPN.</template>
        <template v-else>Turn on the VPN (docs/watch.md) to hide the server's address too.</template>
      </p>
      <button type="button" class="btn btn-outline-primary" :disabled="checkingVpn" @click="checkVpn">
        <i class="fa-solid fa-shield-halved me-2" />Check what providers see
      </button>
      <div v-if="vpn" class="mt-2">
        <template v-if="vpn.ok">
          Traffic comes from <strong>{{ vpn.ip }}</strong> ({{ [vpn.city, vpn.country].filter(Boolean).join(', ') }})
          <span v-if="vpn.isMullvad" class="badge text-bg-success ms-1">Mullvad VPN</span>
          <span v-else-if="watch.status?.vpnEnabled" class="badge text-bg-warning ms-1">Not a Mullvad address</span>
        </template>
        <span v-else class="text-danger">Couldn't check: {{ vpn.error }}</span>
      </div>
    </section>
  </div>
</template>

<style scoped>
.settings {
  max-width: 860px;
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
