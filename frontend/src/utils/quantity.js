// Ingredient quantities: display as kitchen fractions, scale by servings, parse typed/pasted text.

const FRACTIONS = [
  [1 / 8, '⅛'],
  [1 / 4, '¼'],
  [1 / 3, '⅓'],
  [3 / 8, '⅜'],
  [1 / 2, '½'],
  [5 / 8, '⅝'],
  [2 / 3, '⅔'],
  [3 / 4, '¾'],
  [7 / 8, '⅞'],
]

const UNICODE_FRACTIONS = { '¼': 0.25, '½': 0.5, '¾': 0.75, '⅓': 1 / 3, '⅔': 2 / 3, '⅛': 0.125, '⅜': 0.375, '⅝': 0.625, '⅞': 0.875, '⅕': 0.2, '⅙': 1 / 6 }

/** 1.5 -> "1½", 0.333 -> "⅓", 2 -> "2", 2.43 -> "2.4". Empty for null. */
export function formatQuantity(value) {
  if (value === null || value === undefined || value === '' || Number.isNaN(Number(value))) return ''
  const n = Number(value)
  if (n <= 0) return '0'
  if (n >= 20) return String(Math.round(n))
  const whole = Math.floor(n)
  const frac = n - whole
  if (frac < 0.04) return String(whole)
  if (frac > 0.96) return String(whole + 1)
  const [closest, symbol] = FRACTIONS.reduce((best, f) => (Math.abs(f[0] - frac) < Math.abs(best[0] - frac) ? f : best))
  if (Math.abs(closest - frac) <= 0.03) return whole ? `${whole}${symbol}` : symbol
  return String(Math.round(n * 100) / 100)
}

/** Quantity scaled from the recipe's servings to the wanted servings. */
export function scaleQuantity(quantity, recipeServings, servings) {
  if (quantity === null || quantity === undefined) return null
  if (!recipeServings || !servings) return quantity
  return (Number(quantity) * Number(servings)) / Number(recipeServings)
}

/** "1 1/2", "1½", "3/4", "2.5", "1-2" (takes the first) -> number, or null. */
export function parseQuantity(text) {
  if (text === null || text === undefined) return null
  let s = String(text).trim()
  if (!s) return null
  s = s.replace(/^(\d+(?:\.\d+)?)\s*[-–]\s*\d+(?:\.\d+)?/, '$1') // ranges -> first number
  let total = 0
  let matched = false
  for (const part of s.split(/\s+/)) {
    if (UNICODE_FRACTIONS[part] !== undefined) {
      total += UNICODE_FRACTIONS[part]
      matched = true
    } else if (/^\d+[¼½¾⅓⅔⅛⅜⅝⅞⅕⅙]$/.test(part)) {
      total += Number(part.slice(0, -1)) + UNICODE_FRACTIONS[part.slice(-1)]
      matched = true
    } else if (/^\d+\/\d+$/.test(part)) {
      const [a, b] = part.split('/').map(Number)
      if (b) total += a / b
      matched = true
    } else if (/^\d*\.?\d+$/.test(part)) {
      total += Number(part)
      matched = true
    } else {
      return matched ? total : null
    }
  }
  return matched ? Math.round(total * 1000) / 1000 : null
}

/** Common units offered in the editor's datalist. */
export const COMMON_UNITS = ['tsp', 'tbsp', 'cup', 'fl oz', 'pint', 'quart', 'gallon', 'ml', 'l', 'oz', 'lb', 'g', 'kg', 'pinch', 'clove', 'can', 'package', 'slice', 'stick', 'bunch', 'head', 'piece']

const UNIT_WORDS = new Set([
  'tsp', 'tsps', 'teaspoon', 'teaspoons', 't', 'tbsp', 'tbsps', 'tbs', 'tablespoon', 'tablespoons', 'T',
  'cup', 'cups', 'c', 'fl', 'oz', 'ounce', 'ounces', 'pint', 'pints', 'pt', 'quart', 'quarts', 'qt', 'gallon', 'gallons', 'gal',
  'ml', 'milliliter', 'milliliters', 'l', 'liter', 'liters', 'litre', 'litres',
  'lb', 'lbs', 'pound', 'pounds', 'g', 'gram', 'grams', 'kg', 'kilogram', 'kilograms',
  'pinch', 'pinches', 'dash', 'dashes', 'clove', 'cloves', 'can', 'cans', 'package', 'packages', 'pkg', 'slice', 'slices',
  'stick', 'sticks', 'bunch', 'bunches', 'head', 'heads', 'piece', 'pieces', 'jar', 'jars', 'bag', 'bags', 'bottle', 'bottles', 'sprig', 'sprigs',
])

/**
 * Parses an ingredient line such as "2 1/2 cups flour, sifted" into { quantity, unit, name, note }.
 * Text after a comma or in parentheses becomes the note.
 */
export function parseIngredientLine(line) {
  let s = String(line || '')
    .replace(/^[\s•*\-–·]+/, '')
    .trim()
  if (!s) return null

  let note = null
  const paren = s.match(/\(([^)]*)\)/)
  if (paren) {
    note = paren[1].trim()
    s = s.replace(paren[0], ' ').replace(/\s+/g, ' ').trim()
  }

  const tokens = s.split(/\s+/)
  const qtyTokens = []
  while (tokens.length && parseQuantity([...qtyTokens, tokens[0]].join(' ')) !== null && /^[\d¼½¾⅓⅔⅛⅜⅝⅞⅕⅙./\-–]+$/.test(tokens[0])) {
    qtyTokens.push(tokens.shift())
  }
  const quantity = qtyTokens.length ? parseQuantity(qtyTokens.join(' ')) : null

  let unit = null
  if (tokens.length > 1) {
    if (tokens[0].toLowerCase() === 'fl' && /^oz\.?$/i.test(tokens[1] || '')) {
      unit = 'fl oz'
      tokens.splice(0, 2)
    } else if (UNIT_WORDS.has(tokens[0].replace(/\.$/, '')) || UNIT_WORDS.has(tokens[0].replace(/\.$/, '').toLowerCase())) {
      unit = tokens.shift().replace(/\.$/, '')
    }
  }
  if (tokens[0]?.toLowerCase() === 'of') tokens.shift()

  let name = tokens.join(' ')
  const comma = name.indexOf(',')
  if (comma > 0) {
    const extra = name.slice(comma + 1).trim()
    name = name.slice(0, comma).trim()
    note = note ? `${extra}; ${note}` : extra || note
  }
  if (!name) return null
  return { quantity, unit, name, note: note || null }
}

/** "1½ cup milk" style text for an ingredient (optionally scaled). */
export function ingredientText(ingredient, factor = 1) {
  const qty = ingredient.quantity !== null && ingredient.quantity !== undefined ? formatQuantity(ingredient.quantity * factor) : ''
  return [qty, ingredient.unit, ingredient.name].filter(Boolean).join(' ')
}
