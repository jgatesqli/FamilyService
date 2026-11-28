import { get, post, put, del } from './client'

export const shoppingApi = {
  categories: () => get('/shopping/categories'),
  createCategory: (name) => post('/shopping/categories', { name }),
  updateCategory: (id, name, sortOrder) => put(`/shopping/categories/${id}`, { name, sortOrder }),
  reorderCategories: (ids) => put('/shopping/categories/order', { ids }),
  deleteCategory: (id) => del(`/shopping/categories/${id}`),

  items: () => get('/shopping/items'),
  add: (item) => post('/shopping/items', item),
  addMany: (items, source) => post('/shopping/items/bulk', { items, source: source || null }),
  update: (id, item) => put(`/shopping/items/${id}`, item),
  toggle: (id, purchased) => post(`/shopping/items/${id}/toggle`, { purchased }),
  remove: (id) => del(`/shopping/items/${id}`),
  clearPurchased: () => del('/shopping/items/purchased'),

  /** Preview of consolidated ingredients from meals between two dates; nothing is saved. */
  generate: (from, to) => post('/shopping/generate', { from, to }),

  suggestions: () => get('/shopping/suggestions'),
  addSuggestion: (historyId) => post(`/shopping/suggestions/${historyId}/add`),
  dismissSuggestion: (historyId) => post(`/shopping/suggestions/${historyId}/dismiss`),
  history: () => get('/shopping/history'),
  updateHistory: (id, expectedIntervalDays) => put(`/shopping/history/${id}`, { expectedIntervalDays }),

  summary: () => get('/shopping/summary'),
}
