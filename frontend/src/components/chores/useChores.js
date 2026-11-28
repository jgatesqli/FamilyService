import { onMounted, onUnmounted, ref, toValue, watch } from 'vue'
import { choresApi } from '@/api/chores'
import { useRealtime } from '@/composables/useRealtime'

/**
 * Loads chores for a query and keeps them fresh (live updates + a periodic refresh so "overdue"
 * flips at the right time). `query` may be a plain object, a ref or a getter.
 *
 *   const { chores, loading, error, reload } = useChores(() => ({ from: today, to: today, includeOverdue: true }))
 */
export function useChores(query, { refreshMinutes = 5 } = {}) {
  const chores = ref([])
  const loading = ref(true)
  const error = ref('')
  let seq = 0

  async function reload() {
    const mine = ++seq
    try {
      const result = await choresApi.list(toValue(query))
      if (mine !== seq) return
      chores.value = result
      error.value = ''
    } catch (e) {
      if (mine !== seq || e.cancelled) return
      error.value = e.message
    } finally {
      if (mine === seq) loading.value = false
    }
  }

  watch(() => JSON.stringify(toValue(query)), reload)
  useRealtime('chores', reload)

  let timer
  onMounted(() => {
    reload()
    timer = setInterval(reload, refreshMinutes * 60000)
  })
  onUnmounted(() => clearInterval(timer))

  return { chores, loading, error, reload }
}

/** "YYYY-MM-DD" for today + offset days (browser local time). */
export function isoDay(offset = 0) {
  const d = new Date()
  d.setDate(d.getDate() + offset)
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
}

export const WEEKDAYS = [
  { code: 'SU', short: 'Sun' },
  { code: 'MO', short: 'Mon' },
  { code: 'TU', short: 'Tue' },
  { code: 'WE', short: 'Wed' },
  { code: 'TH', short: 'Thu' },
  { code: 'FR', short: 'Fri' },
  { code: 'SA', short: 'Sat' },
]
