import { defineStore } from 'pinia'
import { petsApi } from '@/api/pets'

// The family's pets and the store prices. Views call load() on mount and when the "pets" realtime
// topic fires.
export const usePets = defineStore('pets', {
  state: () => ({ pets: [], prices: {}, foodPrice: 0, specialFoodPrice: 0, waterPrice: 0, specialFoodXp: 0, waterXp: 0, playXp: 0, scoopXp: 0, playsPerDay: 0, loaded: false }),
  getters: {
    petOf: (state) => (userId) => state.pets.find((p) => p.ownerUserId === userId) || null,
    /** For PetPlayground: name tags plus how each pet is doing. */
    walkers: (state) =>
      state.pets.map((p) => ({ key: p.id, species: p.species, skin: p.skin, name: p.name, level: p.level, mood: p.mood.toLowerCase(), hungry: p.hungry, thirsty: p.thirsty })),
  },
  actions: {
    async load() {
      try {
        Object.assign(this, await petsApi.list(), { loaded: true })
      } catch {
        /* keep what we had */
      }
    },
    /** Replaces one pet after an action returns it. */
    update(pet) {
      const i = this.pets.findIndex((p) => p.id === pet.id)
      if (i >= 0) this.pets[i] = pet
      else this.pets.push(pet)
    },
  },
})
