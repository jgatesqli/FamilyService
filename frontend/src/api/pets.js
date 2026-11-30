import { get, post, put } from './client'

export const petsApi = {
  /** { pets: [...], prices: { cat: 100, ... }, care prices and XP, habitatPrices, slotPrice, decorations: [...], backgrounds } */
  list: () => get('/pets'),
  /** habitatId is optional: without one the pet goes to the adopter's first habitat with room. */
  adopt: (species, skin, name, habitatId = null) => post('/pets', { species, skin, name, habitatId }),
  rename: (id, name) => put(`/pets/${id}`, { name }),
  move: (id, habitatId) => post(`/pets/${id}/move`, { habitatId }),
  // Care actions return { pet, xpGained }.
  /** kind: 'basic' (free) or 'special' (coins + XP, once a day). */
  feed: (id, kind = 'basic') => post(`/pets/${id}/feed`, { kind }),
  water: (id) => post(`/pets/${id}/water`),
  /** Always does a trick; earns XP only for the first few plays a day, an hour apart. */
  play: (id) => post(`/pets/${id}/play`),
  scoop: (poopId) => post(`/pets/poops/${poopId}/scoop`),
  /** Come-back treat for a pet that ran away (the owner pays its adoption price). */
  callBack: (id) => post(`/pets/${id}/call-back`),
  /** Permanent: deletes the pet after checking the caller's PIN. */
  release: (id, pin) => post(`/pets/${id}/release`, { pin }),

  // Habitats calls return the member's { ownerUserId, canManage, habitats, tray, newHabitatPrice }.
  habitats: (ownerId) => get('/pets/habitats', ownerId ? { ownerId } : undefined),
  createHabitat: (name, ownerUserId) => post('/pets/habitats', { name, ownerUserId }),
  updateHabitat: (id, changes) => put(`/pets/habitats/${id}`, changes),
  expand: (id) => post(`/pets/habitats/${id}/expand`),
  /** layout: [{ decorationId, x, lane, flipped }]; decorations left out go back to the tray. */
  saveLayout: (id, layout) => put(`/pets/habitats/${id}/layout`, layout),
  /** Return { results: [{ pet, xpGained }], cost }. */
  feedAll: (id, kind = 'basic') => post(`/pets/habitats/${id}/feed-all`, { kind }),
  waterAll: (id) => post(`/pets/habitats/${id}/water-all`),
  buyDecoration: (itemId, ownerUserId) => post('/pets/decorations', { itemId, ownerUserId }),
}
