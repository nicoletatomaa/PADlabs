#!/bin/bash
INTERVAL=${BACKUP_INTERVAL_SECONDS:-300}
KEEP=${BACKUP_KEEP:-5}

while true; do
  TS=$(date +%Y%m%d-%H%M%S)
  if mongodump --uri="$MONGO_URI" --db=warehouse --gzip --archive="/backups/warehouse-$TS.gz"; then
    echo "Backup reușit: warehouse-$TS.gz"
  fi
  ls -1t /backups/warehouse-*.gz 2>/dev/null | tail -n +$((KEEP + 1)) | xargs -r rm --
  sleep "$INTERVAL"
done
