import { defineStore } from 'pinia'
import { TICKS_PER_SECOND, watchApi } from '@/api/watch'
import { musicApi } from '@/api/music'

/**
 * The Music app's player, shared by every page so music keeps playing while you move around the hub. One <audio>
 * element (in AudioPlayer.vue) plays a queue of items:
 *   { key, kind: 'library' | 'archive' | 'radio', id, title, artist, album, imageUrl, duration, streamUrl }
 * Library tracks start through the media server (which keeps "recently played" and conversions); archive tracks
 * and radio stations stream through the app from streamUrl. Radio is a queue of one with no end.
 */
let audio = null
let progressTimer = null
let session = null // the media server's play info for the current library track
let original = null // queue order before shuffling

export const usePlayer = defineStore('player', {
  state: () => ({
    queue: [],
    index: -1,
    playing: false,
    loading: false,
    error: '',
    position: 0,
    duration: 0,
    shuffle: false,
    repeat: 'off', // off | all | one
  }),

  getters: {
    current: (s) => s.queue[s.index] || null,
    active: (s) => s.index >= 0 && !!s.queue[s.index],
    isRadio: (s) => s.queue[s.index]?.kind === 'radio',
    hasNext: (s) => s.index < s.queue.length - 1 || s.repeat === 'all',
    hasPrevious: (s) => s.index > 0,
  },

  actions: {
    /** Called once by AudioPlayer.vue with its <audio> element. */
    attach(element) {
      audio = element
      audio.addEventListener('playing', () => {
        this.playing = true
        this.loading = false
        this.error = ''
      })
      audio.addEventListener('pause', () => (this.playing = false))
      audio.addEventListener('waiting', () => (this.loading = true))
      audio.addEventListener('timeupdate', () => (this.position = audio.currentTime || 0))
      audio.addEventListener('durationchange', () => {
        if (Number.isFinite(audio.duration)) this.duration = audio.duration
      })
      audio.addEventListener('ended', () => this.onEnded())
      audio.addEventListener('error', () => {
        if (!this.current) return
        this.loading = false
        this.playing = false
        this.error = this.isRadio ? "This station isn't playing right now." : "This track can't be played."
        // Skip a broken track rather than stopping the whole album.
        if (!this.isRadio && this.index < this.queue.length - 1) setTimeout(() => this.next(), 1500)
      })
      setupMediaSession(this)
    },

    /** Replaces the queue and starts playing at `start`. */
    async playList(items, start = 0) {
      await this.stopCurrent()
      this.queue = items.map((item, i) => ({ key: `${item.kind}:${item.id}:${i}:${Date.now()}`, ...item }))
      this.shuffle = false
      original = null
      await this.load(start)
    },

    /** Shuffles a list and plays it. */
    async playShuffled(items) {
      await this.playList(shuffled(items), 0)
      this.shuffle = true
    },

    async playStation(station) {
      await this.playList([
        {
          kind: 'radio',
          id: station.uuid,
          title: station.name,
          artist: [station.tags?.slice(0, 3).join(', '), station.countryCode].filter(Boolean).join(' · '),
          imageUrl: station.iconUrl,
          streamUrl: musicApi.stationStreamUrl(station.uuid),
        },
      ])
    },

    /** Adds items after the current one ("play next") or at the end. */
    enqueue(items, next = false) {
      if (!this.active || this.isRadio) return this.playList(items)
      const tagged = items.map((item, i) => ({ key: `${item.kind}:${item.id}:q${i}:${Date.now()}`, ...item }))
      this.queue.splice(next ? this.index + 1 : this.queue.length, 0, ...tagged)
      if (original) original.push(...tagged)
    },

    async jump(i) {
      if (i === this.index) return this.toggle()
      await this.stopCurrent()
      await this.load(i)
    },

    remove(i) {
      if (i === this.index) return
      const [item] = this.queue.splice(i, 1)
      if (original) original = original.filter((x) => x.key !== item.key)
      if (i < this.index) this.index--
    },

    toggle() {
      if (!audio || !this.current) return
      if (audio.paused) {
        // A paused radio stream is stale; reconnect so it's live again.
        if (this.isRadio) audio.src = `${this.current.streamUrl}?t=${Date.now()}`
        audio.play().catch(() => {})
      } else {
        audio.pause()
      }
    },

    pause() {
      if (audio && !audio.paused) audio.pause()
    },

    async next() {
      if (this.index < this.queue.length - 1) {
        await this.stopCurrent()
        await this.load(this.index + 1)
      } else if (this.repeat === 'all' && this.queue.length) {
        await this.stopCurrent()
        await this.load(0)
      }
    },

    async previous() {
      // Like most players: back to the start of the track first, then the previous track.
      if (audio && audio.currentTime > 4) return this.seek(0)
      if (this.index > 0) {
        await this.stopCurrent()
        await this.load(this.index - 1)
      }
    },

    seek(seconds) {
      if (audio && !this.isRadio) audio.currentTime = Math.max(0, Math.min(seconds, this.duration || seconds))
    },

    toggleShuffle() {
      if (!this.active || this.isRadio) return
      const current = this.current
      if (!this.shuffle) {
        original = [...this.queue]
        const rest = shuffled(this.queue.filter((_, i) => i !== this.index))
        this.queue = [current, ...rest]
        this.index = 0
      } else if (original) {
        this.queue = original
        this.index = Math.max(0, original.findIndex((x) => x.key === current.key))
        original = null
      }
      this.shuffle = !this.shuffle
    },

    cycleRepeat() {
      this.repeat = { off: 'all', all: 'one', one: 'off' }[this.repeat]
    },

    /** Stops and clears everything (the player bar disappears). */
    async close() {
      await this.stopCurrent()
      if (audio) {
        audio.pause()
        audio.removeAttribute('src')
        audio.load()
      }
      this.queue = []
      this.index = -1
      this.playing = false
      this.error = ''
      original = null
      if ('mediaSession' in navigator) navigator.mediaSession.metadata = null
    },

    async onEnded() {
      if (this.repeat === 'one') {
        audio.currentTime = 0
        return audio.play().catch(() => {})
      }
      if (this.hasNext) await this.next()
      else {
        await this.stopCurrent()
        this.playing = false
      }
    },

    /** Starts queue[i]. */
    async load(i) {
      const item = this.queue[i]
      if (!item || !audio) return
      this.index = i
      this.position = 0
      this.duration = item.duration || 0
      this.error = ''
      this.loading = true
      try {
        if (item.kind === 'library') {
          session = await watchApi.play(item.id, false)
          // The user may have skipped on while this was loading.
          if (this.current?.key !== item.key) return
          audio.src = session.url
          progressTimer = setInterval(() => this.report('progress'), 10000)
        } else {
          session = null
          audio.src = item.streamUrl
        }
        updateMediaSession(item)
        await audio.play()
      } catch (e) {
        if (this.current?.key !== item.key) return
        this.loading = false
        // Autoplay can be refused until the page has been touched; the play button works then.
        if (e?.name === 'NotAllowedError') return
        this.error = e?.message || "This can't be played."
      }
    },

    report(kind) {
      if (!session || !audio) return
      const body = {
        itemId: session.itemId,
        mediaSourceId: session.mediaSourceId,
        playSessionId: session.playSessionId,
        liveStreamId: session.liveStreamId,
        positionTicks: Math.round((audio.currentTime || 0) * TICKS_PER_SECOND),
        isPaused: audio.paused,
        playMethod: session.playMethod,
      }
      const call = kind === 'stopped' ? watchApi.stopped : watchApi.progress
      return call(body).catch(() => {})
    },

    /** Tells the media server the current library track stopped (it keeps "recently played" from this). */
    async stopCurrent() {
      clearInterval(progressTimer)
      progressTimer = null
      if (session) {
        const done = this.report('stopped')
        session = null
        await done
      }
    },

    /** For when the page is closing. */
    stopOnUnload() {
      if (!session || !audio) return
      watchApi.stoppedOnUnload({
        itemId: session.itemId,
        mediaSourceId: session.mediaSourceId,
        playSessionId: session.playSessionId,
        liveStreamId: session.liveStreamId,
        positionTicks: Math.round((audio.currentTime || 0) * TICKS_PER_SECOND),
        isPaused: true,
        playMethod: session.playMethod,
      })
    },
  },
})

function shuffled(list) {
  const a = [...list]
  for (let i = a.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1))
    ;[a[i], a[j]] = [a[j], a[i]]
  }
  return a
}

/** Lock-screen / headphone / keyboard media controls. */
function setupMediaSession(player) {
  if (!('mediaSession' in navigator)) return
  const ms = navigator.mediaSession
  const on = (action, handler) => {
    try {
      ms.setActionHandler(action, handler)
    } catch {
      // Not supported by this browser.
    }
  }
  on('play', () => player.toggle())
  on('pause', () => player.pause())
  on('nexttrack', () => player.next())
  on('previoustrack', () => player.previous())
  on('seekto', (e) => e.seekTime != null && player.seek(e.seekTime))
}

function updateMediaSession(item) {
  if (!('mediaSession' in navigator) || typeof MediaMetadata === 'undefined') return
  navigator.mediaSession.metadata = new MediaMetadata({
    title: item.title,
    artist: item.artist || '',
    album: item.album || '',
    artwork: item.imageUrl ? [{ src: new URL(item.imageUrl, window.location.origin).href, sizes: '512x512' }] : [],
  })
}
