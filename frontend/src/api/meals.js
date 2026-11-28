import { get, post, put, del } from './client'

export const MEAL_TYPES = ['Breakfast', 'Lunch', 'Dinner', 'Snack']

export const MEAL_TYPE_ICONS = {
  Breakfast: 'fa-mug-hot',
  Lunch: 'fa-burger',
  Dinner: 'fa-utensils',
  Snack: 'fa-apple-whole',
}

export const mealsApi = {
  /** Meals between two dates (inclusive), "YYYY-MM-DD". */
  list: (from, to) => get('/meals', { from, to }),
  get: (id) => get(`/meals/${id}`),
  create: (meal) => post('/meals', meal),
  update: (id, meal) => put(`/meals/${id}`, meal),
  copy: (id, date, mealType) => post(`/meals/${id}/copy`, { date, mealType: mealType || null }),
  remove: (id) => del(`/meals/${id}`),
}
