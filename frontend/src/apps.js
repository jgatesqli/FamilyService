// The hub is a set of apps that share one login, the family members and the top bar. Each app has its own side
// menu and home page; routes say which app they belong to with meta.app (default 'family'). The top bar shows
// them as tabs next to the menu button. To add an app: add it here, give its routes meta.app, and add its menu
// to AppNav.vue. An app with soon: true is shown greyed out until it's built.
export const APPS = [
  { id: 'family', name: 'Planner', icon: 'fa-calendar-check', home: 'home' },
  { id: 'watch', name: 'TV', icon: 'fa-tv', home: 'watch' },
  { id: 'music', name: 'Music', icon: 'fa-music', home: null, soon: true },
]

export function appOf(route) {
  const id = route.meta?.app || 'family'
  return APPS.find((a) => a.id === id) || APPS[0]
}
