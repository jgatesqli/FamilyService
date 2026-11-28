import { ref } from 'vue'

/**
 * Shared screensaver controls. ScreenSaver.vue (mounted once by App.vue) watches `startRequest`;
 * anything can call startScreensaver() to show the slideshow immediately (e.g. the Photos page).
 */
export const startRequest = ref(0)

export function startScreensaver() {
  startRequest.value++
}

/** "HH:mm[:ss]" -> minutes since midnight. */
export function toMinutes(time) {
  if (!time) return null
  const [h, m] = time.split(':').map(Number)
  return h * 60 + (m || 0)
}

/** True when `date` falls in the [start, end) window; handles windows that cross midnight (22:00–06:00). */
export function isWithinWindow(date, start, end) {
  const s = toMinutes(start)
  const e = toMinutes(end)
  if (s == null || e == null || s === e) return false
  const now = date.getHours() * 60 + date.getMinutes()
  return s < e ? now >= s && now < e : now >= s || now < e
}
