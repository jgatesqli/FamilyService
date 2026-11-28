// Helpers for iCalendar RRULE strings used by events (and reusable for chores).

export const WEEKDAYS = [
  { code: 'SU', short: 'Sun', long: 'Sunday' },
  { code: 'MO', short: 'Mon', long: 'Monday' },
  { code: 'TU', short: 'Tue', long: 'Tuesday' },
  { code: 'WE', short: 'Wed', long: 'Wednesday' },
  { code: 'TH', short: 'Thu', long: 'Thursday' },
  { code: 'FR', short: 'Fri', long: 'Friday' },
  { code: 'SA', short: 'Sat', long: 'Saturday' },
]

/** "FREQ=WEEKLY;BYDAY=MO,WE" -> { FREQ: 'WEEKLY', BYDAY: 'MO,WE' } */
export function parseRule(rule) {
  const parts = {}
  if (!rule) return parts
  for (const p of rule.replace(/^RRULE:/i, '').split(';')) {
    const [k, v] = p.split('=')
    if (k && v !== undefined) parts[k.toUpperCase()] = v
  }
  return parts
}

export function buildRule(parts) {
  return Object.entries(parts)
    .filter(([, v]) => v !== undefined && v !== null && v !== '')
    .map(([k, v]) => `${k}=${v}`)
    .join(';')
}

/** "20261231T235959" or "20261231" -> "2026-12-31" */
export function untilToDate(until) {
  if (!until) return ''
  const m = /^(\d{4})(\d{2})(\d{2})/.exec(until)
  return m ? `${m[1]}-${m[2]}-${m[3]}` : ''
}

/** "2026-12-31" -> "20261231T235959" (end of day, floating household time) */
export function dateToUntil(date) {
  return date ? `${date.replaceAll('-', '')}T235959` : ''
}

const FREQ_NOUN = { DAILY: 'day', WEEKLY: 'week', MONTHLY: 'month', YEARLY: 'year' }

/** Human-readable description, e.g. "Every week on Mon, Wed until Dec 31". */
export function describeRule(rule) {
  if (!rule) return ''
  const p = parseRule(rule)
  const interval = Number(p.INTERVAL || 1)
  const noun = FREQ_NOUN[p.FREQ]
  if (!noun) return 'Repeats'

  let text = interval === 1 ? (p.FREQ === 'DAILY' ? 'Every day' : `Every ${noun}`) : `Every ${interval} ${noun}s`
  if (p.BYDAY) {
    const days = p.BYDAY.split(',').map((d) => WEEKDAYS.find((w) => d.endsWith(w.code))?.short || d)
    text += ` on ${days.join(', ')}`
  }
  if (p.BYMONTHDAY) text += ` on day ${p.BYMONTHDAY}`
  if (p.COUNT) text += `, ${p.COUNT} times`
  if (p.UNTIL) {
    const d = untilToDate(p.UNTIL)
    if (d) text += ` until ${new Date(`${d}T00:00:00`).toLocaleDateString(undefined, { month: 'short', day: 'numeric', year: 'numeric' })}`
  }
  return text
}
