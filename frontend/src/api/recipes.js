import client, { get, post, put, del } from './client'

export const recipesApi = {
  list: (params) => get('/recipes', params),
  categories: () => get('/recipes/categories'),
  get: (id) => get(`/recipes/${id}`),
  create: (recipe) => post('/recipes', recipe),
  update: (id, recipe) => put(`/recipes/${id}`, recipe),
  remove: (id) => del(`/recipes/${id}`),
  duplicate: (id) => post(`/recipes/${id}/duplicate`),
  setFavorite: (id, isFavorite) => put(`/recipes/${id}/favorite`, { isFavorite }),
  uploadPhoto: (id, file) => {
    const form = new FormData()
    form.append('file', file)
    return client
      .post(`/recipes/${id}/photo`, form, { headers: { 'Content-Type': 'multipart/form-data' }, timeout: 120000 })
      .then((r) => r.data)
  },
  deletePhoto: (id) => del(`/recipes/${id}/photo`),
}
