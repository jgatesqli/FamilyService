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

// Tricks a pet learns as it levels up (1-100). id is the PetSprite trick animation; level is when it unlocks.
// Levels 50, 75 and 100 are free for new tricks later.
export const TRICKS = {
  cat: [
    { id: 'speak', name: 'Meow', level: 1 },
    { id: 'pounce', name: 'Pounce', level: 10 },
    { id: 'chase', name: 'Chase tail', level: 25 },
  ],
  dog: [
    { id: 'sit', name: 'Sit up', level: 1 },
    { id: 'speak', name: 'Speak', level: 10 },
    { id: 'rollover', name: 'Roll over', level: 25 },
  ],
  monkey: [
    { id: 'speak', name: 'Ooh-ooh', level: 1 },
    { id: 'cartwheel', name: 'Cartwheel', level: 10 },
    { id: 'backflip', name: 'Backflip', level: 25 },
  ],
  fuzzling: [
    { id: 'bounce', name: 'Super bounce', level: 1 },
    { id: 'twirl', name: 'Twirl', level: 10 },
    { id: 'sparkle', name: 'Sparkle', level: 25 },
  ],
  dragon: [
    { id: 'speak', name: 'Roar', level: 1 },
    { id: 'fly', name: 'Fly', level: 10 },
    { id: 'fire', name: 'Breathe fire', level: 25 },
  ],
  truck: [
    { id: 'speak', name: 'Honk', level: 1 },
    { id: 'wheelie', name: 'Wheelie', level: 10 },
    { id: 'jump', name: 'Big air', level: 25 },
  ],
  frog: [
    { id: 'speak', name: 'Ribbit', level: 1 },
    { id: 'tongue', name: 'Catch a fly', level: 10 },
    { id: 'bounce', name: 'Big leap', level: 25 },
  ],
  spider: [
    { id: 'speak', name: 'Say hi', level: 1 },
    { id: 'twirl', name: 'Dance', level: 10 },
    { id: 'dangle', name: 'Web swing', level: 25 },
  ],
  snake: [
    { id: 'speak', name: 'Hiss', level: 1 },
    { id: 'sit', name: 'Rear up', level: 10 },
    { id: 'twirl', name: 'Spin', level: 25 },
  ],
}

/** The tricks a pet knows at a level (all of them when there's no level, e.g. in the store). */
export function tricksAt(species, level) {
  return (TRICKS[species] || []).filter((t) => level == null || t.level <= level)
}

/** Pets grow as they level up: 85% of full size at level 1, 120% at level 100. */
export function growthScale(level) {
  return level == null ? 1 : 0.85 + (0.35 * (Math.min(Math.max(level, 1), 100) - 1)) / 99
}

// How long one trick animation runs (matches PetSprite's 2s trick keyframes).
export const TRICK_MS = 2000

// effect: what the item does. Food and water are given on the My Pet page; treats and toys are coming soon.
export const SUPPLIES = [
  { id: 'food', group: 'Food & water', icon: 'fa-bowl-food', name: 'Pet food', effect: 'Fills up hunger for the day.' },
  { id: 'special', group: 'Food & water', icon: 'fa-drumstick-bite', name: 'Special food', effect: 'A tasty meal that also gives XP. Once a day.' },
  { id: 'water', group: 'Food & water', icon: 'fa-droplet', name: 'Fresh water', effect: 'Fills up thirst for the day and gives XP.' },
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

// Habitat backgrounds. 'auto' follows the live weather and the season.
export const BACKGROUNDS = [
  { id: 'auto', name: 'Auto (weather)', icon: 'fa-wand-magic-sparkles' },
  { id: 'sunny', name: 'Sunny', icon: 'fa-sun' },
  { id: 'rainy', name: 'Rainy', icon: 'fa-cloud-rain' },
  { id: 'snowy', name: 'Snowy', icon: 'fa-snowflake' },
  { id: 'fall', name: 'Fall', icon: 'fa-leaf' },
  { id: 'summer', name: 'Summer', icon: 'fa-umbrella-beach' },
  { id: 'winter', name: 'Winter', icon: 'fa-icicles' },
]

// Decoration blurbs for the store (names and prices come from the server).
export const DECORATION_BLURBS = {
  'small-rock': 'A smooth little stone.',
  'big-rock': 'A big boulder to climb on.',
  bush: 'A round, leafy bush.',
  flowers: 'A bunch of bright flowers.',
  mushroom: 'A spotty red mushroom.',
  log: 'A hollow log to hide in.',
  cactus: 'Prickly but friendly.',
  hydrant: 'Every monster truck needs one.',
  fence: 'A white picket fence.',
  web: 'A cozy corner for spiders.',
  snowman: 'Stays frozen all year.',
  'pine-tree': 'A tall evergreen.',
  'oak-tree': 'A shady oak tree.',
  'palm-tree': 'Tropical vibes.',
  pond: 'A little pond with lily pads.',
  'pet-house': 'A cozy house for naps.',
}

export function petName(species) {
  return PETS.find((p) => p.species === species)?.name || species
}

/** Everything in the store: one entry per species and skin ("Midnight Cat", "Ruby Dragon", ...). */
export const STORE_PETS = PETS.flatMap((p) => (SKINS[p.species] || [{ id: null, name: p.name }]).map((skin) => ({ ...p, skin: skin.id, skinName: skin.name })))
