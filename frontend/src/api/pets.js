import { get, post } from './client'

export const petsApi = {
  /** { pets: [...], prices: { cat: 100, ... }, foodPrice, specialFoodPrice, waterPrice, specialFoodXp, waterXp, playXp, scoopXp, playsPerDay } */
  list: () => get('/pets'),
  adopt: (species, skin, name) => post('/pets', { species, skin, name }),
  // Care actions return { pet, xpGained }.
  /** kind: 'basic' (free) or 'special' (coins + XP, once a day). */
  feed: (id, kind = 'basic') => post(`/pets/${id}/feed`, { kind }),
  water: (id) => post(`/pets/${id}/water`),
  /** Always does a trick; earns XP only for the first few plays a day, an hour apart. */
  play: (id) => post(`/pets/${id}/play`),
  /** Cleans up today's poop number `index`; earns coins. */
  scoop: (id, index) => post(`/pets/${id}/poops/${index}/scoop`),
}
