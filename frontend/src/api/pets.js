import { get, post } from './client'

export const petsApi = {
  /** { pets: [...], prices: { cat: 100, ... }, foodPrice, waterPrice } */
  list: () => get('/pets'),
  adopt: (species, skin, name) => post('/pets', { species, skin, name }),
  feed: (id) => post(`/pets/${id}/feed`),
  water: (id) => post(`/pets/${id}/water`),
  /** Cleans up today's poop number `index`; earns coins. */
  scoop: (id, index) => post(`/pets/${id}/poops/${index}/scoop`),
}
