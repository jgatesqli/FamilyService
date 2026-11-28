# Family Organizer

A self-hosted family hub for the kitchen touchscreen and everyone's phones: a shared **calendar** (with Apple iCloud
and ICS sync), **weather**, **chores** with parent verification, **meal planning**, **recipes**, a smart
**shopping list**, and a **photo** slideshow screensaver.

It runs entirely on your own home server with one `docker compose up -d`, works without an internet connection
(weather and calendar sync simply pause), and has no paid services or accounts.

## Features

- **Dashboard** — today's events, weather, chores by person, meals and the shopping list at a glance.
- **Family members & PINs** — everyone logs in with a 4-digit PIN on a big on-screen keypad. Parents assign and
  verify chores; administrators manage the household with a separate password.
- **Family display mode** — the kitchen screen shows the family view without anyone logged in; personal sessions
  end automatically after a couple of idle minutes.
- **Calendar** — Today, This Week, Next Two Weeks and Month views; recurring events; per-person colors; Apple
  iCloud (CalDAV) and ICS subscriptions imported read-only.
- **Weather** — free forecast from [Open-Meteo](https://open-meteo.com/) (no API key), cached for offline use.
- **Chores** — assign → done → verified (or returned), recurring schedules, overdue highlighting, full history.
- **Meals & recipes** — multi-part meals linked to recipes, scalable servings, favorites and categories.
- **Shopping list** — generate from planned meals (with unit consolidation), live updates across phones, and
  replenishment suggestions based on purchase history.
- **Photos** — upload from any device (iPhone HEIC supported, location data removed), lightbox viewer, and a
  slideshow screensaver with clock and weather. Optional night-time dimming.
- **Installable** as an app on phones (PWA), light/dark theme, audit log, nightly backups.

## Quick start

Requirements: a computer that stays on (mini PC, NAS, Raspberry Pi 4/5 with 4 GB+, or any Linux/Windows/macOS
machine) with [Docker](https://docs.docker.com/get-docker/) and Docker Compose.

```bash
git clone <this repository> family-organizer
cd family-organizer
cp .env.example .env        # set FO_HOSTNAMES, TZ and POSTGRES_PASSWORD
docker compose up -d
```

Open `https://<your server>` and follow the setup wizard. See **[docs/installation.md](docs/installation.md)** for
details, including trusting the HTTPS certificate on phones.

## Documentation

| Guide | What's inside |
| --- | --- |
| [Installation](docs/installation.md) | Requirements, first start, HTTPS certificate, setup wizard, upgrading |
| [Configuration](docs/configuration.md) | Every `.env` setting, household settings, calendar sync, weather, where data lives |
| [Backup & restore](docs/backup-restore.md) | Automatic backups, restoring, moving to a new server |
| [Remote access](docs/remote-access.md) | Private access from phones when away from home with Tailscale (or Headscale) |
| [Kiosk setup](docs/kiosk-setup.md) | Turning a touchscreen + Raspberry Pi / mini PC into the kitchen display |
| [Development](docs/development.md) | Running from source, project structure, conventions |
| [Product requirements](docs/PRD.md) | What the app does and why |

The app also has a built-in **Getting Started** guide in its menu.

## Technology

Vue 3 + Bootstrap 5 + Font Awesome + FullCalendar · ASP.NET Core (.NET 10) + SignalR · PostgreSQL · Caddy ·
Docker Compose. Everything is free and open source.

## License

Licensed under the [Apache License 2.0](LICENSE). See [NOTICE](NOTICE) for third-party attributions.
