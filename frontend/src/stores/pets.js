import { defineStore } from 'pinia'
import { petsApi } from '@/api/pets'

// The family's pets and the store's prices and rules. Views call load() on mount and when the "pets" realtime
// topic fires.
export const usePets = defineStore('pets', {
  state: () => ({
    pets: [],
    prices: {},
    foodPrice: 0,
    specialFoodPrice: 0,
    waterPrice: 0,
    specialFoodXp: 0,
    waterXp: 0,
    playXp: 0,
    scoopXp: 0,
    playsPerDay: 0,
    poopReward: 0,
    habitatPrices: [],
    slotPrice: 0,
    maxCapacity: 0,
    decorations: [],
    backgrounds: [],
    loaded: false,
  }),
  getters: {
    petsOf: (state) => (userId) => state.pets.filter((p) => p.ownerUserId === userId),
    decoration: (state) => (itemId) => state.decorations.find((d) => d.id === itemId),
    /** For PetPlayground: pets at home (not ran away), with name tags and how each is doing. */
    walkers: (state) => state.pets.filter((p) => p.status !== 'RanAway').map(toWalker),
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
    remove(id) {
      this.pets = this.pets.filter((p) => p.id !== id)
    },
  },
})

/** A pet as PetPlayground wants it. Sprites only know happy and sad; very sad shows tears on the tag. */
export function toWalker(p) {
  return {
    key: p.id,
    owner: p.ownerUserId,
    species: p.species,
    skin: p.skin,
    name: p.name,
    level: p.level,
    mood: p.mood === 'Happy' ? 'happy' : 'sad',
    verySad: p.mood === 'VerySad',
    hungry: p.hungry,
    thirsty: p.thirsty,
  }
}
