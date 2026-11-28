# Installation

Family Organizer runs as four Docker containers started by one `docker-compose.yml`:

| Service | What it does |
| --- | --- |
| `db` | PostgreSQL 17 database |
| `app` | The .NET API, which also serves the web app |
| `caddy` | HTTPS in front of the app, using its own local certificate authority |
| `backup` | Nightly database + photo backups into `./backups` |

## Requirements

- A computer that stays on: mini PC, NAS, Raspberry Pi 4/5 (4 GB RAM or more), or any Linux, Windows or macOS
  machine. Both x86-64 (amd64) and ARM64 are supported.
- [Docker Engine](https://docs.docker.com/engine/install/) with the Compose plugin (`docker compose version`), or
  Docker Desktop.
- About 1 GB of disk for the images plus room for your photos and backups.
- Ports **80** and **443** free on that machine (they can be changed, see below).
- Internet access is needed for the first build (to download images and packages). After that the app works
  offline; only weather and external calendar sync need the internet.

## Quick start

```bash
git clone <repository url> family-organizer
cd family-organizer
cp .env.example .env
```

Edit `.env` (all settings are explained in [configuration.md](configuration.md)). At minimum set:

- `FO_HOSTNAMES` — every name or IP address you'll type in the browser, comma-separated, e.g.
  `FO_HOSTNAMES=localhost, familyhub.local, 192.168.1.50`. Give the server a fixed IP address (a DHCP reservation in
  your router) so this doesn't change.
- `TZ` — your time zone, e.g. `America/Denver`.
- `POSTGRES_PASSWORD` — a long random string. **Set this before the first start**; the database keeps the
  password it was created with.

Then start everything:

```bash
docker compose up -d
```

The first start builds the app image, which takes a few minutes (longer on a Raspberry Pi). Check progress with
`docker compose ps` — all services should become `running` and `app` should report `healthy`.

Open `https://<server>` (for example `https://192.168.1.50`). Until you install the certificate (next section)
the browser warns that the connection isn't private.

> Using different ports: set `FO_HTTP_PORT` / `FO_HTTPS_PORT` in `.env`, e.g. `8080` and `8443`, and browse to
> `https://<server>:8443`.

## Trusting the HTTPS certificate

Caddy creates a private certificate authority (CA) for your household and issues certificates for every name in
`FO_HOSTNAMES`. Install the CA's root certificate once on each device so browsers trust the app — this is also
required to install the app on a phone's home screen and for PINs to be sent encrypted.

Download it from **`http://<server>/ca.crt`** (plain `http`, on the HTTP port). The file is
`family-organizer-ca.crt`.

**iPhone / iPad**

1. Open `http://<server>/ca.crt` in **Safari** and allow the download ("Profile Downloaded").
2. Settings → General → **VPN & Device Management** → *Family Organizer…* → **Install**.
3. Settings → General → About → **Certificate Trust Settings** → turn on full trust for the certificate.

**Android** (wording varies by manufacturer)

1. Download `http://<server>/ca.crt`.
2. Settings → Security (& privacy) → More security settings → Encryption & credentials → **Install a certificate**
   → **CA certificate** → choose the downloaded file and confirm.

**Windows**

1. Download the file and double-click it → **Install Certificate…**
2. Choose **Local Machine** → *Place all certificates in the following store* → **Trusted Root Certification
   Authorities** → Finish. Restart the browser.

**macOS**

1. Download the file and double-click it to open **Keychain Access**; add it to the **System** keychain.
2. Double-click the certificate → Trust → *When using this certificate*: **Always Trust**.

**Linux desktop (Chrome/Chromium)**: Settings → Privacy and security → Security → Manage certificates →
Authorities → Import, and tick "Trust this certificate for identifying websites". Or from a terminal:
`certutil -d sql:$HOME/.pki/nssdb -A -t "C,," -n family-organizer -i family-organizer-ca.crt`.

**Firefox** keeps its own list: Settings → Privacy & Security → Certificates → View Certificates → Authorities →
Import.

The root certificate is valid for 10 years and survives restarts and upgrades (it lives in the `caddy-data`
volume). If you delete that volume a new CA is created and devices must trust the new one.

## First-run setup wizard

The first visit opens the setup wizard:

1. **Household** — name, time zone, °F/°C, first day of the week.
2. **Location** — search for your town (used for the weather). Can be skipped and set later.
3. **Administrator** — your name, color, a **username + password** (for admin settings) and your **4-digit
   PIN** (for everyday use). There are no default credentials; this account is created here.
4. **Family** — add the other family members with a name, color, PIN and whether they're a **parent**
   (parents can assign and verify chores). More people can be added later under *Users*.
5. **Finish** — you're logged in and taken to the in-app *Getting Started* guide.

## Making the kitchen screen a family display

On the kitchen touchscreen (see [kiosk-setup.md](kiosk-setup.md) for the hardware side):

1. Open the app, tap **Log in** → *Administrator login* (username + password).
2. Menu → **Settings** → *This device* → **Make family display**.
3. Log out. The screen now shows the family dashboard to everyone; people tap **Log in** and their PIN to act as
   themselves, and are logged out automatically after a couple of idle minutes.

Family displays are listed (and can be removed) under Settings → *Family displays*.

## Installing on phones

After trusting the certificate, open the app in the phone's browser:

- **iPhone**: Safari → Share → **Add to Home Screen**.
- **Android**: Chrome → ⋮ → **Install app** / **Add to Home screen**.

Each person logs in once with their PIN; phones stay logged in for 30 days.

## Upgrading

```bash
cd family-organizer
git pull
docker compose up -d --build
```

Database migrations run automatically when the app starts. Backups are taken nightly, but it's a good idea to take
one right before upgrading:

```bash
docker compose run --rm -e RUN_ONCE=1 backup
```

To see what changed or roll back, use `git log` / `git checkout <version>` and run `docker compose up -d --build`
again (rolling back across a database migration requires restoring the backup taken before the upgrade — see
[backup-restore.md](backup-restore.md)).

## Stopping and uninstalling

- Stop: `docker compose stop` · Start again: `docker compose start`
- Remove containers but keep all data: `docker compose down`
- Remove **everything including all data and photos**: `docker compose down -v` (and delete `./backups` if you
  don't want the backups either).

## Troubleshooting

| Problem | What to check |
| --- | --- |
| Browser says the certificate is not valid for this name | The name/IP you typed isn't in `FO_HOSTNAMES`. Add it to `.env` and run `docker compose up -d`. |
| Port 80/443 already in use | Change `FO_HTTP_PORT` / `FO_HTTPS_PORT` in `.env`. |
| `app` keeps restarting | `docker compose logs app` — usually the database password in `.env` was changed after the database was created. |
| Weather or calendar sync not updating | The server needs internet access; status and last error are shown in Settings. |
| Forgot the admin password | Another admin can set it under *Users*. If you're the only admin, see "Resetting the administrator" in [configuration.md](configuration.md). |
