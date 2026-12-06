import { del, get, post, put } from './client'

export const watchApi = {
  status: () => get('/watch/status'),
  home: () => get('/watch/home'),
  library: (kind, params) => get(`/watch/library/${kind}`, params),
  item: (id) => get(`/watch/items/${id}`),
  episodes: (seriesId, seasonId) => get(`/watch/shows/${seriesId}/episodes`, { seasonId }),
  live: () => get('/watch/live'),
  play: (id, resume) => post(`/watch/items/${id}/play`, { resume: !!resume }),
  progress: (report) => post('/watch/playing/progress', report),
  stopped: (report) => post('/watch/playing/stopped', report),
  /** For when the page is closing: a keepalive request outlives the page. */
  stoppedOnUnload: (report) =>
    fetch('/api/watch/playing/stopped', {
      method: 'POST',
      keepalive: true,
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(report),
    }).catch(() => {}),

  ratings: () => get('/watch/ratings'),
  profiles: () => get('/watch/profiles'),
  updateProfile: (userId, body) => put(userId ? `/watch/profiles/${userId}` : '/watch/profiles/family', body),
  updatePlaylists: (playlists) => put('/watch/playlists', { playlists }),
  refreshGuide: () => post('/watch/guide/refresh'),
  rescan: () => post('/watch/library/rescan'),
  checkVpn: () => post('/watch/vpn/check'),

  freeMovies: (search, page) => get('/watch/free', { search: search || undefined, page }),
  freeMovie: (identifier) => get(`/watch/free/${encodeURIComponent(identifier)}`),
  download: (identifier) => post(`/watch/free/${encodeURIComponent(identifier)}/download`),
  /** kind: 'Movie' | 'Music' (both when left out). */
  downloads: (kind) => get('/watch/downloads', { kind }),
  cancelDownload: (id) => del(`/watch/downloads/${id}`),
}

export const TICKS_PER_SECOND = 10_000_000
