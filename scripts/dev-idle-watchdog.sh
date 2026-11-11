#!/usr/bin/env bash
# Auto-stops the dev stack when the user is no longer actively
# developing. Started in the background by `scripts/dev.sh up` /
# `scripts/dev.sh start` and killed by `scripts/dev.sh stop` /
# `scripts/dev.sh down`.
#
# Why this exists: the dev stack is heavy (SQL Server + dotnet watch +
# vite + python-scraper + qdrant). Leaving it running idle while the
# user is gaming or away wastes RAM/CPU for no gain.
#
# Activity signal — direct, not heuristic:
#
#   1. Vite HMR WebSocket connections to host :3456. Vite holds one
#      open WebSocket per browser tab pointed at the dev frontend; when
#      the last tab closes, this drops to zero. This is a *direct*
#      measure of "user has the dev site open right now," not a CPU
#      proxy that gets fooled by background jobs.
#
#   2. Source-tree mtime under ./frontend/src and ./Services / ./Controllers
#      / ./Models / etc. — recently saved files mean the user is mid-edit
#      even with the browser closed (e.g., flipping between editor and
#      gaming). Anything modified within the last LIVE_EDIT_WINDOW_MIN
#      counts as activity.
#
# If EITHER signal is "active" we reset the idle streak. Idle is only
# declared when BOTH have been quiet for IDLE_TIMEOUT_MIN consecutive
# minutes.
#
# Tuning (env vars, all optional):
#   DEV_IDLE_TIMEOUT_MIN     idle minutes before stopping. Default 30.
#   DEV_IDLE_LIVE_EDIT_MIN   how recent a file save counts as
#                            activity. Default 10.
#   DEV_IDLE_DISABLE         set to 1 to skip the watchdog entirely.

set -euo pipefail

if [[ "${DEV_IDLE_DISABLE:-0}" == "1" ]]; then
    exit 0
fi

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"

TIMEOUT_MIN="${DEV_IDLE_TIMEOUT_MIN:-30}"
LIVE_EDIT_MIN="${DEV_IDLE_LIVE_EDIT_MIN:-10}"
SAMPLE_SEC=60
VITE_PORT=3456

needed=$((TIMEOUT_MIN * 60 / SAMPLE_SEC))
idle_streak=0

log() { echo "[$(date '+%Y-%m-%d %H:%M:%S')] $*"; }

cleanup() {
    log "watchdog terminating"
    exit 0
}
trap cleanup TERM INT HUP

# ----- activity probes ------------------------------------------------

# Count established TCP connections where one side is :3456 on the host.
# Vite serves the dev frontend on this port and holds an HMR WebSocket
# open per visible browser tab. `ss -H` skips the header line. Filter
# on either local or peer port to catch both directions.
count_vite_clients() {
    local n
    n=$(ss -tnH state established '( sport = :'"$VITE_PORT"' or dport = :'"$VITE_PORT"' )' 2>/dev/null | wc -l || echo 0)
    echo "$n"
}

# True if any source file under tracked code dirs was modified within
# the last $LIVE_EDIT_MIN minutes. -mmin -N matches "modified less than
# N minutes ago". Bail at the first hit so this stays fast.
recent_edit() {
    find \
        "$REPO_ROOT/frontend/src" \
        "$REPO_ROOT/Controllers" \
        "$REPO_ROOT/Services" \
        "$REPO_ROOT/Managers" \
        "$REPO_ROOT/Models" \
        "$REPO_ROOT/scraper_service" \
        -type f \
        \( -name '*.cs' -o -name '*.ts' -o -name '*.svelte' -o -name '*.py' -o -name '*.json' \) \
        -mmin -"$LIVE_EDIT_MIN" \
        -print -quit 2>/dev/null \
        | grep -q .
}

# Is the dev stack actually present? Nothing to watch if `backend` got
# removed out from under us.
backend_running() {
    docker inspect -f '{{.State.Running}}' backend 2>/dev/null | grep -qx true
}

# ----- main loop ------------------------------------------------------

log "started — timeout=${TIMEOUT_MIN}min live-edit-window=${LIVE_EDIT_MIN}min sample=${SAMPLE_SEC}s"

while true; do
    sleep "$SAMPLE_SEC"

    if ! backend_running; then
        log "backend container not running — exiting"
        exit 0
    fi

    vite_clients=$(count_vite_clients)
    busy=0
    reason=""

    if (( vite_clients > 0 )); then
        busy=1
        reason="${vite_clients} vite client(s) connected"
    elif recent_edit; then
        busy=1
        reason="recent file save (within ${LIVE_EDIT_MIN}min)"
    fi

    if (( busy )); then
        if (( idle_streak > 0 )); then
            log "active — $reason — resetting idle streak from $idle_streak"
        fi
        idle_streak=0
    else
        idle_streak=$((idle_streak + 1))
        if (( idle_streak >= needed )); then
            log "idle ${TIMEOUT_MIN}min (no vite clients, no recent edits) — running 'dev.sh stop'"
            exec "$SCRIPT_DIR/dev.sh" stop
        fi
        # Heartbeat every 5 idle samples (~5 min) so the log isn't silent.
        if (( idle_streak % 5 == 0 )); then
            log "idle ${idle_streak}/${needed} (vite_clients=$vite_clients)"
        fi
    fi
done
