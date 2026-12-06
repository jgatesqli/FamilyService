# Development

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (see `backend/global.json`)
- [Node.js 22+](https://nodejs.org/) and npm
- Docker (for PostgreSQL, and to build the production image)
- Git

On Windows: `winget install --id Microsoft.DotNet.SDK.10 -e`, `winget install --id OpenJS.NodeJS.LTS -e`,
`winget install --id Docker.DockerDesktop -e`, `winget install --id Git.Git -e` (see the README).

## Running locally

1. Start the development database (PostgreSQL on `localhost:5544`, so it doesn't clash with a locally
   installed PostgreSQL on 5432):

   ```bash
   docker compose -f docker-compose.dev.yml up -d
   ```

   `appsettings.Development.json` already points the API at it.

2. Run the API (http://localhost:5080; the frontend dev server proxies `/api` and `/hubs` there):

   ```bash
   cd backend/src/FamilyOrganizer.Api
   dotnet run
   ```

   Migrations are applied at startup. Uploaded photos and Data Protection keys go to `data/` relative to the
   current directory — run from the API project folder as above so they land in the git-ignored
   `backend/src/FamilyOrganizer.Api/data/`, or set `Storage__DataPath`.

3. Run the frontend:

   ```bash
   cd frontend
   npm install
   npm run dev
   ```

   Open http://localhost:5173 and complete the setup wizard. Use `VITE_API_TARGET=http://localhost:5081` to point
   the proxy at another API port and `VITE_PORT` to change the dev server port.

4. Watch app (optional): start a development Jellyfin and point the API at it. The media folder is
   `backend/src/FamilyOrganizer.Api/data/media`, which both sides see; there's no TV guide or VPN in development.

   ```bash
   docker compose -f docker-compose.dev.yml --profile watch up -d
   cd backend/src/FamilyOrganizer.Api
   Watch__JellyfinUrl=http://localhost:8096 Watch__MediaPath=data/media dotnet run
   ```

   (PowerShell: `$env:Watch__JellyfinUrl='http://localhost:8096'; $env:Watch__MediaPath='data/media'; dotnet run`.)

5. Tests: `cd backend && dotnet test`. Frontend production build: `cd frontend && npm run build`.

6. Full stack exactly as deployed: `docker compose up -d --build` from the repository root.

### NuGet / npm sources

`backend/nuget.config` and `frontend/.npmrc` pin the public nuget.org and npmjs.org registries so builds don't
depend on machine-wide (e.g. corporate) package feeds.

## Database migrations

EF Core migrations live in `backend/src/FamilyOrganizer.Infrastructure/Persistence/Migrations`. The `dotnet-ef`
tool is pinned in `backend/dotnet-tools.json`:

```bash
cd backend
dotnet tool restore
dotnet ef migrations add <Name> \
  -p src/FamilyOrganizer.Infrastructure -s src/FamilyOrganizer.Infrastructure -o Persistence/Migrations
```

A design-time factory (`DesignTimeDbContextFactory`) means no database connection is needed to add a migration.
The app runs `Database.MigrateAsync()` at startup, so deployments upgrade automatically.

Model conventions (see `AppDbContext`):

- Every class deriving from `Domain.Common.Entity` is mapped automatically; keys, indexes and relationships go in
  `IEntityTypeConfiguration` classes in `Persistence/Configurations.cs` (or a new file in Infrastructure).
- `DateTime` properties whose names end in `Utc` are instants (`timestamptz`); all other `DateTime`s are
  **household wall-clock times** (`timestamp without time zone`). The household time zone is available through
  `IHouseholdClock`.
- The API exchanges wall-clock times as ISO strings without an offset (`2026-11-28T18:00:00`) and dates as
  `2026-11-28`.

## Project structure

```
backend/
  src/FamilyOrganizer.Domain/          Entities and enums (no dependencies)
  src/FamilyOrganizer.Application/     Services, DTOs, business rules; IAppDbContext and other abstractions
  src/FamilyOrganizer.Infrastructure/  EF Core, migrations, Magick.NET photo store, weather/CalDAV clients, background jobs
  src/FamilyOrganizer.Api/             Controllers, authentication, SignalR hub, hosting (also serves the built frontend)
  tests/FamilyOrganizer.Tests/         xUnit tests, one folder per feature
frontend/
  src/api/          One module per feature wrapping the axios client
  src/components/   Shared (common/, layout/) and feature components
  src/composables/  useRealtime, useUiGuards
  src/stores/       Pinia: session, ui, authPrompt
  src/views/        One view per route (see src/router/index.js)
deployment/         Caddyfile, backup script
docker-compose.yml  Production stack (db, app, caddy, backup)
Dockerfile          Multi-stage build: Vite build + dotnet publish → aspnet runtime image
```

## Backend conventions

- **Services** are classes marked `[Service]` (default scoped; `[Service(ServiceLifetime.Singleton)]` etc.). They
  are registered automatically as themselves and as every `FamilyOrganizer.*` interface they implement — no DI
  wiring needed. Infrastructure implementations of Application interfaces (e.g. `IPhotoStore`) work the same way.
- **Background jobs**: any non-abstract `BackgroundService` in the Infrastructure assembly is registered as a
  hosted service automatically.
- **Controllers** are thin and delegate to services. Every endpoint requires a logged-in person *or* a family
  display unless marked `[AllowAnonymous]` (fallback authorization policy). **Write operations must check
  permissions in the service** with `ICurrentUser.RequireUserAsync()`, `RequireParentAsync()` or
  `RequireAdminAsync()` (admin also requires a password session).
- **Errors**: throw `ValidationException` (400), `ForbiddenException` (403), `NotFoundException` (404),
  `ConflictException` (409) or `AppException(status, message)`; `ErrorHandlingMiddleware` returns `{ "message": … }`.
- **Audit**: call `IAuditLog.RecordAsync(action, entityType, entityId, summary)` before `SaveChangesAsync` for
  important changes.
- **Live updates**: after a write, call `IChangeNotifier.NotifyAsync(ChangeTopics.X)`. SignalR broadcasts
  `changed` with the topics, and views subscribed with `useRealtime('x', reload)` refetch.
- **Recurrence**: `Application.Common.Recurrence` expands iCalendar RRULEs (Ical.Net) over wall-clock times.

## Authentication model

- `fo_session` cookie — a person, signed in with a PIN (`fo:amr=pin`) or admin password (`fo:amr=pwd`). 30 days on
  personal devices; on family displays the UI logs out after `DisplaySessionMinutes` of inactivity (server cap
  30 minutes).
- `fo_display` cookie — marks a browser as a family display (token hash stored in `DisplayDevice`).
- The `Combined` scheme merges both, so `ICurrentUser` exposes `UserId`, `IsDisplayDevice` and
  `IsPasswordSession`.

### The auth prompt flow (frontend)

`src/api/client.js` handles authorization failures globally and retries the request:

| Server response | Prompt | Retry |
| --- | --- | --- |
| `401` | "Who are you?" — member picker + PIN (logs in) | same request |
| `403 PIN_REQUIRED` | current user re-enters their PIN (family displays, sensitive actions) | adds `X-Confirm-Pin` header |
| `403 ADMIN_PASSWORD_REQUIRED` | admin username + password (upgrades the session) | same request |

So views just call the API; if the user cancels, the promise rejects with `error.cancelled = true` (don't show an
error message for that). Server-side, `AuthService.ConfirmActingUserAsync(user, ct)` enforces the PIN on family
displays.

## Frontend conventions

- Vue 3 `<script setup>`, plain JavaScript, Bootstrap 5.3 classes, Font Awesome Free icons (`fa-solid fa-…`),
  scoped styles; `.fo-card` for panels. Global styles are in `src/assets/main.css`.
- Use `AppModal` for dialogs. Modals and unsaved forms must register with `useModalGuard` / `useDirtyGuard` (from
  `composables/useUiGuards.js`) so the screensaver and the family-display auto-logout don't interrupt them.
- Large touch targets (`btn-touch`, `btn-lg`) — the primary device is a touchscreen.
- `session` store: current user, roles, household settings and member colors (`memberColor(id)`).
- The screensaver can be started from code with `startScreensaver()` from
  `components/screensaver/useScreensaver.js`.

## Building the image for several architectures

```bash
docker buildx build --platform linux/amd64,linux/arm64 -t <registry>/family-organizer:latest --push .
```

The build stages run on the build machine's architecture; only the small runtime stage is per-platform.
