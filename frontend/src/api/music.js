import { del, get, post, put } from './client'

export const musicApi = {
  home: () => get('/music/home'),
  albums: (params) => get('/music/albums', params),
  album: (id) => get(`/music/albums/${id}`),
  artists: (params) => get('/music/artists', params),
  artist: (id) => get(`/music/artists/${id}`),
  songs: (params) => get('/music/songs', params),
  shuffle: (params) => get('/music/shuffle', params),

  radioAllowed: () => get('/music/radio/allowed'),
  radioSearch: (params) => get('/music/radio/search', params),
  radioTags: () => get('/music/radio/tags'),
  favorites: () => get('/music/radio/favorites'),
  addFavorite: (uuid) => put(`/music/radio/favorites/${uuid}`),
  removeFavorite: (uuid) => del(`/music/radio/favorites/${uuid}`),
  stationStreamUrl: (uuid) => `/api/music/radio/${uuid}/stream`,

  archive: (collection, search, page) => get('/music/archive', { collection, search: search || undefined, page }),
  archiveItem: (identifier) => get(`/music/archive/${encodeURIComponent(identifier)}`),
  downloadAlbum: (identifier) => post(`/music/archive/${encodeURIComponent(identifier)}/download`),
}
