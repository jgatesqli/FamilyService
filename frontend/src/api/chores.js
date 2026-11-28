import { get, post, put, del } from './client'

export const choresApi = {
  /** params: { from, to, assigneeId, status, view: 'mine'|'all'|'awaiting', includeOverdue } */
  list: (params) => get('/chores', params),
  get: (id) => get(`/chores/${id}`),
  create: (chore) => post('/chores', chore),
  update: (id, chore) => put(`/chores/${id}`, chore),
  remove: (id) => del(`/chores/${id}`),
  complete: (id) => post(`/chores/${id}/complete`),
  verify: (id) => post(`/chores/${id}/verify`),
  returnChore: (id, note) => post(`/chores/${id}/return`, { note }),

  listSeries: () => get('/chores/series'),
  updateSeries: (seriesId, chore) => put(`/chores/series/${seriesId}`, chore),
  removeSeries: (seriesId) => del(`/chores/series/${seriesId}`),

  listTemplates: () => get('/chores/templates'),
  createTemplate: (template) => post('/chores/templates', template),
  updateTemplate: (id, template) => put(`/chores/templates/${id}`, template),
  removeTemplate: (id) => del(`/chores/templates/${id}`),
}
