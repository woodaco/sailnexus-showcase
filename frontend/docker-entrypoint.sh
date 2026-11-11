#!/bin/sh
# Auto-sync node_modules with package-lock.json on container start.
#
# Why: /app/node_modules is a named docker volume (frontend-node-modules)
# so per-arch artifacts don't collide between the alpine container and the
# host. That volume persists across container recreates, so when
# package.json changes the volume goes out of sync with the lock file and
# vite fails with "Failed to resolve import ..." for the missing package.
#
# This entrypoint hashes package-lock.json and stores the hash inside
# node_modules. If they differ (or node_modules is empty), it runs npm ci
# to bring the volume in sync. Fast no-op when nothing changed.
set -e

LOCK=/app/package-lock.json
STAMP=/app/node_modules/.package-lock.sha256

if [ ! -f "$LOCK" ]; then
    echo "!! $LOCK missing — skipping deps sync"
elif [ ! -d /app/node_modules ] || [ -z "$(ls -A /app/node_modules 2>/dev/null)" ]; then
    echo ">> /app/node_modules empty — running npm ci"
    npm ci
    sha256sum "$LOCK" | cut -d' ' -f1 > "$STAMP"
else
    want=$(sha256sum "$LOCK" | cut -d' ' -f1)
    have=$(cat "$STAMP" 2>/dev/null || echo "")
    if [ "$want" != "$have" ]; then
        echo ">> package-lock.json changed (have=${have:0:12} want=${want:0:12}) — running npm ci"
        npm ci
        echo "$want" > "$STAMP"
    fi
fi

exec "$@"
