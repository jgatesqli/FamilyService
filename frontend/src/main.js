import { createApp } from 'vue'
import { createPinia } from 'pinia'

import 'bootstrap/dist/css/bootstrap.min.css'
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

createApp(App).use(createPinia()).use(router).mount('#app')
