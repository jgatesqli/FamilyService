import { createApp } from 'vue'
import { createPinia } from 'pinia'

// Bootswatch "Sketchy" theme (replaces Bootstrap's default CSS). Its fonts are bundled so the
// hand-drawn look also works offline (the theme's own Google Fonts import is only a fallback).
import '@fontsource/neucha'
import '@fontsource/cabin-sketch/400.css'
import '@fontsource/cabin-sketch/700.css'
import 'bootswatch/dist/sketchy/bootstrap.min.css'
import '@fortawesome/fontawesome-free/css/all.min.css'
import './assets/main.css'

import App from './App.vue'
import router from './router'

// Apply the saved color mode before mount to avoid a flash. "auto" follows the OS setting.
// Bootstrap 5.3 color modes are driven by data-bs-theme on the root element.
function applyTheme() {
  let saved = 'auto'
  try {
    saved = localStorage.getItem('theme') || 'auto'
  } catch {
    /* ignore storage errors */
  }
  const dark = saved === 'dark' || (saved === 'auto' && window.matchMedia('(prefers-color-scheme: dark)').matches)
  document.documentElement.setAttribute('data-bs-theme', dark ? 'dark' : 'light')
}
applyTheme()

// Mount after the first navigation resolves: until then the route has no meta, so the full layout
// (top bar, weather, ...) would render and fire requests that pop up a login prompt over /login.
const app = createApp(App).use(createPinia()).use(router)
router.isReady().then(() => app.mount('#app'))
