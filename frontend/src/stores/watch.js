import { defineStore } from 'pinia'
import { watchApi } from '@/api/watch'

/** The Watch server's state (Disabled, NotRunning, SettingUp, Ready, NeedsReset, Error), shared by the Watch pages. */
export const useWatch = defineStore('watch', {
  state: () => ({
    status: null,
    loading: false,
  }),

  getters: {
    ready: (s) => s.status?.state === 'Ready',
  },

  actions: {
    async load() {
      this.loading = true
      try {
        this.status = await watchApi.status()
      } catch (e) {
        this.status = { state: 'Error', message: e.message }
      } finally {
        this.loading = false
      }
    },
  },
})
