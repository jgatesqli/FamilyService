import { get, post, put, del } from './client'

export const photoUrl = (id) => `/api/photos/${id}/file`
export const thumbUrl = (id) => `/api/photos/${id}/thumb`

export const photosApi = {
  list: (skip = 0, take = 60) => get('/photos', { skip, take }),
  screensaver: () => get('/photos/screensaver'),
  update: (id, photo) => put(`/photos/${id}`, photo),
  remove: (id) => del(`/photos/${id}`),

  /**
   * Uploads one file. `onProgress` receives 0..1. Resolves with the server's per-file result
   * ({ fileName, photo, error }).
   */
  async upload(file, onProgress) {
    const form = new FormData()
    form.append('files', file, file.name)
    const results = await post('/photos', form, {
      // The client defaults to JSON; multipart lets the browser add the boundary.
      headers: { 'Content-Type': 'multipart/form-data' },
      timeout: 0,
      onUploadProgress: (e) => onProgress?.(e.total ? e.loaded / e.total : 0),
    })
    return results[0]
  },
}
