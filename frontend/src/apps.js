// The hub is a set of apps that share one login, the family members and the top bar. Each app has its
// own side menu and home page; routes say which app they belong to with meta.app (default 'family').
// The top bar's app switcher lists them. To add an app: add it here, give its routes meta.app, and add its
// menu to AppNav.vue.
export const APPS = [
  { id: 'family', name: 'Family', icon: 'fa-house-chimney', home: 'home', blurb: 'Calendar, chores, meals & more' },
  { id: 'watch', name: 'Watch', icon: 'fa-tv', home: 'watch', blurb: 'Live TV, movies & shows' },
]

export function appOf(route) {
  const id = route.meta?.app || 'family'
  return APPS.find((a) => a.id === id) || APPS[0]
}
