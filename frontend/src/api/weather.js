import { get, post } from './client'

export const weatherApi = {
  get: () => get('/weather'),
  refresh: () => post('/weather/refresh'),
}
