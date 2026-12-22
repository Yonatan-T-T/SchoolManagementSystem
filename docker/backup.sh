#!/bin/sh
# Backups for a campus install. Runs inside the "backup" service (postgres:16-alpine), see docker-compose.yml.
#
#   backup.sh daily           wait until BACKUP_TIME each day, back up, delete sets older than BACKUP_KEEP_DAYS
#   backup.sh now             take one backup set immediately
#   backup.sh restore STAMP [DATABASE]
#                             restore the set named STAMP (e.g. 20261222-0200) into DATABASE (default: the live one).
#                             Stop the api and gateway first:  docker compose stop api gateway
#
# One backup set = two files in /backups (the ./backups folder on the server):
#   sms-db-STAMP.dump       the whole database (pg_dump custom format)
#   sms-files-STAMP.tar.gz  uploaded files, the API's key ring and the campus HTTPS certificate authority
#
# Not included on purpose: the .env file. It holds DATA_PROTECTION_KEY, without which the encrypted columns in these
# dumps cannot be read. Keep a copy of .env somewhere safe and separate from the backups.
set -eu

BACKUP_DIR=/backups
KEEP_DAYS="${BACKUP_KEEP_DAYS:-14}"
AT="${BACKUP_TIME:-02:00}"
export PGHOST="${PGHOST:-postgres}" PGUSER="${PGUSER:-postgres}" PGDATABASE="${PGDATABASE:-sms_enterprise}"
export PGOPTIONS="${PGOPTIONS:--c client_min_messages=warning}"

log() { echo "$(date '+%Y-%m-%d %H:%M:%S') backup: $*"; }

backup_now() {
  stamp=$(date '+%Y%m%d-%H%M')
  mkdir -p "$BACKUP_DIR"
  # Write to temporary names and rename at the end, so a half-written file never looks like a good backup.
  # Each step checks itself: "set -e" is switched off inside a function called as "backup_now || ...".
  db_tmp="$BACKUP_DIR/.sms-db-$stamp.partial"
  files_tmp="$BACKUP_DIR/.sms-files-$stamp.partial"
  failed() { rm -f "$db_tmp" "$files_tmp"; log "BACKUP FAILED ($1)"; return 1; }
  pg_dump --format=custom --compress=6 --file="$db_tmp" || { failed "database dump"; return 1; }
  tar -czf "$files_tmp" -C /volumes uploads keys caddy || { failed "files archive"; return 1; }
  mv "$db_tmp" "$BACKUP_DIR/sms-db-$stamp.dump" || { failed "rename"; return 1; }
  mv "$files_tmp" "$BACKUP_DIR/sms-files-$stamp.tar.gz" || { failed "rename"; return 1; }
  log "wrote sms-db-$stamp.dump ($(du -h "$BACKUP_DIR/sms-db-$stamp.dump" | cut -f1)) and sms-files-$stamp.tar.gz"
  find "$BACKUP_DIR" -maxdepth 1 -name 'sms-*' -type f -mtime "+$KEEP_DAYS" -print -delete | sed 's/^/deleted old backup: /'
}

seconds_until() {
  now=$(date +%s)
  target=$(date -d "$(date +%Y-%m-%d) $1:00" +%s 2>/dev/null) || { log "BACKUP_TIME must look like 02:00"; exit 1; }
  [ "$target" -le "$now" ] && target=$((target + 86400))
  echo $((target - now))
}

case "${1:-daily}" in
  now)
    backup_now
    ;;
  daily)
    log "daily backups at $AT ($(date +%Z)), keeping $KEEP_DAYS days, into ./backups"
    while true; do
      sleep "$(seconds_until "$AT")"
      backup_now || log "will try again tomorrow"
    done
    ;;
  restore)
    stamp="${2:?usage: backup.sh restore STAMP [DATABASE]}"
    target_db="${3:-$PGDATABASE}"
    dump="$BACKUP_DIR/sms-db-$stamp.dump"
    files="$BACKUP_DIR/sms-files-$stamp.tar.gz"
    [ -f "$dump" ] || { log "no such file: backups/sms-db-$stamp.dump"; exit 1; }
    # Load into a side database first; the current one is only replaced once the whole dump has loaded.
    staging="${target_db}_restoring"
    log "loading sms-db-$stamp.dump into a staging database"
    psql -d postgres -v ON_ERROR_STOP=1 -q -c "DROP DATABASE IF EXISTS \"$staging\" WITH (FORCE)" -c "CREATE DATABASE \"$staging\""
    pg_restore --dbname="$staging" --no-owner --exit-on-error "$dump" || {
      log "RESTORE FAILED while loading the dump; database $target_db was not changed"
      psql -d postgres -q -c "DROP DATABASE IF EXISTS \"$staging\" WITH (FORCE)"
      exit 1
    }
    log "replacing database $target_db"
    psql -d postgres -v ON_ERROR_STOP=1 -q -c "DROP DATABASE IF EXISTS \"$target_db\" WITH (FORCE)" -c "ALTER DATABASE \"$staging\" RENAME TO \"$target_db\""
    if [ "$target_db" = "$PGDATABASE" ] && [ -f "$files" ]; then
      log "restoring uploaded files, key ring and certificate authority from sms-files-$stamp.tar.gz"
      for d in uploads keys caddy; do find "/volumes/$d" -mindepth 1 -delete; done
      tar -xzf "$files" -C /volumes
    fi
    log "restore finished. Start the services again: docker compose start api gateway"
    ;;
  *)
    echo "usage: backup.sh daily | now | restore STAMP [DATABASE]" >&2
    exit 2
    ;;
esac
