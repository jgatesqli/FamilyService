// Date helpers. The API exchanges household wall-clock times as ISO strings without an offset
// ("2026-11-28T18:00:00") and dates as "2026-11-28".

export function pad(n) {
  return String(n).padStart(2, '0')
}

/** Date -> "YYYY-MM-DD" using local time. */
export function toDateString(date) {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}

/** Date -> "YYYY-MM-DDTHH:mm:ss" using local time (no offset). */
export function toLocalIso(date) {
  return `${toDateString(date)}T${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}`
}

/** "YYYY-MM-DD" -> Date at local midnight. */
export function parseDate(s) {
  if (!s) return null
  const [y, m, d] = s.slice(0, 10).split('-').map(Number)
  return new Date(y, m - 1, d)
}

export function addDays(date, days) {
  const d = new Date(date)
  d.setDate(d.getDate() + days)
  return d
}

export function startOfDay(date = new Date()) {
  const d = new Date(date)
  d.setHours(0, 0, 0, 0)
  return d
}

export function formatDate(value, options = { weekday: 'short', month: 'short', day: 'numeric' }) {
  if (!value) return ''
  const d = typeof value === 'string' && value.length === 10 ? parseDate(value) : new Date(value)
  return d.toLocaleDateString(undefined, options)
}

export function formatTime(value) {
  if (!value) return ''
  if (typeof value === 'string' && /^\d{2}:\d{2}/.test(value)) {
    const [h, m] = value.split(':').map(Number)
    return new Date(2000, 0, 1, h, m).toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' })
  }
  return new Date(value).toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' })
}

export function formatDateTime(value) {
  if (!value) return ''
  return new Date(value).toLocaleString(undefined, { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' })
}

/** "3 minutes ago" style, for timestamps. */
export function timeAgo(value) {
  if (!value) return ''
  const seconds = Math.round((Date.now() - new Date(value).getTime()) / 1000)
  const rtf = new Intl.RelativeTimeFormat(undefined, { numeric: 'auto' })
  if (Math.abs(seconds) < 60) return rtf.format(-seconds, 'second')
  if (Math.abs(seconds) < 3600) return rtf.format(-Math.round(seconds / 60), 'minute')
  if (Math.abs(seconds) < 86400) return rtf.format(-Math.round(seconds / 3600), 'hour')
  return rtf.format(-Math.round(seconds / 86400), 'day')
}

/** Readable text color (black/white) for a hex background. */
export function contrastText(hex) {
  if (!hex || hex.length < 7) return '#fff'
  const r = parseInt(hex.slice(1, 3), 16)
  const g = parseInt(hex.slice(3, 5), 16)
  const b = parseInt(hex.slice(5, 7), 16)
  return (r * 299 + g * 587 + b * 114) / 1000 > 150 ? '#000' : '#fff'
}

export function initials(name) {
  return (name || '?')
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((p) => p[0].toUpperCase())
    .join('')
}

/** A pleasant default palette for new family members. */
// Red, blue, yellow, orange, green, teal, purple; anything else via the picker's "Custom" option.
export const MEMBER_COLORS = ['#e03131', '#1971c2', '#fab005', '#f76707', '#2f9e44', '#0c8599', '#9c36b5']
