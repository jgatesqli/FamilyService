import { defineStore } from 'pinia'

/**
 * Cross-cutting UI state. The screensaver must not start while a dialog is open or a form has
 * unsaved changes, so modals and forms register themselves here (see composables/useUiGuards.js).
 */
export const useUi = defineStore('ui', {
  state: () => ({
    navOpen: false,
    openModals: 0,
    dirtyForms: new Set(),
    lastActivity: Date.now(),
    screensaverActive: false,
  }),

  getters: {
    canStartScreensaver: (s) => s.openModals === 0 && s.dirtyForms.size === 0,
  },

  actions: {
    touch() {
      this.lastActivity = Date.now()
    },
  },
})
