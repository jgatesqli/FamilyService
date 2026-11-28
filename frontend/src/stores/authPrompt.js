import { defineStore } from 'pinia'

/**
 * Drives the global AuthPromptModal. API calls (see api/client.js) call request(mode) when the server
 * says someone needs to log in, confirm with a PIN, or unlock admin areas; the promise resolves with
 * the result (or null if the user cancels) and the request is retried.
 *
 * Modes: 'login' (pick member + PIN), 'pin' (current user re-enters PIN), 'password' (admin password).
 */
export const useAuthPrompt = defineStore('authPrompt', {
  state: () => ({
    mode: null,
    title: '',
    _promise: null,
    _resolve: null,
  }),

  actions: {
    request(mode, title = '') {
      // Several requests can fail at once (e.g. a page loading in parallel); share one prompt.
      if (this._promise && this.mode === mode) return this._promise
      if (this._resolve) this._resolve(null)
      this.mode = mode
      this.title = title
      this._promise = new Promise((resolve) => {
        this._resolve = resolve
      })
      return this._promise
    },

    finish(result) {
      const resolve = this._resolve
      this.mode = null
      this._promise = null
      this._resolve = null
      resolve?.(result)
    },

    cancel() {
      this.finish(null)
    },
  },
})
