#!/bin/sh
# Nightly backups, run by the "backup" service in docker-compose.yml.
#   /backups/db/family-organizer-YYYYMMDD-HHMM.sql.gz   database dump, kept BACKUP_KEEP_DAYS days
#   /backups/data/data-YYYYMMDD-HHMM.tar.gz            photos + encryption keys, newest BACKUP_DATA_KEEP kept
# Set RUN_ONCE=1 to take one backup and exit (used by "docker compose run --rm -e RUN_ONCE=1 backup").
set -eu

BACKUP_HOUR="${BACKUP_HOUR:-3}"
BACKUP_KEEP_DAYS="${BACKUP_KEEP_DAYS:-14}"
BACKUP_DATA_KEEP="${BACKUP_DATA_KEEP:-2}"

mkdir -p /backups/db /backups/data

backup() {
  stamp="$(date +%Y%m%d-%H%M)"
  echo "[backup] $(date) starting"

  pg_dump --clean --if-exists --no-owner | gzip > "/backups/db/family-organizer-$stamp.sql.gz.tmp"
  mv "/backups/db/family-organizer-$stamp.sql.gz.tmp" "/backups/db/family-organizer-$stamp.sql.gz"
  find /backups/db -name 'family-organizer-*.sql.gz' -mtime "+$BACKUP_KEEP_DAYS" -delete

  tar czf "/backups/data/data-$stamp.tar.gz.tmp" -C /data .
  mv "/backups/data/data-$stamp.tar.gz.tmp" "/backups/data/data-$stamp.tar.gz"
  ls -1t /backups/data/data-*.tar.gz | tail -n "+$((BACKUP_DATA_KEEP + 1))" | xargs -r rm -f

  echo "[backup] $(date) done ($stamp)"
}

if [ "${RUN_ONCE:-0}" = "1" ]; then
  backup
  exit 0
fi

echo "[backup] scheduled daily at ${BACKUP_HOUR}:00 (${TZ:-UTC})"
last_day=""
while true; do
  hour="$(date +%H | sed 's/^0//')"
  day="$(date +%Y%m%d)"
  if [ "${hour:-0}" -eq "$BACKUP_HOUR" ] && [ "$day" != "$last_day" ]; then
    backup || echo "[backup] FAILED"
    last_day="$day"
  fi
  sleep 300
done
