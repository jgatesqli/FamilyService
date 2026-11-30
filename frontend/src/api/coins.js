import { get, post } from './client'

export const coinsApi = {
  /** [{ userId, balance }] for every active member. */
  balances: () => get('/coins'),
  /** { userId, balance, transactions: [...] }: your own, or anyone's for parents. */
  history: (userId) => get(`/coins/${userId}`),
  /** Admins only. amount > 0 adds coins, amount < 0 removes them. */
  adjust: (userId, amount, reason) => post(`/coins/${userId}/adjust`, { amount, reason }),
}
