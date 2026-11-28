# Backup and restore

## What is backed up

The `backup` service in `docker-compose.yml` runs every night at `FO_BACKUP_HOUR` (default 3:00, server `TZ`) and
writes to `FO_BACKUP_DIR` (default `./backups` next to `docker-compose.yml`):

| File | Contents | Kept |
| --- | --- | --- |
| `backups/db/family-organizer-YYYYMMDD-HHMM.sql.gz` | Full PostgreSQL dump: users, settings, events, chores, meals, recipes, shopping, photo records, audit log | `FO_BACKUP_KEEP_DAYS` days (14) |
| `backups/data/data-YYYYMMDD-HHMM.tar.gz` | The app's `/data` folder: photos + thumbnails, recipe photos, and the **encryption keys** for calendar passwords | newest `FO_BACKUP_DATA_KEEP` (2) |

Not included (and not needed): the Docker images (rebuilt from source) and Caddy's certificates. If Caddy's data is
lost a new local CA is created and phones must trust the new `ca.crt` again. To keep the CA, also back up the
`family-organizer_caddy-data` volume (see "Backing up a Docker volume" below).

**Copy `./backups` somewhere else** — a NAS, a USB drive, or a cloud drive. A backup on the same disk doesn't
protect against that disk failing. For example, with `rsync` from another machine:

```bash
rsync -a server:/path/to/family-organizer/backups/ /mnt/nas/family-organizer-backups/
```

### Taking a backup now

```bash
docker compose run --rm -e RUN_ONCE=1 backup
```

Do this before upgrading or making big changes. Watch the nightly job with `docker compose logs backup`.

## Restoring the database

1. Stop the app so nothing writes during the restore (the database keeps running):

   ```bash
   docker compose stop app
   ```

2. Restore a dump. The dump contains `DROP … IF EXISTS` statements, so it replaces the current data:

   ```bash
   gunzip -c backups/db/family-organizer-20261128-0300.sql.gz \
     | docker compose exec -T db psql -U family -d family_organizer
   ```

   Use your own `POSTGRES_USER` / `POSTGRES_DB` values if you changed them in `.env`. On Windows PowerShell, run
   this from WSL or Git Bash (PowerShell pipes can alter the bytes).

3. Start the app again (any newer migrations are applied automatically):

   ```bash
   docker compose start app
   ```

## Restoring photos and keys

```bash
docker compose stop app
docker compose run --rm --no-deps --entrypoint sh \
  -v "$(pwd)/backups/data:/restore:ro" app \
  -c 'rm -rf /data/* && tar xzf /restore/data-20261128-0300.tar.gz -C /data'
docker compose start app
```

On Windows, run this in PowerShell with `-v "${PWD}/backups/data:/restore:ro"` (Git Bash rewrites the path).

Restore the database and the photos from backups taken on the **same night** so photo records and files match.
Photos whose files are missing show as broken images and can be deleted in the app.

## Moving to a new server

1. On the old server take a fresh backup (`docker compose run --rm -e RUN_ONCE=1 backup`) and stop everything
   (`docker compose down`).
2. Copy the project folder **including `.env` and `backups/`** to the new server (or `git clone` again and copy
   `.env` + `backups/`).
3. On the new server, update `FO_HOSTNAMES` in `.env` if the name/IP changes, then start only the database:

   ```bash
   docker compose up -d db
   ```

4. Restore the database and the photos as described above (the `app` container is created by the
   `docker compose run` step, or run `docker compose create app` first).
5. Start everything: `docker compose up -d`.
6. Phones must trust the new server's certificate (`http://<new server>/ca.crt`) unless you also moved the
   `caddy-data` volume. Re-register the kitchen screen as a family display if its browser data was reset.

## Backing up a Docker volume

To archive any volume (for example Caddy's CA):

```bash
docker run --rm -v family-organizer_caddy-data:/v:ro -v "$(pwd)/backups:/out" alpine \
  tar czf /out/caddy-data.tar.gz -C /v .
```

and to restore it into a (stopped) stack:

```bash
docker compose stop caddy
docker run --rm -v family-organizer_caddy-data:/v -v "$(pwd)/backups:/in:ro" alpine \
  sh -c 'rm -rf /v/* && tar xzf /in/caddy-data.tar.gz -C /v'
docker compose start caddy
```

## Testing your backups

Every few months, restore the latest backup into a scratch copy to make sure it works — for example, clone the
project into another folder, set different `FO_HTTP_PORT`/`FO_HTTPS_PORT` and a different project name
(`docker compose -p fo-restore-test …`), restore, and browse to it.
