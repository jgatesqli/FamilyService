# Configuration

There are two kinds of settings:

- **Server settings** in the `.env` file next to `docker-compose.yml` (ports, hostnames, database, backups).
  Apply changes with `docker compose up -d`.
- **Household settings** inside the app (Menu → Settings), changed by an administrator. They're stored in the
  database and take effect immediately on every device.

## `.env` reference

Copy `.env.example` to `.env`. Every variable has a default, so the app also starts without a `.env` file.

| Variable | Default | Description |
| --- | --- | --- |
| `FO_HOSTNAMES` | `localhost` | Comma-separated hostnames and IP addresses you use to reach the app, e.g. `localhost, familyhub.local, 192.168.1.50`. Caddy issues an HTTPS certificate for each. Browsing by a name that isn't listed gives a certificate error. |
| `FO_DEFAULT_SNI` | `localhost` | The certificate Caddy uses when a browser connects by IP address (browsers send no server name for IPs). Set it to the IP you browse to, e.g. `192.168.1.50`. |
| `FO_HTTP_PORT` | `80` | Host port for plain HTTP. It only serves the root certificate (`/ca.crt`) and redirects everything else to HTTPS. |
| `FO_HTTPS_PORT` | `443` | Host port for HTTPS (the app itself). |
| `TZ` | `UTC` | Server time zone (IANA name such as `America/Denver`). Used for logs and the backup schedule. The household time zone used for events and chores is set in the app. |
| `POSTGRES_DB` | `family_organizer` | Database name. |
| `POSTGRES_USER` | `family` | Database user. |
| `POSTGRES_PASSWORD` | `family` | Database password. The database is only reachable inside Docker's private network, but use a long random value. **Only applied when the database is first created** — to change it later, run `docker compose exec db psql -U family -d family_organizer -c "ALTER USER family PASSWORD 'new-password';"` and then update `.env` and run `docker compose up -d`. |
| `FO_BACKUP_DIR` | `./backups` | Folder on the server where backups are written. |
| `FO_BACKUP_HOUR` | `3` | Hour of the day (0–23, server `TZ`) to take the nightly backup. |
| `FO_BACKUP_KEEP_DAYS` | `14` | Database dumps older than this many days are deleted. |
| `FO_BACKUP_DATA_KEEP` | `2` | Number of photo/key archives to keep (these can be large). |
| `COMPOSE_PROFILES` | *(none)* | Optional services to start too, comma-separated: `tailscale` ([remote access](remote-access.md)), `watch` ([Watch app](watch.md)). |
| `FO_MEDIA_DIR` | `./media` | Folder on the server for the [Watch app](watch.md): `Movies`, `Shows` and `Music`. Jellyfin reads it; the app saves downloaded free movies into `Movies`. |
| `COMPOSE_FILE` | *(unset)* | Set to `docker-compose.yml:docker-compose.vpn.yml` (`;` on Windows) to send the Watch app's internet traffic through a VPN. See [watch.md](watch.md#vpn). |
| `VPN_SERVICE_PROVIDER`, `WIREGUARD_PRIVATE_KEY`, `WIREGUARD_ADDRESSES`, `VPN_SERVER_COUNTRIES`, `VPN_SERVER_CITIES` | | VPN settings for [Gluetun](https://github.com/qdm12/gluetun-wiki), used only with the VPN file above. |

### Advanced: app container settings

The `app` service is configured through environment variables in `docker-compose.yml` (ASP.NET Core style,
`__` separates sections). You normally don't need to change these.

| Variable | Description |
| --- | --- |
| `ConnectionStrings__Default` | PostgreSQL connection string (built from the `POSTGRES_*` values). |
| `Storage__DataPath` | Where photos, recipe photos and encryption keys are stored inside the container (`/data`). |

To reach the app over plain HTTP from the server itself (for a kiosk browser running on the same machine),
uncomment the `ports: - "127.0.0.1:8080:8080"` lines under `app` and use `http://localhost:8080`. `localhost` is
treated as a secure origin by browsers, so everything works without a certificate.

## Household settings (in the app)

Menu → **Settings** (administrators; saving asks for the admin password if you logged in with a PIN).

| Setting | Description |
| --- | --- |
| Household name | Shown in the top bar and on the login screen. |
| Time zone | All event and chore times are household wall-clock times in this zone. |
| Location | Used for the weather forecast. Search by town, or enter latitude/longitude (works offline). |
| Temperature | Fahrenheit or Celsius. |
| Week starts on | Sunday or Monday (calendar views). |
| Calendar sync (minutes) | How often external calendars are refreshed (5–1440, default 15). |
| Display auto-logout (minutes) | On family displays, a logged-in person is logged out after this much inactivity (default 2). |
| Meal color / whole-family color | Calendar colors for meals and for events assigned to nobody. |
| Screensaver after (minutes) | Idle time before the photo slideshow starts on family displays; `0` turns it off (default 5). |
| Seconds per photo | Slideshow speed (default 10). |
| Night mode | Dims family displays between the chosen times (e.g. 22:00–06:00) and shows a dark clock-only screensaver. |

Per-person settings (name, color, emoji, parent/admin, active) are under Menu → **Users**. Each person can change
their own PIN under Settings → *My account*.

### Family displays

A browser registered as a family display (Settings → *This device* → **Make family display**, as an admin) shows
family information without anyone logged in. The registration is stored as a long-lived cookie in that browser;
clearing the browser's data removes it. Admins can revoke displays under Settings → *Family displays*.

## Calendar integrations

Menu → Settings → **Calendar integrations** (administrators). Imported events are read-only in the app and
refresh on the *Calendar sync* interval; each connection shows its last successful sync and the last error.

### Apple iCloud calendars

iCloud requires an **app-specific password** (your normal Apple ID password won't work):

1. Sign in at [account.apple.com](https://account.apple.com) → **Sign-In and Security** → **App-Specific
   Passwords** → *Generate*. Name it "Family Organizer". (Two-factor authentication must be on.)
2. In the app, add an **Apple iCloud** connection with your Apple ID email and the generated password.
3. Choose which of your iCloud calendars to import, and whose they are (a family member, or the whole family).

Each family member with an iPhone can connect their own iCloud account the same way (an admin enters it). Shared
iCloud family calendars appear in the list of the account they're shared with. You can revoke the app-specific
password at any time on account.apple.com.

### ICS subscription links (Google, Outlook, schools, sports teams…)

Any calendar that offers an ICS/iCal link can be added as an **ICS subscription**:

- **Google Calendar**: calendar settings → *Integrate calendar* → **Secret address in iCal format**.
- **Outlook.com / Microsoft 365**: Settings → Calendar → Shared calendars → *Publish a calendar* → **ICS** link.
- School and team websites usually have a "Subscribe" or "iCal" link.

`webcal://` links work too (they're fetched over https).

### How credentials are stored

Passwords for calendar connections are encrypted with ASP.NET Core Data Protection. The encryption keys are in the
`app-data` volume (`/data/keys`) and are included in the data backups. If the keys are lost, connections must be
re-entered.

## Weather

Weather comes from [Open-Meteo](https://open-meteo.com/) — free, no account or API key. The server refreshes the
forecast about every 30 minutes and stores the last one, so it still shows (marked with its age) while offline.
Set the household location in Settings for weather to appear. Weather data © Open-Meteo, licensed under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

## Where data lives

| Docker volume / folder | Contents |
| --- | --- |
| `db-data` | The PostgreSQL database: users, events, chores, meals, recipes, shopping, settings, audit log. |
| `app-data` (`/data` in the app) | `photos/` (photos and thumbnails), `recipe-photos/`, `keys/` (Data Protection keys that encrypt calendar passwords). |
| `caddy-data` | HTTPS certificates and the local root CA (`/data/caddy/pki/authorities/local/root.crt`). |
| `caddy-config` | Caddy's runtime configuration. |
| `./backups` (`FO_BACKUP_DIR`) | Nightly backups — see [backup-restore.md](backup-restore.md). |
| `jellyfin-config`, `jellyfin-cache` | Watch app: Jellyfin's data (watch history, channel setup, artwork). Not in the nightly backups; the app can set Jellyfin up again from scratch. |
| `epg-data` | Watch app: the TV guide's channel list and downloaded listings. |
| `./media` (`FO_MEDIA_DIR`) | Watch app: movies, shows and music files. Not in the nightly backups. |

Docker volume names are prefixed with the project name, e.g. `family-organizer_app-data`
(`docker volume ls`).

## Security notes

- The app is designed for your **home network**. Don't forward ports 80/443 from your router to the internet —
  4-digit PINs are not meant to withstand internet-wide guessing. For access away from home, use a VPN such as
  [Tailscale](https://tailscale.com/) or WireGuard, and add the VPN hostname/IP to `FO_HOSTNAMES`.
- PINs and passwords are stored as salted PBKDF2 hashes. Five wrong attempts lock an account for five minutes,
  and login requests are rate-limited per device.
- Uploaded photos have their location (GPS) and camera metadata removed.

## Resetting the administrator

Another administrator can set a new password for anyone under **Users**, so we recommend making **two** adults
administrators. After five wrong attempts an account is locked for five minutes and then unlocks by itself.

There is currently no built-in way to recover if the *only* administrator forgets their password; restoring a
backup does not help either, because the password is stored as a one-way hash. Keep the admin password in your
password manager.
