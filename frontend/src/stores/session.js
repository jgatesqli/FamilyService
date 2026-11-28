import { defineStore } from 'pinia'
import { authApi, usersApi } from '@/api/auth'

/**
 * Who is using the app right now: the logged-in family member (if any), whether this browser is a
 * family display (kiosk), plus household settings and the member list used for colors everywhere.
 */
export const useSession = defineStore('session', {
  state: () => ({
    loaded: false,
    user: null,
    isDisplayDevice: false,
    isPasswordSession: false,
    setupRequired: false,
    household: null,
    householdName: null,
    members: [],
  }),

  getters: {
    isLoggedIn: (s) => !!s.user,
    /** Can see family data (logged in, or a family display). */
    canRead: (s) => !!s.user || s.isDisplayDevice,
    isParent: (s) => !!s.user?.isParent,
    isAdmin: (s) => !!s.user?.isAdmin,
    memberById: (s) => (id) => s.members.find((m) => m.id === id),
    memberColor: (s) => (id) => s.members.find((m) => m.id === id)?.color || s.household?.familyColor || '#6c757d',
  },

  actions: {
    apply(session) {
      this.user = session.user
      this.isDisplayDevice = session.isDisplayDevice
      this.isPasswordSession = session.isPasswordSession
      this.setupRequired = session.setupRequired
      this.household = session.household
      this.householdName = session.householdName
      this.loaded = true
    },

    async load() {
      this.apply(await authApi.me())
      await this.loadMembers()
    },

    async loadMembers() {
      try {
        this.members = this.canRead ? await usersApi.members() : await authApi.members()
      } catch {
        this.members = await authApi.members()
      }
    },

    async loginPin(userId, pin) {
      this.apply(await authApi.loginPin(userId, pin))
      await this.loadMembers()
    },

    async loginPassword(username, password) {
      this.apply(await authApi.loginPassword(username, password))
      await this.loadMembers()
    },

    async logout() {
      await authApi.logout()
      await this.load()
    },
  },
})
