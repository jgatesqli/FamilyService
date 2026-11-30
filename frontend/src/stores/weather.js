import { defineStore } from 'pinia'
import { weatherApi } from '@/api/weather'
import { useRealtime } from '@/composables/useRealtime'
import { useSession } from '@/stores/session'

const POLL_MS = 10 * 60 * 1000

/**
 * The household forecast, shared by the top bar, calendar, dashboard and screensaver.
 * Loaded once and refreshed when the server announces new weather (and every 10 minutes as a fallback).
 */
export const useWeatherStore = defineStore('weather', {
  state: () => ({
    data: null,
    error: null,
    _promise: null,
    _timer: null,
  }),

  getters: {
    status: (s) => s.data?.status || (s.error ? 'unavailable' : 'loading'),
    /** Usable forecast (fresh or stale). */
    hasForecast: (s) => s.data?.status === 'ok' || s.data?.status === 'stale',
    isStale: (s) => s.data?.status === 'stale',
    current: (s) => s.data?.current || null,
    unit: (s) => s.data?.unit || 'F',
    /** Daily forecast for a "YYYY-MM-DD" date, or null. */
    day: (s) => (date) => s.data?.daily?.find((d) => d.date === date) || null,
    /** Hourly entries for a "YYYY-MM-DD" date. */
    hoursFor: (s) => (date) => (s.data?.hourly || []).filter((h) => h.time.startsWith(date)),
  },

  actions: {
    load() {
      if (this._promise) return this._promise
      // The poll keeps running after logout; don't let it pop up a login prompt over the login page.
      if (!useSession().canRead) return Promise.resolve()
      this._promise = weatherApi
        .get()
        .then((data) => {
          this.data = data
          this.error = null
        })
        .catch((e) => {
          this.error = e.message
        })
        .finally(() => {
          this._promise = null
        })
      if (!this._timer) this._timer = setInterval(() => this.load(), POLL_MS)
      return this._promise
    },
  },
})

/** Use inside components: returns the store, loading it on first use and reloading on 'weather'/'household' changes. */
export function useWeather() {
  const store = useWeatherStore()
  if (!store.data && !store._promise) store.load()
  useRealtime(['weather', 'household'], () => store.load())
  return store
}
