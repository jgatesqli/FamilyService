// Color combos ("skins") for each species. The first skin is the default. Each skin is its own pet in the
// store; PetSprite paints the species' parts with these colors (light-colored eyes also need a `pupil`).
// Keep the ids in sync with the server's PetCatalog.Skins.

const INK = '#2b2b2b'

export const SKINS = {
  cat: [
    { id: 'tabby', name: 'Orange Tabby', colors: { main: '#f4a259', dark: '#d9822b', light: '#fde3c8', pink: '#f7a1b5' } },
    { id: 'gray', name: 'Gray Tabby', colors: { main: '#a5adb5', dark: '#6c757d', light: '#f1f3f5', pink: '#f7a1b5' } },
    { id: 'midnight', name: 'Midnight Cat', colors: { main: '#3b4148', dark: '#1d2125', light: '#868e96', pink: '#e599b4', eye: '#fcc419', pupil: '#1d2125' } },
  ],
  dog: [
    { id: 'brown', name: 'Brown Pup', colors: { main: '#c8915a', dark: '#8a5a32', light: '#f3dcc0' } },
    { id: 'dalmatian', name: 'Dalmatian', colors: { main: '#f8f9fa', dark: '#343a40', light: '#ffffff' } },
    { id: 'golden', name: 'Golden Pup', colors: { main: '#e9b44c', dark: '#b07d1e', light: '#fff3d6' } },
  ],
  monkey: [
    { id: 'brown', name: 'Monkey', colors: { main: '#8b5a3c', dark: '#6b4029', light: '#e8c39e', face: '#f1d3b0' } },
    { id: 'golden', name: 'Golden Monkey', colors: { main: '#d0913a', dark: '#a86d1c', light: '#fbe3c0', face: '#fff0d9' } },
    { id: 'snow', name: 'Snow Monkey', colors: { main: '#ced4da', dark: '#9aa1a8', light: '#f8f9fa', face: '#ffd8d8' } },
  ],
  fuzzling: [
    { id: 'lavender', name: 'Lavender Fuzzling', colors: { main: '#b197fc', dark: '#9775fa', light: '#e5dbff', accent: '#ff8fab' } },
    { id: 'mint', name: 'Mint Fuzzling', colors: { main: '#8ce99a', dark: '#51cf66', light: '#ebfbee', accent: '#ffd43b' } },
    { id: 'cotton', name: 'Cotton Candy Fuzzling', colors: { main: '#faa2c1', dark: '#f783ac', light: '#fff0f6', accent: '#74c0fc' } },
  ],
  dragon: [
    { id: 'emerald', name: 'Emerald Dragon', colors: { main: '#51cf66', dark: '#2f9e44', light: '#d3f9d8', wing: '#b2f2bb', horn: '#ffe066' } },
    { id: 'ruby', name: 'Ruby Dragon', colors: { main: '#ff6b6b', dark: '#c92a2a', light: '#ffe3e3', wing: '#ffc9c9', horn: '#ffe066' } },
    { id: 'ice', name: 'Ice Dragon', colors: { main: '#74c0fc', dark: '#1971c2', light: '#e7f5ff', wing: '#d0ebff', horn: '#f8f9fa' } },
  ],
  truck: [
    { id: 'red', name: 'Red Rumbler', colors: { main: '#e03131', dark: '#c92a2a', flame: '#fab005' } },
    { id: 'blue', name: 'Blue Crusher', colors: { main: '#1c7ed6', dark: '#1864ab', flame: '#ffd43b' } },
    { id: 'green', name: 'Green Machine', colors: { main: '#37b24d', dark: '#2b8a3e', flame: '#ff922b' } },
  ],
  frog: [
    { id: 'green', name: 'Tree Frog', colors: { main: '#69db7c', dark: '#2f9e44', light: '#ebfbee' } },
    { id: 'blue', name: 'Blue Dart Frog', colors: { main: '#339af0', dark: '#1864ab', light: '#d0ebff', spots: '#1d2125' } },
    { id: 'golden', name: 'Golden Frog', colors: { main: '#fcc419', dark: '#e67700', light: '#fff9db' } },
  ],
  spider: [
    { id: 'charcoal', name: 'Fuzzy Spider', colors: { main: '#495057', dark: '#2b3035', accent: '#868e96' } },
    { id: 'jumper', name: 'Jumping Spider', colors: { main: '#e8590c', dark: '#a63e05', accent: '#1d2125' } },
    { id: 'peacock', name: 'Peacock Spider', colors: { main: '#4dabf7', dark: '#1864ab', accent: '#ff922b' } },
  ],
  snake: [
    { id: 'green', name: 'Garden Snake', colors: { main: '#94d82d', dark: '#5c940d', light: '#f4fce3', band: '#74b816' } },
    { id: 'coral', name: 'Coral Snake', colors: { main: '#fa5252', dark: '#c92a2a', light: '#fff5f5', band: '#ffd43b' } },
    { id: 'sky', name: 'Sky Snake', colors: { main: '#4dabf7', dark: '#1971c2', light: '#e7f5ff', band: '#a5d8ff' } },
  ],
}

/** The skin with this id (or the species' default skin). */
export function skinOf(species, skinId) {
  const skins = SKINS[species] || []
  return skins.find((s) => s.id === skinId) || skins[0] || { id: '', name: species, colors: {} }
}

/** Colors to paint a pet with: the skin's colors plus defaults. */
export function colorsOf(species, skinId) {
  return { eye: INK, ...skinOf(species, skinId).colors }
}
