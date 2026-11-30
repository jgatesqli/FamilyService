import { SKINS } from './skins'

// Pet store catalog: how pets look and behave. Pet, food and water prices come from the server
// (usePets().prices); the other supplies' prices are placeholders until they can be bought.

export const PETS = [
  { species: 'cat', name: 'Cat', blurb: 'Curious and cuddly. Loves fish snacks and yarn.' },
  { species: 'dog', name: 'Dog', blurb: 'Your loyal buddy. Wags for bones and a good game of fetch.' },
  { species: 'monkey', name: 'Monkey', blurb: 'Silly and full of energy. Goes bananas for bananas.' },
  { species: 'fuzzling', name: 'Fuzzling', blurb: 'A fuzzy little creature that hops everywhere. Snacks on star berries.' },
  { species: 'dragon', name: 'Baby Dragon', blurb: 'Tiny wings, big heart. Warms up to spicy peppers.' },
  { species: 'truck', name: 'Monster Truck', blurb: 'Giant wheels and a big grin. Runs on super fuel and loves a jump.' },
  { species: 'frog', name: 'Frog', blurb: 'A hoppy little buddy with a super-fast tongue. Snacks on crunchy bugs.' },
  { species: 'spider', name: 'Spider', blurb: 'Eight legs, eight times the hugs. Spins webs and loves to dance.' },
  { species: 'snake', name: 'Snake', blurb: 'Slithery and sweet. Says hsss when it is happy to see you.' },
]

// Tricks a pet learns as it levels up. id is the PetSprite trick animation; level is when it unlocks.
export const TRICKS = {
  cat: [
    { id: 'speak', name: 'Meow', level: 1 },
    { id: 'pounce', name: 'Pounce', level: 3 },
    { id: 'chase', name: 'Chase tail', level: 6 },
  ],
  dog: [
    { id: 'sit', name: 'Sit up', level: 1 },
    { id: 'speak', name: 'Speak', level: 2 },
    { id: 'rollover', name: 'Roll over', level: 5 },
  ],
  monkey: [
    { id: 'speak', name: 'Ooh-ooh', level: 1 },
    { id: 'cartwheel', name: 'Cartwheel', level: 3 },
    { id: 'backflip', name: 'Backflip', level: 6 },
  ],
  fuzzling: [
    { id: 'bounce', name: 'Super bounce', level: 1 },
    { id: 'twirl', name: 'Twirl', level: 3 },
    { id: 'sparkle', name: 'Sparkle', level: 6 },
  ],
  dragon: [
    { id: 'speak', name: 'Roar', level: 1 },
    { id: 'fly', name: 'Fly', level: 3 },
    { id: 'fire', name: 'Breathe fire', level: 6 },
  ],
  truck: [
    { id: 'speak', name: 'Honk', level: 1 },
    { id: 'wheelie', name: 'Wheelie', level: 3 },
    { id: 'jump', name: 'Big air', level: 6 },
  ],
  frog: [
    { id: 'speak', name: 'Ribbit', level: 1 },
    { id: 'tongue', name: 'Catch a fly', level: 3 },
    { id: 'bounce', name: 'Big leap', level: 6 },
  ],
  spider: [
    { id: 'speak', name: 'Say hi', level: 1 },
    { id: 'twirl', name: 'Dance', level: 3 },
    { id: 'dangle', name: 'Web swing', level: 6 },
  ],
  snake: [
    { id: 'speak', name: 'Hiss', level: 1 },
    { id: 'sit', name: 'Rear up', level: 3 },
    { id: 'twirl', name: 'Spin', level: 6 },
  ],
}

// How long one trick animation runs (matches PetSprite's 2s trick keyframes).
export const TRICK_MS = 2000

// effect: what the item does once pets have stats (happiness, hunger, thirst).
export const SUPPLIES = [
  { id: 'food', group: 'Food & water', icon: 'fa-bowl-food', name: 'Pet food', effect: 'Fills up hunger for the day.' },
  { id: 'water', group: 'Food & water', icon: 'fa-droplet', name: 'Fresh water', effect: 'Fills up thirst for the day.' },
  { group: 'Treats', icon: 'fa-fish', name: 'Fish snack', price: 10, effect: 'Extra happy for a while. Cats love it.', species: 'cat' },
  { group: 'Treats', icon: 'fa-bone', name: 'Chew bone', price: 10, effect: 'Extra happy for a while. Dogs love it.', species: 'dog' },
  { group: 'Treats', icon: 'fa-lemon', name: 'Banana bunch', price: 10, effect: 'Extra happy for a while. Monkeys love it.', species: 'monkey' },
  { group: 'Treats', icon: 'fa-star', name: 'Star berries', price: 12, effect: 'Extra happy for a while. Fuzzlings love it.', species: 'fuzzling' },
  { group: 'Treats', icon: 'fa-pepper-hot', name: 'Spicy pepper', price: 12, effect: 'Extra happy for a while. Dragons love it.', species: 'dragon' },
  { group: 'Treats', icon: 'fa-gas-pump', name: 'Super fuel', price: 15, effect: 'Extra happy for a while. Monster trucks love it.', species: 'truck' },
  { group: 'Treats', icon: 'fa-bug', name: 'Crunchy bugs', price: 10, effect: 'Extra happy for a while. Frogs love it.', species: 'frog' },
  { group: 'Treats', icon: 'fa-mosquito', name: 'Juicy flies', price: 10, effect: 'Extra happy for a while. Spiders love it.', species: 'spider' },
  { group: 'Treats', icon: 'fa-egg', name: 'Tiny eggs', price: 12, effect: 'Extra happy for a while. Snakes love it.', species: 'snake' },
  { group: 'Toys', icon: 'fa-baseball', name: 'Bouncy ball', price: 25, effect: 'Happier while playing. Wears out after 5 plays.' },
  { group: 'Toys', icon: 'fa-feather', name: 'Feather wand', price: 20, effect: 'Happier while playing. Wears out after 4 plays.' },
  { group: 'Toys', icon: 'fa-cube', name: 'Squeaky block', price: 30, effect: 'Happier while playing. Wears out after 8 plays.' },
]

export function petName(species) {
  return PETS.find((p) => p.species === species)?.name || species
}

/** Everything in the store: one entry per species and skin ("Midnight Cat", "Ruby Dragon", ...). */
export const STORE_PETS = PETS.flatMap((p) => (SKINS[p.species] || [{ id: null, name: p.name }]).map((skin) => ({ ...p, skin: skin.id, skinName: skin.name })))
