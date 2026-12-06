<script setup>
import { nextTick, reactive } from 'vue'
import { useSession } from '@/stores/session'

const session = useSession()

const sections = [
  { id: 'dashboard', icon: 'fa-house', title: 'Dashboard & navigation' },
  { id: 'accounts', icon: 'fa-user-lock', title: 'Family members, PINs & roles' },
  { id: 'display', icon: 'fa-tv', title: 'The family display (kitchen screen)' },
  { id: 'calendar', icon: 'fa-calendar-days', title: 'Calendar & events' },
  { id: 'sync', icon: 'fa-arrows-rotate', title: 'Apple & other calendar sync' },
  { id: 'chores', icon: 'fa-broom', title: 'Chores' },
  { id: 'meals', icon: 'fa-utensils', title: 'Meal planning' },
  { id: 'recipes', icon: 'fa-book-open', title: 'Recipes' },
  { id: 'shopping', icon: 'fa-cart-shopping', title: 'Shopping list' },
  { id: 'photos', icon: 'fa-images', title: 'Photos, screensaver & night mode' },
  { id: 'watch', icon: 'fa-tv', title: 'The TV app: live TV & movies' },
  { id: 'music', icon: 'fa-music', title: 'The Music app: your music, radio & free concerts' },
  { id: 'admin', icon: 'fa-screwdriver-wrench', title: 'For administrators' },
]

// The first section starts open; the table of contents opens a section and scrolls to it.
const open = reactive(Object.fromEntries(sections.map((s, i) => [s.id, i === 0])))

async function jump(id) {
  open[id] = true
  await nextTick()
  document.getElementById(`gs-${id}`)?.scrollIntoView({ behavior: 'smooth', block: 'start' })
}

function setAll(value) {
  for (const s of sections) open[s.id] = value
}
</script>

<template>
  <div class="guide mx-auto">
    <div class="fo-card mb-3 intro">
      <h1 class="h3"><i class="fa-solid fa-circle-question text-primary me-2" />Getting started</h1>
      <p class="mb-0">
        Welcome to <strong>{{ session.householdName || 'Family Organizer' }}</strong>! This app keeps your family's calendar, chores, meals,
        recipes, shopping list and photos in one place — on the kitchen screen and on everyone's phones. Everything stays on your own home
        server.
      </p>
    </div>

    <nav class="fo-card mb-3" aria-label="Contents">
      <div class="d-flex justify-content-between align-items-center mb-2">
        <span class="fo-section-title mb-0">Contents</span>
        <span>
          <button type="button" class="btn btn-sm btn-link" @click="setAll(true)">Expand all</button>
          <button type="button" class="btn btn-sm btn-link" @click="setAll(false)">Collapse all</button>
        </span>
      </div>
      <div class="toc">
        <button v-for="s in sections" :key="s.id" type="button" class="btn btn-light text-start toc-item" @click="jump(s.id)">
          <i class="fa-solid fa-fw me-2 text-primary" :class="s.icon" />{{ s.title }}
        </button>
      </div>
    </nav>

    <section v-for="s in sections" :id="`gs-${s.id}`" :key="s.id" class="fo-card mb-3 guide-section">
      <button type="button" class="section-toggle" :aria-expanded="open[s.id]" @click="open[s.id] = !open[s.id]">
        <span class="section-icon"><i class="fa-solid" :class="s.icon" /></span>
        <span class="flex-grow-1 h5 mb-0">{{ s.title }}</span>
        <i class="fa-solid" :class="open[s.id] ? 'fa-chevron-up' : 'fa-chevron-down'" />
      </button>

      <div v-show="open[s.id]" class="section-body">
        <template v-if="s.id === 'dashboard'">
          <p>
            The <RouterLink :to="{ name: 'home' }">Home</RouterLink> dashboard shows what matters today: events, the weather, everyone's chores
            and their status, tonight's dinner and the shopping list.
          </p>
          <ul>
            <li>Tap <i class="fa-solid fa-bars" /> (top left) to open the menu and move between sections.</li>
            <li>The top bar shows the time, the weather and who is logged in. Tap your avatar to see your chores, change your PIN or log out.</li>
            <li>
              When you log in, the dashboard highlights <em>your</em> chores and events. Changes made on any device appear everywhere within
              seconds.
            </li>
          </ul>
        </template>

        <template v-else-if="s.id === 'accounts'">
          <p>Everyone in the family has their own account with a name, a color and a <strong>4-digit PIN</strong>.</p>
          <ul>
            <li>To log in, tap your avatar and enter your PIN on the keypad. After 5 wrong tries the account is locked for 5 minutes.</li>
            <li>Change your own PIN anytime in <RouterLink :to="{ name: 'settings' }">Settings</RouterLink>.</li>
            <li>
              <strong>Parents</strong> can create and assign chores, verify finished chores, and add or change events, meals and recipes.
            </li>
            <li><strong>Kids</strong> can see everything, mark their own chores done, add to the shopping list and upload photos.</li>
            <li>
              <strong>Administrators</strong> also manage family members and settings. Admin pages ask for the administrator's
              <em>username and password</em> (not just the PIN).
            </li>
          </ul>
          <p class="mb-0">
            If you try something that needs a login, the app simply asks <em>"Who are you?"</em> — pick yourself, enter your PIN, and it carries
            on.
          </p>
        </template>

        <template v-else-if="s.id === 'display'">
          <p>
            A <strong>family display</strong> is a screen everyone shares — usually the kitchen touchscreen. It always shows the family dashboard
            without anyone logged in.
          </p>
          <ul>
            <li>
              To set one up, open <RouterLink :to="{ name: 'settings' }">Settings</RouterLink> on that screen, log in as an administrator and choose
              <em>Make family display</em>.
            </li>
            <li>
              Anyone can walk up and tap <em>Log in</em> to do something as themselves. On a family display your session ends automatically after
              {{ session.household?.displaySessionMinutes || 2 }} idle minutes, so the next person can't act as you.
            </li>
            <li>For extra safety, a parent assigning or verifying a chore on the family display is asked to re-enter their PIN.</li>
          </ul>
        </template>

        <template v-else-if="s.id === 'calendar'">
          <p>
            The <RouterLink :to="{ name: 'calendar' }">Calendar</RouterLink> has four views: <strong>Today</strong>, <strong>This week</strong>,
            <strong>Next two weeks</strong> and the <strong>Month</strong>. The weather forecast appears alongside the days it covers.
          </p>
          <ul>
            <li>Each family member has their own color. Use the member toggles to show or hide individual calendars.</li>
            <li>
              Parents can add an event by tapping an empty time or day. Events can be all-day, repeat (daily, weekly, monthly…) and be assigned to
              one or more people — or to nobody, meaning the whole family.
            </li>
            <li>When you edit a repeating event you can change just that one occurrence or the whole series.</li>
            <li>Meals show up in the calendar in their own meal color, and today's chores appear in the Today view.</li>
          </ul>
        </template>

        <template v-else-if="s.id === 'sync'">
          <p>Bring in events from calendars you already use. Imported events are shown read-only and refresh every few minutes.</p>
          <ul>
            <li>
              <strong>Apple iCloud:</strong> create an <em>app-specific password</em> at
              <a href="https://account.apple.com" target="_blank" rel="noopener">account.apple.com</a> (Sign-In and Security → App-Specific
              Passwords), then add the account in <RouterLink :to="{ name: 'settings' }">Settings → Calendar integrations</RouterLink> with your
              Apple ID email and that password. Pick which calendars to show and whose they are.
            </li>
            <li>
              <strong>Google, Outlook, school or team calendars:</strong> copy the calendar's ICS / iCal subscription link and add it as an
              <em>ICS subscription</em>.
            </li>
            <li>The integrations panel shows when each calendar last synced and any errors. Use <em>Sync now</em> to refresh immediately.</li>
            <li>Without internet, sync simply pauses and catches up later.</li>
          </ul>
        </template>

        <template v-else-if="s.id === 'chores'">
          <p>Chores move through three steps:</p>
          <div class="workflow mb-3">
            <span class="step status-assigned"><i class="fa-solid fa-clipboard-list me-1" />Assigned</span>
            <i class="fa-solid fa-arrow-right text-body-secondary" />
            <span class="step status-completed"><i class="fa-solid fa-check me-1" />Completed</span>
            <i class="fa-solid fa-arrow-right text-body-secondary" />
            <span class="step status-verified"><i class="fa-solid fa-circle-check me-1" />Verified</span>
          </div>
          <ul>
            <li><strong>Parents assign</strong> chores — to a kid, to another parent or to themselves — with an optional due date and time.</li>
            <li>Chores can repeat daily, on chosen weekdays, monthly or every few days. Each day's chore is completed and verified on its own.</li>
            <li>The person it's assigned to taps <strong>Done</strong> when it's finished.</li>
            <li>
              <strong>Any parent</strong> can then <strong>verify</strong> it — or <strong>return</strong> it to Assigned with a note if it isn't
              really done. Nobody can verify their own work.
            </li>
            <li>Overdue chores are highlighted in red. Every step is recorded with who did it and when.</li>
          </ul>
          <p class="mb-0">
            Find them in <RouterLink :to="{ name: 'chores' }">Chores</RouterLink>: <em>My chores</em>, <em>All family</em>, and
            <em>Awaiting verification</em>, with filters by person, date and status.
          </p>
        </template>

        <template v-else-if="s.id === 'meals'">
          <p>
            Plan breakfast, lunch, dinner and snacks in <RouterLink :to="{ name: 'meals' }">Meals</RouterLink>. A meal can be as simple as
            "Leftovers" or made of several parts — for example <em>marinated pork</em>, <em>mixed vegetables</em> and <em>rice</em>.
          </p>
          <ul>
            <li>Each part can be plain text or a link to one of your recipes (with how many servings to make).</li>
            <li>Planned meals appear on the calendar in the meal color and on the dashboard.</li>
          </ul>
        </template>

        <template v-else-if="s.id === 'recipes'">
          <p>Keep the family favorites in <RouterLink :to="{ name: 'recipes' }">Recipes</RouterLink>.</p>
          <ul>
            <li>Add ingredients (amount, unit, name), step-by-step instructions, notes, categories and a photo.</li>
            <li>Search, filter by category, and mark favorites with a star.</li>
            <li>Change the serving size and the ingredient amounts scale automatically.</li>
            <li><em>Duplicate</em> a recipe to make a variation without changing the original.</li>
          </ul>
        </template>

        <template v-else-if="s.id === 'shopping'">
          <p>Everyone shares one <RouterLink :to="{ name: 'shopping' }">Shopping</RouterLink> list, grouped by store section.</p>
          <ul>
            <li>Add items by hand and tick them off as you shop — the list updates live on every phone.</li>
            <li>
              <strong>Generate from meals:</strong> pick a date range and the app collects the ingredients of the planned recipes, adds up
              duplicates (e.g. 1 cup + 4 tbsp of milk) and lets you review, remove or add items before they go on the list.
            </li>
            <li>
              <strong>Suggestions:</strong> the app remembers how often you buy things and reminds you when something like soap or toothpaste is
              probably running low. Add a suggestion with one tap or dismiss it — they're just reminders.
            </li>
          </ul>
        </template>

        <template v-else-if="s.id === 'photos'">
          <p>Share family photos in <RouterLink :to="{ name: 'photos' }">Photos</RouterLink>.</p>
          <ul>
            <li>Upload from a phone or computer (or drag photos onto the page). iPhone HEIC photos are converted automatically.</li>
            <li>Location and camera details are removed from photos when they're uploaded.</li>
            <li>Tap a photo to view it full screen; swipe or use the arrow keys to move through them. Add captions there.</li>
            <li>The person who uploaded a photo, or any parent, can edit or delete it, or hide it from the screensaver.</li>
          </ul>
          <p>
            <strong>Screensaver:</strong> after {{ session.household?.screensaverMinutes ?? 5 }} minutes without anyone touching the family display,
            it shows a slideshow of your photos with the time and weather. Touch the screen to return to the dashboard — the touch won't press
            anything underneath. It waits while a dialog is open or a form isn't saved. On phones and computers the slideshow only runs when you
            start it from the Photos page.
          </p>
          <p class="mb-0">
            <strong>Night mode</strong> (optional) dims the family display overnight and shows just a clock, so the kitchen isn't lit up at 2 a.m.
          </p>
        </template>

        <template v-else-if="s.id === 'watch'">
          <p>
            Tap <strong>TV</strong> next to the menu button in the top bar to switch to the <RouterLink :to="{ name: 'watch' }">TV</RouterLink> app: free
            live TV, free classic movies, and your family's own movies and shows, all streamed from your home server.
          </p>
          <ul>
            <li>Everyone watches as themselves, with their own <em>Continue watching</em>. The kitchen screen uses a shared Family profile.</li>
            <li><strong>Live TV</strong> lists free channels with what's on now. Some channels may be offline; just try another.</li>
            <li><strong>Free Classics</strong> are old films anyone may watch. Parents tap <em>Add to library</em> to save one to Movies.</li>
            <li>Parents choose the highest rating each kid can see, and whether they can watch live TV, in <em>TV Settings</em>.</li>
          </ul>
        </template>

        <template v-else-if="s.id === 'music'">
          <p>
            Tap <strong>Music</strong> in the top bar for the <RouterLink :to="{ name: 'music' }">Music</RouterLink> app: your family's own music,
            internet radio, and free concerts and albums from the Internet Archive.
          </p>
          <ul>
            <li>A player bar stays at the bottom of every page, so music keeps playing while you use the planner. Tap it to see the queue.</li>
            <li><strong>Radio</strong> has thousands of stations by genre and country. Tap the star to save a family favorite.</li>
            <li><strong>Free Music</strong> plays right away; parents can tap <em>Add to library</em> to keep an album.</li>
            <li>Parents choose who can listen to radio in <em>Music Settings</em>.</li>
          </ul>
        </template>

        <template v-else-if="s.id === 'admin'">
          <ul class="mb-0">
            <li>
              <RouterLink :to="{ name: 'users' }">Users</RouterLink>: add family members, set who is a parent or administrator, change colors, reset
              PINs, unlock locked accounts, and deactivate people who no longer use the app.
            </li>
            <li>
              <RouterLink :to="{ name: 'settings' }">Settings</RouterLink>: household name, time zone, location for the weather, °F/°C, the meal
              color, screensaver and night mode timing, family displays and calendar integrations.
            </li>
            <li><RouterLink :to="{ name: 'audit' }">Audit log</RouterLink>: a history of important changes — who did what, and when.</li>
            <li>
              Backups of the database and photos are made automatically every night on the server. See <code>docs/backup-restore.md</code> in the
              project for restoring.
            </li>
          </ul>
        </template>
      </div>
    </section>
  </div>
</template>

<style scoped>
.guide {
  max-width: 900px;
}
.intro p {
  font-size: 1.05rem;
}
.toc {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(240px, 1fr));
  gap: 0.4rem;
}
.toc-item {
  background: var(--bs-tertiary-bg);
  border-color: transparent;
  color: var(--bs-body-color);
  padding: 0.6rem 0.75rem;
}
.guide-section {
  scroll-margin-top: 80px;
}
.section-toggle {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  width: 100%;
  background: none;
  border: none;
  color: inherit;
  padding: 0.25rem 0;
  text-align: left;
}
.section-icon {
  width: 42px;
  height: 42px;
  border-radius: 12px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  background: var(--bs-primary-bg-subtle);
  color: var(--bs-primary-text-emphasis);
  font-size: 1.1rem;
  flex-shrink: 0;
}
.section-body {
  padding-top: 0.75rem;
  padding-left: calc(42px + 0.75rem);
}
.section-body li {
  margin-bottom: 0.35rem;
}
@media (max-width: 576px) {
  .section-body {
    padding-left: 0;
  }
}
.workflow {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem;
}
.workflow .step {
  border: 2px solid var(--fo-status);
  color: var(--fo-status);
  border-radius: 999px;
  padding: 0.25rem 0.8rem;
  font-weight: 600;
}
</style>
