// WMO weather codes (as returned by Open-Meteo) -> Font Awesome icon, color and label.

const SUN = '#f59f00'
const MOON = '#748ffc'
const CLOUD = '#868e96'
const RAIN = '#1c7ed6'
const SNOW = '#4dabf7'
const STORM = '#f08c00'

function entry(day, night, color, label, nightColor) {
  return { day, night, color, nightColor: nightColor || color, label }
}

const CODES = {
  0: entry('fa-sun', 'fa-moon', SUN, 'Clear', MOON),
  1: entry('fa-cloud-sun', 'fa-cloud-moon', SUN, 'Mostly clear', MOON),
  2: entry('fa-cloud-sun', 'fa-cloud-moon', SUN, 'Partly cloudy', MOON),
  3: entry('fa-cloud', 'fa-cloud', CLOUD, 'Overcast'),
  45: entry('fa-smog', 'fa-smog', CLOUD, 'Fog'),
  48: entry('fa-smog', 'fa-smog', CLOUD, 'Fog'),
  51: entry('fa-cloud-rain', 'fa-cloud-rain', RAIN, 'Drizzle'),
  53: entry('fa-cloud-rain', 'fa-cloud-rain', RAIN, 'Drizzle'),
  55: entry('fa-cloud-rain', 'fa-cloud-rain', RAIN, 'Drizzle'),
  56: entry('fa-cloud-rain', 'fa-cloud-rain', SNOW, 'Freezing drizzle'),
  57: entry('fa-cloud-rain', 'fa-cloud-rain', SNOW, 'Freezing drizzle'),
  61: entry('fa-cloud-rain', 'fa-cloud-rain', RAIN, 'Light rain'),
  63: entry('fa-cloud-rain', 'fa-cloud-rain', RAIN, 'Rain'),
  65: entry('fa-cloud-showers-heavy', 'fa-cloud-showers-heavy', RAIN, 'Heavy rain'),
  66: entry('fa-cloud-rain', 'fa-cloud-rain', SNOW, 'Freezing rain'),
  67: entry('fa-cloud-showers-heavy', 'fa-cloud-showers-heavy', SNOW, 'Freezing rain'),
  71: entry('fa-snowflake', 'fa-snowflake', SNOW, 'Light snow'),
  73: entry('fa-snowflake', 'fa-snowflake', SNOW, 'Snow'),
  75: entry('fa-snowflake', 'fa-snowflake', SNOW, 'Heavy snow'),
  77: entry('fa-snowflake', 'fa-snowflake', SNOW, 'Snow grains'),
  80: entry('fa-cloud-sun-rain', 'fa-cloud-moon-rain', RAIN, 'Rain showers'),
  81: entry('fa-cloud-sun-rain', 'fa-cloud-moon-rain', RAIN, 'Rain showers'),
  82: entry('fa-cloud-showers-heavy', 'fa-cloud-showers-heavy', RAIN, 'Heavy showers'),
  85: entry('fa-snowflake', 'fa-snowflake', SNOW, 'Snow showers'),
  86: entry('fa-snowflake', 'fa-snowflake', SNOW, 'Snow showers'),
  95: entry('fa-cloud-bolt', 'fa-cloud-bolt', STORM, 'Thunderstorm'),
  96: entry('fa-cloud-bolt', 'fa-cloud-bolt', STORM, 'Thunderstorm with hail'),
  99: entry('fa-cloud-bolt', 'fa-cloud-bolt', STORM, 'Thunderstorm with hail'),
}

const UNKNOWN = entry('fa-cloud', 'fa-cloud', CLOUD, 'Unknown')

/** { icon: 'fa-sun', color: '#f59f00', label: 'Clear' } for a WMO code. */
export function weatherIcon(code, isDay = true) {
  const e = CODES[code] || UNKNOWN
  return { icon: isDay ? e.day : e.night, color: isDay ? e.color : e.nightColor, label: e.label }
}

/** Rounds a temperature for display: 41.4 -> "41°". */
export function formatTemp(value) {
  if (value === null || value === undefined || Number.isNaN(value)) return '–'
  return `${Math.round(value)}°`
}
