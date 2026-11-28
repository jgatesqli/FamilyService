import { get, post, put, del } from './client'

export const calendarApi = {
  /** Occurrences between two "YYYY-MM-DD" dates (inclusive). */
  events: (from, to) => get('/calendar/events', { from, to }),
  get: (id) => get(`/calendar/events/${id}`),
  create: (event) => post('/calendar/events', event),
  /** scope: 'Series' | 'Occurrence'; occurrenceStart required for 'Occurrence'. */
  update: (id, event, scope = 'Series', occurrenceStart) =>
    put(`/calendar/events/${id}?${new URLSearchParams({ scope, ...(occurrenceStart ? { occurrenceStart } : {}) })}`, event),
  remove: (id, scope = 'Series', occurrenceStart) =>
    del(`/calendar/events/${id}?${new URLSearchParams({ scope, ...(occurrenceStart ? { occurrenceStart } : {}) })}`),
}

export const externalCalendarsApi = {
  list: () => get('/external-calendars'),
  create: (account) => post('/external-calendars', account),
  update: (id, account) => put(`/external-calendars/${id}`, account),
  remove: (id) => del(`/external-calendars/${id}`),
  discover: (id) => post(`/external-calendars/${id}/discover`),
  sync: (id) => post(`/external-calendars/${id}/sync`),
  updateCalendar: (id, calendarId, body) => put(`/external-calendars/${id}/calendars/${calendarId}`, body),
}

// Owned by the meals and chores modules; the calendar only reads them and treats failures as "nothing".
export const overlayApi = {
  meals: (from, to) => get('/meals', { from, to }).catch(() => []),
  chores: (from, to) => get('/chores', { from, to }).catch(() => []),
}
