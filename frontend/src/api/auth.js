import { get, post, put, del } from './client'

export const authApi = {
  me: () => get('/auth/me'),
  members: () => get('/auth/members'),
  loginPin: (userId, pin) => post('/auth/pin', { userId, pin }),
  loginPassword: (username, password) => post('/auth/password', { username, password }),
  logout: () => post('/auth/logout'),
  changePin: (currentPin, newPin) => put('/auth/pin', { currentPin, newPin }),
}

export const setupApi = {
  status: () => get('/setup/status'),
  complete: (request) => post('/setup', request),
  geocode: (q) => get('/setup/geocode', { q }),
}

export const usersApi = {
  members: () => get('/users/members'),
  list: () => get('/users'),
  create: (user) => post('/users', user),
  update: (id, user) => put(`/users/${id}`, user),
  resetPin: (id, pin) => post(`/users/${id}/pin`, { pin }),
  setPassword: (id, password) => post(`/users/${id}/password`, { password }),
  unlock: (id) => post(`/users/${id}/unlock`),
}

export const householdApi = {
  get: () => get('/household'),
  update: (household) => put('/household', household),
  geocode: (q) => get('/household/geocode', { q }),
}

export const displayDevicesApi = {
  list: () => get('/display-devices'),
  register: (name) => post('/display-devices', { name }),
  revoke: (id) => del(`/display-devices/${id}`),
  forget: () => post('/display-devices/forget'),
}

export const auditApi = {
  list: (params) => get('/audit', params),
}
