#!/bin/bash
set -e
M1=${M1:-mongo1:27017}
M2=${M2:-mongo2:27017}
M3=${M3:-mongo3:27017}

for h in $M1 $M2 $M3; do
  until mongosh --host "$h" --quiet --eval "db.adminCommand('ping').ok" >/dev/null 2>&1; do
    echo "Aștept $h..."; sleep 2
  done
done

mongosh --host "$M1" --quiet --eval "
try { rs.status(); print('Replica set deja inițializat'); }
catch (e) {
  rs.initiate({ _id: 'rs0', members: [
    { _id: 0, host: '$M1', priority: 2 },
    { _id: 1, host: '$M2', priority: 1 },
    { _id: 2, host: '$M3', priority: 1 }
  ]});
  print('Replica set rs0 inițializat');
}"

until mongosh --host "$M1" --quiet --eval "db.hello().isWritablePrimary" | grep -q true; do
  echo "Aștept alegerea primary..."; sleep 2
done

mongosh "mongodb://$M1,$M2,$M3/?replicaSet=rs0" --quiet /scripts/seed.js
