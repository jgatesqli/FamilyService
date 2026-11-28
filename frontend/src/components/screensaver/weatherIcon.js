// Font Awesome icon for a WMO weather code (as returned by Open-Meteo).
export function weatherIcon(code, isDay = true) {
  if (code == null) return 'fa-temperature-half'
  if (code === 0) return isDay ? 'fa-sun' : 'fa-moon'
  if (code <= 2) return isDay ? 'fa-cloud-sun' : 'fa-cloud-moon'
  if (code === 3) return 'fa-cloud'
  if (code === 45 || code === 48) return 'fa-smog'
  if (code >= 51 && code <= 57) return 'fa-cloud-rain'
  if (code >= 61 && code <= 67) return 'fa-cloud-showers-heavy'
  if (code >= 71 && code <= 77) return 'fa-snowflake'
  if (code >= 80 && code <= 82) return 'fa-cloud-sun-rain'
  if (code === 85 || code === 86) return 'fa-snowflake'
  if (code >= 95) return 'fa-cloud-bolt'
  return 'fa-cloud'
}
