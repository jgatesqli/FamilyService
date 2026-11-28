# Family Organizer — Product Requirements Document

Version: 0.3
Status: Approved for build

## 1. Overview

A self-hosted Family Organizer that helps a household manage calendars, chores, meals,
recipes, shopping lists and family photos. It runs on a home server, is used mainly on a
21.5" landscape kitchen touchscreen (1920×1080), and is fully responsive for phones,
tablets and desktops. It is open source (Apache 2.0) so other families can deploy it with
one `docker compose up`.

## 2. Technology

| Concern | Choice |
| --- | --- |
| Frontend | Vue 3 (`<script setup>`, plain JS), Vite, Pinia, Vue Router, Bootstrap 5.3, Font Awesome Free, FullCalendar (MIT) |
| Backend | ASP.NET Core (.NET 10 LTS) REST API + SignalR for live updates |
| Database | PostgreSQL 17, EF Core migrations applied automatically at startup |
| Caching | None (Redis is not required) |
| TLS | Caddy reverse proxy with an internal CA (`tls internal`) |
| Deployment | One `docker-compose.yml` at the repo root (`db`, `app`, `caddy`, `backup`) |
| License | Apache License 2.0 |

All dependencies are free and open source. The app works fully offline; weather and
external calendar sync pause while offline and resume automatically.

## 3. Users, roles and authentication

### Roles
Each user has:
- `IsAdmin` — can manage users, household settings and integrations.
- `IsParent` — can assign chores and verify chores. Set by an admin.
- The first user created in setup is both admin and parent.

| Action | Child | Parent | Admin |
| --- | --- | --- | --- |
| View calendar, chores, meals, recipes, shopping, photos | ✔ | ✔ | ✔ |
| Mark own chore completed | ✔ | ✔ | ✔ |
| Add / check off shopping items | ✔ | ✔ | ✔ |
| Upload photos | ✔ | ✔ | ✔ |
| Create / edit / delete events, meals, recipes | | ✔ | ✔ |
| Create / assign chores (to anyone, incl. self) | | ✔ | ✔ (if parent) |
| Verify or return a completed chore | | ✔ | ✔ (if parent) |
| Delete any photo | | ✔ | ✔ |
| Manage users, settings, integrations, audit log | | | ✔ |

Nobody may verify a chore they completed themselves.

### Authentication
- Family members log in by tapping their avatar and entering a 4-digit PIN (on-screen keypad).
- Admins additionally have a username + password used for admin-only areas
  (the admin can also use their PIN for everyday actions).
- PINs and passwords are hashed (PBKDF2 via ASP.NET Core Identity's `PasswordHasher`).
- Rate limiting: 5 failed PIN attempts lock that user for 5 minutes; requests to the login
  endpoints are also rate-limited per client IP.
- Users can change their own PIN; admins can reset PINs and passwords.
- There are no default credentials: the setup wizard creates the first admin.
- Sessions use an HTTP-only cookie.

### Family display devices (kiosk)
- An admin can mark a browser as a **family display** (e.g. the kitchen screen). It then
  shows the family dashboard and all read-only views without anyone logged in.
- A person taps their avatar + PIN to act. On a display device, a personal session ends
  after 2 minutes of inactivity (configurable) and the screen returns to the family view.
- On a display device, assigning a chore to someone else or verifying a chore requires the
  parent to re-enter their PIN.
- On personal devices (phones), sessions last 30 days.

## 4. Navigation and dashboard

Slide-out navigation: Home, Calendar, Chores, Meals, Recipes, Shopping, Photos, Getting
Started, Settings, Users (admin), Audit Log (admin).

The family dashboard shows: today's events, current weather + today's forecast, today's
chores by person with status, today's meals, shopping list count and replenishment
suggestions. When a person logs in, their personal view emphasizes their chores and their
events.

## 5. Calendar

- Views: Today, This Week, Next Two Weeks, Month (FullCalendar).
- Events: title, description, location, start/end, all-day flag, recurrence (RRULE),
  assigned family members (zero or more = family-wide).
- Editing a recurring event offers "this event" or "the whole series".
- Per-member colors; show/hide individual calendars (remembered per device).
- Meals appear on the calendar in a separate configurable meal color.
- Chores appear in the Today view.
- Household timezone is a setting.

### External calendars
- **Apple iCloud** via CalDAV using an Apple ID + app-specific password. Admin picks which
  iCloud calendars to import and which family member (or family) they belong to.
- **ICS subscription URL** (Google, Outlook, school calendars, etc.).
- v1 is read-only import, every 15 minutes (configurable), with "sync now".
- External events keep their source and UID (no duplicates) and are shown read-only.
- Sync status (last success, last error) is shown in Settings.
- Credentials are encrypted at rest with ASP.NET Core Data Protection (keys on a volume).
- The model leaves room for two-way sync later.

## 6. Weather

- Open-Meteo (free, no API key). Home location set by city search (Open-Meteo geocoding).
- Units: Fahrenheit/Celsius (setting).
- Refreshes every 30 minutes; the last forecast is stored so it still shows offline, marked
  with "as of" time when stale (> 2 hours).
- Today: current conditions, temperature, hourly forecast, high/low, precipitation.
- Week: daily high/low + precipitation chance. Two-week/month: compact icon + high/low where
  forecast exists (up to 16 days).

## 7. Chores

- Created and assigned only by parents (to any member, including themselves or another parent).
- Fields: title, description, assignee, due date, optional due time.
- Records who created/assigned it.
- Recurrence: daily, weekly (chosen weekdays), monthly (day of month), every N days.
  Recurring chores generate independent instances 14 days ahead.
- Missed chores remain and are shown as overdue; instances are not duplicated.
- Chore templates (saved title/description) for fast assignment.
- Workflow: **Assigned → Completed → Verified**, or Completed → Assigned (returned, with optional note).
- Only the assignee (or a parent) can mark completed. Any parent other than the completer can verify/return.
- History records every action with actor and timestamp.
- Views: My chores, All family, Awaiting verification; filters by member, date range, status.
  Overdue chores are clearly marked.
- Out of scope for v1 (but the model allows it): points/rewards, rotating assignees.

## 8. Meals

- Meal types: breakfast, lunch, dinner, snack; dinner is emphasized.
- A meal is on a date and has components. A component is either free text (e.g. "rice")
  or a linked recipe with a servings count.
- Meals appear on the calendar in the meal color.

## 9. Recipes

- Name, description, servings, prep/cook time, ingredients (quantity, unit, name, note),
  ordered instructions, notes, categories, optional photo, favorite flag.
- Create, edit, delete, duplicate, search, filter by category/favorites.
- Scale ingredient quantities by serving size.

## 10. Shopping list

- One shared list with categories (Produce, Dairy, Meat, Bakery, Pantry, Frozen, Household,
  Personal care, Other — editable).
- Add/edit/remove items, mark purchased, view/clear purchased items.
- **Generate from meals**: pick a date range; ingredients from linked recipes (scaled to the
  meal's servings) are consolidated by name and compatible units (volume, weight, count)
  are combined. The user reviews, removes, edits and adds items before confirming.
- **Purchase history & suggestions**: tracks last purchased date and frequency per item.
  An item is suggested once its expected interval (user-defined, else average interval
  after 2+ purchases) has elapsed. Suggestions can be added or dismissed (until the next
  interval). Suggestions are reminders only.
- Live updates across devices (SignalR).

## 11. Photos and screensaver

- Upload (multi-file), view, delete. Stored on a local volume.
- JPEG/PNG/WebP/HEIC accepted (HEIC converted to JPEG), auto-rotated, thumbnails generated.
  Max 25 MB per file. No video in v1.
- Screensaver after configurable inactivity (default 5 minutes): photo slideshow with clock
  and current weather. Any touch exits to the dashboard.
- Screensaver never starts while a dialog/form is open or there is unsaved work.
- Optional night mode: dim the display between configurable hours.

## 12. Getting Started

In-app guide covering navigation, accounts/PINs, family display mode, calendar & sync,
events, chores workflow, meals, recipes, shopping, photos and screensaver.

## 13. Deployment and operations

- `docker compose up -d` from the repo root starts everything.
- `.env.example` documents all settings (hostname, ports, DB password, timezone).
- HTTPS via Caddy's internal CA; the root certificate is downloadable at
  `http://<host>/ca.crt` for installing on phones/tablets.
- Volumes: database, photos/app data (incl. Data Protection keys), Caddy data, backups.
- Nightly `pg_dump` backup container with retention (default 14 days).
- Images build for amd64 and arm64.
- Docs: installation, configuration, upgrade, backup/restore, kiosk setup.
- PWA: installable on phones (manifest + service worker caching the app shell).

## 14. General

- Responsive; large touch targets on the kiosk; light/dark theme.
- Audit log for important actions (events, chores, meals, recipes, shopping, users,
  settings), viewable by admins.
- Clear error and integration status messages.

## 15. Repository structure

```
FamilyService/
├── docker-compose.yml
├── .env.example
├── Dockerfile
├── deployment/            Caddyfile, backup script
├── frontend/              Vue 3 app
├── backend/
│   ├── FamilyOrganizer.sln
│   └── src/
│       ├── FamilyOrganizer.Api/             controllers, auth, SignalR hub, hosting
│       ├── FamilyOrganizer.Application/     services, DTOs, business rules
│       ├── FamilyOrganizer.Domain/          entities, enums
│       └── FamilyOrganizer.Infrastructure/  EF Core, migrations, weather, CalDAV, photo storage
├── docs/
└── README.md / LICENSE
```
