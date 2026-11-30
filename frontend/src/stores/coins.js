import { defineStore } from 'pinia'
import { coinsApi } from '@/api/coins'

// Everyone's coin balance, shared by the views that show it. Views call load() on mount and when the
// "coins" realtime topic fires.
export const useCoins = defineStore('coins', {
  state: () => ({ balances: {}, loaded: false }),
  actions: {
    async load() {
      try {
        const list = await coinsApi.balances()
        this.balances = Object.fromEntries(list.map((b) => [b.userId, b.balance]))
        this.loaded = true
      } catch {
        /* balances are decoration; keep what we had */
      }
    },
    balanceOf(userId) {
      return this.balances[userId] ?? 0
    },
  },
})
