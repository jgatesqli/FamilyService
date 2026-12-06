import { createRouter, createWebHistory } from 'vue-router'
import { useSession } from '@/stores/session'

// meta.bare: render without the top bar / nav. meta.public: reachable without a session.
// meta.admin: administrators only.
const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    { path: '/', name: 'home', component: () => import('@/views/HomeView.vue'), meta: { title: null } },
    { path: '/setup', name: 'setup', component: () => import('@/views/SetupWizard.vue'), meta: { bare: true, public: true } },
    { path: '/login', name: 'login', component: () => import('@/views/LoginView.vue'), meta: { bare: true, public: true } },
    { path: '/calendar', name: 'calendar', component: () => import('@/views/CalendarView.vue'), meta: { title: 'Calendar' } },
    { path: '/chores', name: 'chores', component: () => import('@/views/ChoresView.vue'), meta: { title: 'Chores' } },
    { path: '/meals', name: 'meals', component: () => import('@/views/MealsView.vue'), meta: { title: 'Meals' } },
    { path: '/recipes', name: 'recipes', component: () => import('@/views/RecipesView.vue'), meta: { title: 'Recipes' } },
    { path: '/recipes/new', name: 'recipe-new', component: () => import('@/views/RecipeEditView.vue'), meta: { title: 'New Recipe' } },
    { path: '/recipes/:id', name: 'recipe', component: () => import('@/views/RecipeDetailView.vue'), props: true, meta: { title: 'Recipe' } },
    { path: '/recipes/:id/edit', name: 'recipe-edit', component: () => import('@/views/RecipeEditView.vue'), props: true, meta: { title: 'Edit Recipe' } },
    { path: '/shopping', name: 'shopping', component: () => import('@/views/ShoppingView.vue'), meta: { title: 'Shopping' } },
    { path: '/photos', name: 'photos', component: () => import('@/views/PhotosView.vue'), meta: { title: 'Photos' } },
    // TV app (code name "watch"; see src/apps.js)
    { path: '/watch', name: 'watch', component: () => import('@/views/watch/WatchHomeView.vue'), meta: { app: 'watch', title: null } },
    { path: '/watch/live', name: 'watch-live', component: () => import('@/views/watch/LiveTvView.vue'), meta: { app: 'watch', title: 'Live TV' } },
    { path: '/watch/movies', name: 'watch-movies', component: () => import('@/views/watch/WatchLibraryView.vue'), props: { kind: 'movies' }, meta: { app: 'watch', title: 'Movies' } },
    { path: '/watch/shows', name: 'watch-shows', component: () => import('@/views/watch/WatchLibraryView.vue'), props: { kind: 'shows' }, meta: { app: 'watch', title: 'Shows' } },
    { path: '/watch/item/:id', name: 'watch-item', component: () => import('@/views/watch/WatchItemView.vue'), props: true, meta: { app: 'watch', title: null } },
    { path: '/watch/play/:id', name: 'watch-play', component: () => import('@/views/watch/WatchPlayerView.vue'), props: true, meta: { app: 'watch', bare: true } },
    { path: '/watch/free', name: 'watch-free', component: () => import('@/views/watch/FreeMoviesView.vue'), meta: { app: 'watch', title: 'Free Classics' } },
    { path: '/watch/settings', name: 'watch-settings', component: () => import('@/views/watch/WatchSettingsView.vue'), meta: { app: 'watch', title: 'TV Settings' } },
    // Music app
    { path: '/music', name: 'music', component: () => import('@/views/music/MusicHomeView.vue'), meta: { app: 'music', title: null } },
    { path: '/music/library', name: 'music-library', component: () => import('@/views/music/MusicLibraryView.vue'), meta: { app: 'music', title: 'Library' } },
    { path: '/music/album/:id', name: 'music-album', component: () => import('@/views/music/MusicAlbumView.vue'), props: true, meta: { app: 'music', title: 'Album' } },
    { path: '/music/artist/:id', name: 'music-artist', component: () => import('@/views/music/MusicArtistView.vue'), props: true, meta: { app: 'music', title: 'Artist' } },
    { path: '/music/radio', name: 'music-radio', component: () => import('@/views/music/RadioView.vue'), meta: { app: 'music', title: 'Radio' } },
    { path: '/music/free', name: 'music-free', component: () => import('@/views/music/FreeMusicView.vue'), meta: { app: 'music', title: 'Free Music' } },
    { path: '/music/now', name: 'music-now', component: () => import('@/views/music/NowPlayingView.vue'), meta: { app: 'music', title: 'Now Playing' } },
    { path: '/music/settings', name: 'music-settings', component: () => import('@/views/music/MusicSettingsView.vue'), meta: { app: 'music', title: 'Music Settings' } },
    { path: '/store', name: 'store', component: () => import('@/views/PetStoreView.vue'), meta: { title: 'Pet Store' } },
    { path: '/pet', name: 'pet', component: () => import('@/views/MyPetsView.vue'), meta: { title: 'My Pets' } },
    { path: '/getting-started', name: 'getting-started', component: () => import('@/views/GettingStartedView.vue'), meta: { title: 'Getting Started' } },
    { path: '/settings', name: 'settings', component: () => import('@/views/SettingsView.vue'), meta: { title: 'Settings' } },
    { path: '/users', name: 'users', component: () => import('@/views/UsersView.vue'), meta: { title: 'Users', admin: true } },
    { path: '/audit', name: 'audit', component: () => import('@/views/AuditView.vue'), meta: { title: 'Audit Log', admin: true } },
    { path: '/:pathMatch(.*)*', redirect: '/' },
  ],
})

router.beforeEach(async (to) => {
  const session = useSession()
  if (!session.loaded) {
    try {
      await session.load()
    } catch {
      // Server unreachable: let the view render its own error state.
      return true
    }
  }

  if (session.setupRequired) return to.name === 'setup' ? true : { name: 'setup' }
  if (to.name === 'setup') return { name: 'home' }
  if (!to.meta.public && !session.canRead) return { name: 'login', query: to.fullPath !== '/' ? { redirect: to.fullPath } : {} }
  if (to.name === 'login' && session.canRead) return { name: 'home' }
  if (to.meta.admin && !session.isAdmin) return { name: 'home' }
  return true
})

export default router
